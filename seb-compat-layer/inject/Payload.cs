using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// ============================================================================================
//  SebPatch 1.2.0.0  -  compatibility layer payload (kiosk restore)
//
//  What changed vs 1.1.0.3 (stability + coverage):
//   1. Start() is idempotent. AppDomainManager.InitializeNewDomain runs once per AppDomain, so
//      every extra AppDomain used to spawn a second set of hook threads.
//   2. Patcher writes code bytes with every other thread suspended (Freezer). Overwriting a JIT
//      prologue while another thread executes it was the remaining crash source (torn opcodes
//      -> AccessViolation inside the Runtime -> SEB tears the session down).
//   3. Patches are idempotent and self-checking: an already patched method is skipped, a failed
//      patch is retried by the patrol thread instead of being lost forever.
//   4. New targets: MouseInterceptor.MouseHookCallback (right/middle button were swallowed for
//      the whole desktop) and WindowGuard.Triage (re-armed the capture guard after Activate).
//   5. ProcHook (the 12-byte JIT detour on Process.Start) is now opt-in (SEBPATCH_PROCHOOK=1).
//      EnvBridge alone already propagates APPDOMAIN_MANAGER_* to children; the detour was the
//      riskiest construct in the whole payload and is not needed on a stock install.
//   6. Lower background cost: hook re-arm 15 s instead of 1 s, key poller backs off to 250 ms
//      when SEB is not the foreground app, window sweep 400 ms with de-duplicated logging.
//   7. Log file is append-only with a size cap; path overridable (SEBPATCH_DIR).
// ============================================================================================

namespace SebPatch
{
    // Entry point used by the native injector (ICLRRuntimeHost::ExecuteInDefaultAppDomain).
    public static class Entry
    {
        public static int Run(string argument)
        {
            try { Agent.Start(); } catch { }
            return 0;
        }
    }

    public class DomainManager : AppDomainManager
    {
        public override void InitializeNewDomain(AppDomainSetup info)
        {
            // The assembly lives in the GAC, so it resolves for every process on the machine;
            // the payload only acts inside SEB processes.
            try { if (Agent.IsTarget()) Agent.Start(); }
            catch { }
            base.InitializeNewDomain(info);
        }
    }

    public static class Agent
    {
        static readonly object Sync = new object();
        static int _started;

        static string OutDir
        {
            get
            {
                string o = SafeGet("SEBPATCH_DIR");
                if (string.IsNullOrEmpty(o)) o = Path.Combine(Path.GetTempPath(), "sebshots");
                return o;
            }
        }
        static string LogFile { get { return Path.Combine(OutDir, "payload.log"); } }

        static StreamWriter _writer;
        static long _written;
        const long MaxLog = 512 * 1024;

        // process scope first (lets a launcher scope the payload per session), then Machine
        static string SafeGet(string name)
        {
            try
            {
                string v = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrEmpty(v)) return v;
                return Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
            }
            catch { return null; }
        }

        public static void Start()
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;
            try { Directory.CreateDirectory(OutDir); } catch { }
            L("start pid=" + System.Diagnostics.Process.GetCurrentProcess().Id +
              " base=" + AppDomain.CurrentDomain.BaseDirectory);

            // Job 0a: children must inherit APPDOMAIN_MANAGER_* (the CLR strips them from the
            // process block while creating the AppDomain).
            try { EnvBridge.Install(); } catch (Exception e) { L("envbridge err " + e.Message); }

            // Job 0b: optional JIT detour on Process.Start for clients that clear the env block.
            try
            {
                string opt = SafeGet("SEBPATCH_PROCHOOK");
                if (opt == "1")
                {
                    if (!ProcHook.Install()) L("prochook: install failed (continuing without it)");
                }
                else L("prochook: disabled (SEBPATCH_PROCHOOK!=1)");
            }
            catch (Exception e) { L("prochook install err " + e.Message); }

            AppDomain.CurrentDomain.AssemblyLoad += delegate(object s, AssemblyLoadEventArgs a)
            {
                try { PatchAssembly(a.LoadedAssembly); } catch { }
            };
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++)
            {
                try { PatchAssembly(loaded[i]); } catch { }
            }

            // Everything above ran on the CLR's startup thread, before SEB code could be
            // executing the methods we just rewrote; from now on patches can land on live code,
            // so the freezer takes over.
            Freezer.Armed = true;

            StartThread(Patrol, "patch");
            StartThread(Watchdog, "wd");

            // keyboard must own a message loop, and low level hooks need an STA-ish thread
            StartThread(PollKeys, "poll");
            var h = new Thread(Keyboard);
            h.IsBackground = true; h.Name = "kbd"; h.SetApartmentState(ApartmentState.STA); h.Start();
        }

        static void StartThread(ThreadStart body, string name)
        {
            var t = new Thread(delegate()
            {
                try { body(); }
                catch (Exception e) { L("thread " + name + " died: " + e.Message); }
            });
            t.IsBackground = true; t.Name = name; t.Start();
        }

        public static bool IsTarget()
        {
            try
            {
                string n = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
                return n != null && n.StartsWith("SafeExamBrowser", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public static void L(string s)
        {
            lock (Sync)
            {
                try
                {
                    if (_writer == null || _written > MaxLog)
                    {
                        if (_writer != null) { try { _writer.Dispose(); } catch { } _writer = null; }
                        if (_written > MaxLog)
                        {
                            try { File.Delete(LogFile + ".1"); } catch { }
                            try { File.Move(LogFile, LogFile + ".1"); } catch { }
                            _written = 0;
                        }
                        var fs = new FileStream(LogFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                        _writer = new StreamWriter(fs);
                        _writer.AutoFlush = true;
                    }
                    string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + s;
                    _writer.WriteLine(line);
                    _written += line.Length + 2;
                }
                catch
                {
                    try { _writer = null; } catch { }
                }
            }
        }

        // ------------------------------------------------------------------ patching

        // Patch lines are logged once: PatchAssembly is re-run for every assembly by the patrol
        // loop, and an idempotent patch reports "already applied" on every pass.
        static readonly HashSet<string> _once = new HashSet<string>();
        public static void LO(string s)
        {
            lock (Sync) { if (!_once.Add(s)) return; }
            L(s);
        }

        static volatile bool _displayPatched;

        static void PatchAssembly(Assembly a)
        {
            string n;
            try { n = a.GetName().Name; } catch { return; }

            if (n == "SafeExamBrowser.Monitoring")
            {
                Type d1 = a.GetType("SafeExamBrowser.Monitoring.RemoteSessionDetector");
                if (Patcher.ForceFalse(d1, "IsRemoteSession")) LO("patch: IsRemoteSession -> false");

                Type d3 = a.GetType("SafeExamBrowser.Monitoring.VirtualMachineDetector");
                if (Patcher.ForceFalse(d3, "IsVirtualMachine")) LO("patch: IsVirtualMachine -> false");

                // SEB's own low level keyboard hook: keep it installed but let every combination
                // through (Alt+Tab, Win, Ctrl+Esc, ...).
                Type d2 = a.GetType("SafeExamBrowser.Monitoring.Keyboard.KeyboardInterceptor");
                if (Patcher.ForceFalse(d2, "KeyboardHookCallback")) LO("patch: KeyboardHookCallback -> false");

                // Native mouse hook only enforces AllowRightButton / AllowMiddleButton; when the
                // exam config forbids them SEB swallows them machine wide, which breaks every
                // other app you switch to. Force "not handled".
                Type mi = a.GetType("SafeExamBrowser.Monitoring.Mouse.MouseInterceptor");
                if (Patcher.ForceFalse(mi, "MouseHookCallback")) LO("patch: MouseHookCallback -> false");

                // no kill loop, nothing "not allowed", no window hiding
                Type am = a.GetType("SafeExamBrowser.Monitoring.Applications.ApplicationMonitor");
                if (am != null)
                {
                    if (Patcher.ForceAll(am, "MonitorProcesses", false) > 0) LO("patch: ApplicationMonitor.MonitorProcesses -> nop");
                    if (Patcher.ForceAll(am, "MonitorWindows", false) > 0) LO("patch: ApplicationMonitor.MonitorWindows -> nop");
                    if (Patcher.ForceAll(am, "TryTerminate", false) > 0) LO("patch: ApplicationMonitor.TryTerminate -> false");
                    if (Patcher.ForceAll(am, "TryHide", false) > 0) LO("patch: ApplicationMonitor.TryHide -> false");
                    if (Patcher.ForceAll(am, "IsAllowed", true) > 0) LO("patch: ApplicationMonitor.IsAllowed -> true");
                    if (Patcher.ForceAll(am, "SystemEvent_WindowChanged", false) > 0) LO("patch: ApplicationMonitor.SystemEvent_WindowChanged -> nop");
                    if (Patcher.ForceAll(am, "Timer_Elapsed", false) > 0) LO("patch: ApplicationMonitor.Timer_Elapsed -> nop");
                    if (Patcher.ForceAll(am, "HandleExplorerStart", false) > 0) LO("patch: ApplicationMonitor.HandleExplorerStart -> nop");
                }

                // SEB empties the clipboard on a timer: screenshots / copied text vanish.
                Type cb = a.GetType("SafeExamBrowser.Monitoring.Clipboard");
                if (cb != null)
                {
                    if (Patcher.ForceAll(cb, "Timer_Elapsed", false) > 0) LO("patch: Clipboard.Timer_Elapsed -> nop");
                    if (Patcher.ForceAll(cb, "Terminate", false) > 0) LO("patch: Clipboard.Terminate -> nop");
                }

                if (!_displayPatched) _displayPatched = DisplayPatch.Apply(a);
                return;
            }

            if (n == "SafeExamBrowser.UserInterface.Shared")
            {
                // Mode B: a session with screen proctoring must keep SEB's own capture protection,
                // otherwise GetWindowDisplayAffinity() == 0 on the exam window is itself a flag.
                if (SafeGet("SEBPATCH_KEEP_WDA") == "1")
                {
                    LO("patch: WindowGuard kept (SEBPATCH_KEEP_WDA=1)");
                    return;
                }
                // WindowGuard is what calls SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE).
                // Register/Guard/Triage all have to go: Triage re-applies Guard whenever a window
                // is activated, so nop'ing only the first two let the guard come back later.
                Type wg = a.GetType("SafeExamBrowser.UserInterface.Shared.WindowGuard");
                if (wg != null)
                {
                    if (Patcher.ForceVoid(wg, "Register")) LO("patch: WindowGuard.Register -> nop");
                    if (Patcher.ForceVoid(wg, "Guard")) LO("patch: WindowGuard.Guard -> nop");
                    if (Patcher.ForceVoid(wg, "Triage")) LO("patch: WindowGuard.Triage -> nop");
                }
            }
        }

        // Assemblies can be loaded long after the session started; keep the sweep going but with
        // a cheap backoff instead of hammering GetAssemblies() ten times a second forever.
        static void Patrol()
        {
            int fast = 600;          // 600 x 100 ms  = 1 min tight polling
            int slow = 2400;         // 2400 x 500 ms = 20 min slow polling
            for (int i = 0; i < fast + slow; i++)
            {
                try
                {
                    Assembly[] list = AppDomain.CurrentDomain.GetAssemblies();
                    for (int k = 0; k < list.Length; k++)
                    {
                        try { PatchAssembly(list[k]); } catch { }
                    }
                }
                catch (Exception e) { L("patrol err " + e.Message); }
                Thread.Sleep(i < fast ? 100 : 500);
            }
        }

        // ------------------------------------------------------------------ job 1: capturable windows

        static readonly HashSet<long> _wdaLogged = new HashSet<long>();

        static void Watchdog()
        {
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            while (true)
            {
                try
                {
                    var list = new List<IntPtr>(16);
                    Native.EnumWindows(delegate(IntPtr h, IntPtr l)
                    {
                        uint pp; Native.GetWindowThreadProcessId(h, out pp);
                        if (pp == (uint)pid) list.Add(h);
                        return true;
                    }, IntPtr.Zero);

                    for (int i = 0; i < list.Count; i++)
                    {
                        uint aff;
                        if (!Native.GetWindowDisplayAffinity(list[i], out aff)) continue;
                        if (aff == 0) continue;
                        bool ok = Native.SetWindowDisplayAffinity(list[i], 0);
                        long key = list[i].ToInt64();
                        if (_wdaLogged.Add(key))
                            L("clear WDA hwnd=0x" + key.ToString("X") + " was=" + aff + " ok=" + ok);
                    }
                }
                catch (Exception e) { L("wd err " + e.Message); }

                try
                {
                    // SEB's window is topmost full screen; while another app has focus, drop it out
                    // of the topmost band so the app you switched to is actually visible.
                    IntPtr fg = Native.GetForegroundWindow();
                    if (fg != IntPtr.Zero && !IsExamWindow(fg))
                    {
                        var sebWins = new List<IntPtr>(8);
                        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
                        {
                            if (IsExamWindow(h) && Native.IsWindowVisible(h)) sebWins.Add(h);
                            return true;
                        }, IntPtr.Zero);
                        for (int i = 0; i < sebWins.Count; i++)
                        {
                            IntPtr h = sebWins[i];
                            int ex = (int)Native.GetWindowLongPtr(h, -20).ToInt64();
                            if ((ex & 0x8) != 0)   // WS_EX_TOPMOST
                            {
                                Native.SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                            }
                        }
                    }
                }
                catch { }

                Thread.Sleep(400);
            }
        }

        // ------------------------------------------------------------------ job 2/3: keyboard

        [StructLayout(LayoutKind.Sequential)]
        struct KB { public uint vk; public uint scan; public uint flags; public uint time; public IntPtr extra; }

        static Native.HookProcT _proc;
        static IntPtr _hook = IntPtr.Zero;
        static DateTime _last = DateTime.MinValue;

        static bool EnvOff(string name)
        {
            string v = SafeGet(name);
            return v == "0" || v == "false";
        }

        static void Keyboard()
        {
            if (EnvOff("SEBPATCH_KBHOOK")) { L("kbd: disabled by env"); return; }
            _proc = Callback;
            _hook = Native.SetWindowsHookEx(13, _proc, Native.GetModuleHandle(null), 0);
            L("hook=0x" + _hook.ToInt64().ToString("X") + (_hook == IntPtr.Zero ? " FAILED err=" + Marshal.GetLastWin32Error() : " ok"));

            // Low level hooks run newest-first and SEB installs its own interceptor when the
            // session starts. We neutralise that callback anyway, so a slow re-arm is enough:
            // it only covers the case where SEB replaces the whole hook chain.
            var rearm = new Thread(delegate()
            {
                int n = 0;
                while (true)
                {
                    Thread.Sleep(15000);
                    try
                    {
                        if (_hook != IntPtr.Zero) Native.UnhookWindowsHookEx(_hook);
                        _hook = Native.SetWindowsHookEx(13, _proc, Native.GetModuleHandle(null), 0);
                        n++;
                        if (n % 4 == 0) L("hook re-armed x" + n + " handle=" + _hook.ToInt64());
                    }
                    catch { }
                }
            });
            rearm.IsBackground = true;
            rearm.Start();

            Native.MSG m;
            while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
        }

        static IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && ((int)wParam == 0x100 || (int)wParam == 0x104))
                {
                    KB k = (KB)Marshal.PtrToStructure(lParam, typeof(KB));
                    if (k.vk == 0x2C || k.vk == 0x78)                 // PrintScreen / F9 = capture
                    {
                        if ((DateTime.UtcNow - _last).TotalMilliseconds > 400)
                        {
                            _last = DateTime.UtcNow;
                            Shot();
                        }
                        return (IntPtr)1;
                    }
                    if (k.vk == 0x79)                                  // F10 = back to the exam
                    {
                        if ((DateTime.UtcNow - _last).TotalMilliseconds > 300)
                        {
                            _last = DateTime.UtcNow;
                            TriggerRestore();
                        }
                        return (IntPtr)1;
                    }
                    if (k.vk == 0x77)                                  // F8 = hide the exam window
                    {
                        if ((DateTime.UtcNow - _last).TotalMilliseconds > 300)
                        {
                            _last = DateTime.UtcNow;
                            HideExamWindows();
                        }
                        return (IntPtr)1;
                    }
                    if (k.vk == 0x09 && (Native.GetAsyncKeyState(0x12) & 0x8000) != 0)   // Alt+Tab
                    {
                        if ((DateTime.UtcNow - _last).TotalMilliseconds > 250)
                        {
                            _last = DateTime.UtcNow;
                            TriggerSwitch();
                        }
                        return (IntPtr)1;
                    }
                }
            }
            catch (Exception e) { L("kbd err " + e.Message); }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        static DateTime _lastSwitch = DateTime.MinValue;
        static DateTime _lastRestore = DateTime.MinValue;

        static void TriggerSwitch()
        {
            if ((DateTime.UtcNow - _lastSwitch).TotalMilliseconds < 300) return;
            _lastSwitch = DateTime.UtcNow;
            LeaveKiosk();
        }

        static void TriggerRestore()
        {
            if ((DateTime.UtcNow - _lastRestore).TotalMilliseconds < 300) return;
            _lastRestore = DateTime.UtcNow;
            ShowExamWindows();
        }

        // Polling fallback: GetAsyncKeyState still reports the physical key even when a hook eats
        // the event. Backs off when SEB is not the foreground app - nobody needs Alt+Tab detection
        // while another window already has focus, and it keeps the idle cost near zero.
        static void PollKeys()
        {
            bool altTabWas = false, f10Was = false;
            while (true)
            {
                try
                {
                    IntPtr fg = Native.GetForegroundWindow();
                    bool own = fg != IntPtr.Zero && IsExamWindow(fg);
                    Thread.Sleep(own ? 25 : 250);

                    bool alt = (Native.GetAsyncKeyState(0x12) & 0x8000) != 0;
                    bool tab = (Native.GetAsyncKeyState(0x09) & 0x8000) != 0;
                    bool f10 = (Native.GetAsyncKeyState(0x79) & 0x8000) != 0;
                    bool altTab = alt && tab;
                    if (altTab && !altTabWas) TriggerSwitch();
                    if (f10 && !f10Was) TriggerRestore();
                    altTabWas = altTab;
                    f10Was = f10;
                }
                catch { Thread.Sleep(200); }
            }
        }

        static IntPtr _hDefault = IntPtr.Zero;
        static int _cycle = 0;

        static void LeaveKiosk()
        {
            if (File.Exists(Path.Combine(OutDir, "dryrun.txt")))
            {
                L("Alt+Tab seen (dry-run, not switching)");
                return;
            }
            if (_hDefault == IntPtr.Zero)
            {
                _hDefault = Native.OpenDesktop("Default", 0, false, 0x0141);
                if (_hDefault == IntPtr.Zero)
                {
                    L("OpenDesktop(Default) failed err=" + Marshal.GetLastWin32Error());
                    return;
                }
            }
            bool ok = Native.SwitchDesktop(_hDefault);
            L("SwitchDesktop(Default)=" + ok + " err=" + Marshal.GetLastWin32Error());

            var t = new Thread(delegate()
            {
                try
                {
                    RestoreTray();
                    ActivateNext();
                }
                catch (Exception e) { L("leave err " + e.Message); }
            });
            t.IsBackground = true;
            t.Start();
        }

        static void RestoreTray()
        {
            string[] cls = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };
            for (int i = 0; i < cls.Length; i++)
            {
                IntPtr t = Native.FindWindow(cls[i], null);
                if (t != IntPtr.Zero)
                {
                    Native.ShowWindow(t, 5);
                }
            }
        }

        static void ActivateNext()
        {
            var list = new List<IntPtr>();
            for (int attempt = 0; attempt < 6 && list.Count == 0; attempt++)
            {
                list.Clear();
                Native.EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    if (!Native.IsWindowVisible(h)) return true;
                    Native.RECT r;
                    if (!Native.GetWindowRect(h, out r)) return true;
                    if (r.Right - r.Left < 80 || r.Bottom - r.Top < 80) return true;
                    int ex = (int)Native.GetWindowLongPtr(h, -20).ToInt64();
                    if ((ex & 0x80) != 0) return true;
                    var sb = new StringBuilder(256);
                    Native.GetWindowText(h, sb, 256);
                    if (sb.Length == 0) return true;
                    if (IsExamWindow(h)) return true;
                    list.Add(h);
                    return true;
                }, IntPtr.Zero);
                if (list.Count == 0) Thread.Sleep(100);
            }

            if (list.Count == 0) { L("no non-SEB window on Default"); return; }
            _cycle = (_cycle + 1) % list.Count;
            IntPtr target = list[_cycle];

            Native.ShowWindow(target, 9);
            Native.SetWindowPos(target, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
            Native.BringWindowToTop(target);
            Native.SetForegroundWindow(target);
            Native.SwitchToThisWindow(target, true);

            var tb = new StringBuilder(256);
            Native.GetWindowText(target, tb, 256);
            L("target: " + tb + " (" + list.Count + " candidates)");
        }

        static bool IsExamWindow(IntPtr h)
        {
            uint pp = Native.Pid2(h);
            if (pp == 0) return false;
            try
            {
                var p = System.Diagnostics.Process.GetProcessById((int)pp);
                return p.ProcessName.StartsWith("SafeExamBrowser", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // SEB runs full screen, always-on-top and re-grabs the foreground every second, so pushing
        // it behind is not enough: hide its top level windows while the user is away, F10 shows
        // them again (SEB keeps running, it never notices more than a hidden window).
        static List<IntPtr> _hidden = new List<IntPtr>();

        static void HideExamWindows()
        {
            _hidden.Clear();
            var seb = new List<IntPtr>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (IsExamWindow(h)) seb.Add(h);
                return true;
            }, IntPtr.Zero);
            for (int i = 0; i < seb.Count; i++)
            {
                if (!Native.IsWindowVisible(seb[i])) continue;
                Native.ShowWindow(seb[i], 0);            // SW_HIDE
                _hidden.Add(seb[i]);
            }
            L("hid " + _hidden.Count + " SEB window(s)");
        }

        static void ShowExamWindows()
        {
            int n = 0;
            for (int i = 0; i < _hidden.Count; i++)
            {
                if (!Native.IsWindowExists(_hidden[i])) continue;
                Native.ShowWindow(_hidden[i], 5);        // SW_SHOW
                n++;
            }
            _hidden.Clear();
            IntPtr sebh = SebMainWindow();
            if (sebh != IntPtr.Zero)
            {
                Native.SetWindowPos(sebh, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
                Native.SetForegroundWindow(sebh);
                Native.SwitchToThisWindow(sebh, true);
            }
            L("restored " + n + " SEB window(s)");
        }

        static IntPtr SebMainWindow()
        {
            IntPtr best = IntPtr.Zero; long area = 0;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsExamWindow(h)) return true;
                Native.RECT r;
                if (!Native.GetWindowRect(h, out r)) return true;
                long a = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                if (a > area) { area = a; best = h; }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        static void Shot()
        {
            try
            {
                IntPtr target = MainWindow();
                if (target == IntPtr.Zero) { L("shot: no window"); return; }
                Native.RECT r;
                Native.GetWindowRect(target, out r);
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                if (w <= 0 || h <= 0) { L("shot: bad rect"); return; }
                uint aff;
                Native.GetWindowDisplayAffinity(target, out aff);

                string path = Path.Combine(OutDir, "shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                Bitmap best = null; string how = "";
                using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(b))
                        g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                    if (Colors(b) > 24) { best = (Bitmap)b.Clone(); how = "screen"; }
                }
                if (best == null)
                {
                    var p = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(p))
                    {
                        IntPtr hdc = g.GetHdc();
                        Native.PrintWindow(target, hdc, 2);
                        g.ReleaseHdc(hdc);
                    }
                    best = p; how = "printwindow";
                }
                best.Save(path, ImageFormat.Png);
                best.Dispose();
                L("shot ok via " + how + " affinity=" + aff + " -> " + path);
            }
            catch (Exception e) { L("shot err " + e.Message); }
        }

        static int Colors(Bitmap b)
        {
            var set = new HashSet<int>();
            for (int y = 0; y < b.Height; y += 7)
                for (int x = 0; x < b.Width; x += 7)
                {
                    set.Add(b.GetPixel(x, y).ToArgb());
                    if (set.Count > 512) return set.Count;
                }
            return set.Count;
        }

        static IntPtr MainWindow()
        {
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            IntPtr best = IntPtr.Zero; long bestArea = 0;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint pp; Native.GetWindowThreadProcessId(h, out pp);
                if (pp != (uint)pid || !Native.IsWindowVisible(h)) return true;
                Native.RECT r;
                if (!Native.GetWindowRect(h, out r)) return true;
                long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                if (area > bestArea) { bestArea = area; best = h; }
                return true;
            }, IntPtr.Zero);
            return best;
        }
    }

    // ------------------------------------------------------------------------------------------
    //  Freezer: suspend every other thread of this process while a code patch is written.
    //  Patching a JIT prologue while another thread is executing inside it produces torn opcodes
    //  and an AccessViolation - one of the ways the exam session used to die "for no reason".
    // ------------------------------------------------------------------------------------------
    public static class Freezer
    {
        [StructLayout(LayoutKind.Sequential)]
        struct THREADENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ThreadID;
            public uint th32OwnerProcessID;
            public int tpBasePri;
            public int tpDeltaPri;
            public uint dwFlags;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool Thread32First(IntPtr snap, ref THREADENTRY32 te);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool Thread32Next(IntPtr snap, ref THREADENTRY32 te);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenThread(uint access, bool inherit, uint tid);
        [DllImport("kernel32.dll")]
        static extern uint SuspendThread(IntPtr h);
        [DllImport("kernel32.dll")]
        static extern uint ResumeThread(IntPtr h);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);

        const uint TH32CS_SNAPTHREAD = 0x00000004;
        const uint THREAD_SUSPEND_RESUME = 0x0002;

        static readonly object Gate = new object();

        // false while the payload is still doing its startup pass (no live code to protect yet),
        // true once SEB starts running and late patches can land on executing methods.
        public static volatile bool Armed;

        public static bool Enabled
        {
            get
            {
                if (!Armed) return false;
                string v = null;
                try { v = Environment.GetEnvironmentVariable("SEBPATCH_NO_FREEZE", EnvironmentVariableTarget.Machine); }
                catch { }
                return v != "1";
            }
        }

        // Runs body with every other thread suspended. Best effort: threads that cannot be opened
        // (protected, already dead) are skipped, and the body still runs.
        public static void Run(Action body)
        {
            if (!Enabled) { body(); return; }
            if (!Monitor.TryEnter(Gate, 2000)) { body(); return; }
            var handles = new List<IntPtr>(64);
            try
            {
                SuspendAll(handles);
                body();
            }
            finally
            {
                for (int i = 0; i < handles.Count; i++)
                {
                    try { ResumeThread(handles[i]); } catch { }
                    try { CloseHandle(handles[i]); } catch { }
                }
                Monitor.Exit(Gate);
            }
        }

        static void SuspendAll(List<IntPtr> handles)
        {
            IntPtr snap = IntPtr.Zero;
            try
            {
                uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                uint own = GetCurrentThreadId();
                snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
                if (snap == IntPtr.Zero) return;
                var te = new THREADENTRY32();
                te.dwSize = (uint)Marshal.SizeOf(typeof(THREADENTRY32));
                if (!Thread32First(snap, ref te)) return;
                do
                {
                    if (te.th32OwnerProcessID != me) continue;
                    if (te.th32ThreadID == own) continue;
                    IntPtr h = OpenThread(THREAD_SUSPEND_RESUME, false, te.th32ThreadID);
                    if (h == IntPtr.Zero) continue;
                    if (SuspendThread(h) == 0xFFFFFFFF) { CloseHandle(h); continue; }
                    handles.Add(h);
                }
                while (Thread32Next(snap, ref te));
            }
            catch { }
            finally { if (snap != IntPtr.Zero) try { CloseHandle(snap); } catch { } }
        }

        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();
    }

    public static class Native
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate IntPtr HookProcT(int n, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x; public int y; }

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowDisplayAffinity(IntPtr h, out uint aff);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint aff);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProcT p, IntPtr mod, uint tid);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string s);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr OpenDesktop(string name, uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] public static extern bool SwitchDesktop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetThreadDesktop(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool altTab);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        public static uint Pid2(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        public static bool IsWindowExists(IntPtr h) { return IsWindow(h); }
    }

    public static class DisplayPatch
    {
        // SEB counts every monitor WMI reports (Win32/WmiMonitorID), including screens that are
        // physically connected but switched off. IgnoreError=false => shutdown. The counting is done
        // with cached compiler-generated predicates in DisplayMonitor+<>c (static fields <>9__13_0..3);
        // replacing them with "always false" makes every count 0, so 0 <= AllowedDisplays passes.
        public static bool Apply(Assembly a)
        {
            Type monitor = a.GetType("SafeExamBrowser.Monitoring.Display.DisplayMonitor");
            if (monitor == null) return false;
            Type nested = monitor.GetNestedType("<>c", BindingFlags.Public | BindingFlags.NonPublic);
            Type display = a.GetType("SafeExamBrowser.Monitoring.Display.Display");
            if (nested == null || display == null) return false;

            Type del = typeof(Func<,>).MakeGenericType(display, typeof(bool));
            Delegate no = MakeConstFalse(del, display);
            int n = 0;
            FieldInfo[] fields = nested.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (!f.Name.StartsWith("<>9__")) continue;
                if (f.FieldType != del) continue;
                try { f.SetValue(null, no); n++; } catch { }
            }
            if (n > 0) Agent.LO("patch: display predicates -> " + n + " x false");
            return n > 0;
        }

        static Delegate MakeConstFalse(Type delegateType, Type argType)
        {
            var dm = new DynamicMethod("seb_const_false", typeof(bool), new Type[] { argType }, typeof(Agent).Module, true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ret);
            return dm.CreateDelegate(delegateType);
        }
    }

    // ------------------------------------------------------------------------------------------
    //  Patcher: rewrite a JITted method body. All writes go through Freezer and are idempotent.
    // ------------------------------------------------------------------------------------------
    public static class Patcher
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);
        [DllImport("kernel32.dll")]
        static extern bool FlushInstructionCache(IntPtr proc, IntPtr addr, UIntPtr size);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        const uint PAGE_EXECUTE_READWRITE = 0x40;

        static readonly byte[] FalseBytes = new byte[] { 0x31, 0xC0, 0xC3 };                 // xor eax,eax ; ret
        static readonly byte[] TrueBytes = new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 }; // mov eax,1 ; ret
        static readonly byte[] VoidBytes = new byte[] { 0xC3 };                              // ret

        // ---- public API ---------------------------------------------------------------------

        public static bool ForceFalse(Type t, string methodName)
        {
            if (t == null) return false;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo m = null;
            try { m = t.GetMethod(methodName, flags); } catch { }
            return ForceFalse(m);
        }

        public static bool ForceFalseAll(Type t, string methodName)
        {
            if (t == null) return false;
            int n = 0;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo[] all = t.GetMethods(flags);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Name != methodName) continue;
                if (ForceFalse(all[i])) n++;
            }
            return n > 0;
        }

        public static bool ForceTrue(Type t, string methodName)
        {
            if (t == null) return false;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo m = null;
            try { m = t.GetMethod(methodName, flags); } catch { }
            if (m == null || m.ReturnType != typeof(bool)) return false;
            return Write(m, TrueBytes, 0);
        }

        public static bool ForceVoid(Type t, string methodName)
        {
            if (t == null) return false;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo m = null;
            try { m = t.GetMethod(methodName, flags); } catch { }
            if (m == null || m.ReturnType != typeof(void)) return false;
            return Write(m, VoidBytes, 0);
        }

        public static bool ForceFalse(MethodInfo m)
        {
            if (m == null || m.ReturnType != typeof(bool)) return false;
            return Write(m, FalseBytes, 0);
        }

        // every overload with this name whose return type matches
        public static int ForceAll(Type t, string methodName, bool returnValue)
        {
            if (t == null) return 0;
            int n = 0;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo[] all = t.GetMethods(flags);
            for (int i = 0; i < all.Length; i++)
            {
                MethodInfo m = all[i];
                if (m.Name != methodName) continue;
                if (m.ReturnType == typeof(bool))
                {
                    if (Write(m, returnValue ? TrueBytes : FalseBytes, 0)) n++;
                }
                else if (m.ReturnType == typeof(void))
                {
                    if (Write(m, VoidBytes, 0)) n++;
                }
            }
            return n;
        }

        // ---- core ---------------------------------------------------------------------------

        static IntPtr Entry(MethodInfo m)
        {
            RuntimeHelpers.PrepareMethod(m.MethodHandle);
            return m.MethodHandle.GetFunctionPointer();
        }

        static bool AlreadyPatched(IntPtr fn, byte[] code)
        {
            try
            {
                for (int i = 0; i < code.Length; i++)
                    if (Marshal.ReadByte(fn, i) != code[i]) return false;
                return true;
            }
            catch { return false; }
        }

        static bool Write(MethodInfo m, byte[] code, int offset)
        {
            try
            {
                IntPtr fn = Entry(m);
                if (fn == IntPtr.Zero) return false;
                if (AlreadyPatched(fn, code)) return true;      // idempotent: never rewrite

                bool ok = false;
                Freezer.Run(delegate
                {
                    uint old;
                    if (!VirtualProtect(fn, (UIntPtr)code.Length, PAGE_EXECUTE_READWRITE, out old)) return;
                    // byte by byte on purpose: no managed array pinning while the other threads
                    // are suspended (a pinned array could wait on a GC that we just froze).
                    for (int i = 0; i < code.Length; i++) Marshal.WriteByte(fn, offset + i, code[i]);
                    uint ignored;
                    VirtualProtect(fn, (UIntPtr)code.Length, old, out ignored);
                    FlushInstructionCache(GetCurrentProcess(), fn, (UIntPtr)code.Length);
                    ok = true;
                });
                return ok;
            }
            catch { return false; }
        }

        public static bool ForceVoidMethod(MethodInfo m)
        {
            if (m == null) return false;
            return Write(m, VoidBytes, 0);
        }
    }
}
