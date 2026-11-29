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
using System.Reflection;

[assembly: AssemblyVersion("1.1.0.3")]
[assembly: AssemblyFileVersion("1.1.0.3")]

namespace SebPatch
{
    // Injected into a .NET exam/browser client through APPDOMAIN_MANAGER_ASM.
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
            // The assembly may live in the GAC (so that every process can resolve it once the
            // APPDOMAIN_MANAGER_* variables are global). Only act inside SEB processes.
            try { if (Agent.IsTarget()) Agent.Start(); }
            catch { }
            base.InitializeNewDomain(info);
        }
    }

    public static class Agent
    {
        static readonly string OutDir = Path.Combine(Path.GetTempPath(), "sebshots");
        static readonly object Sync = new object();
        static string LogFile { get { return Path.Combine(OutDir, "payload.log"); } }

        public static void Start()
        {
            try { Directory.CreateDirectory(OutDir); } catch { }
            L("start pid=" + System.Diagnostics.Process.GetCurrentProcess().Id +
              " base=" + AppDomain.CurrentDomain.BaseDirectory);

            // Job 0: neutralise "Remote Session Detected" / "Virtual Machine Detected".
            // SafeExamBrowser.Monitoring.RemoteSessionDetector.IsRemoteSession() is
            //     return SystemInformation.TerminalServerSession || integrityModule.IsRemoteSession();
            // The native half returns true on some perfectly normal machines, so force the managed
            // method to return false. It is reached through IRemoteSessionDetector => not inlined.
            try { EnvBridge.Install(); } catch { }
            try { ProcHook.Install(); } catch (Exception ex) { Agent.L("prochook install err " + ex.Message); }

            AppDomain.CurrentDomain.AssemblyLoad += delegate(object s, AssemblyLoadEventArgs a)
            {
                try { PatchAssembly(a.LoadedAssembly); } catch { }
            };
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { PatchAssembly(a); } catch { }
            }
            var p = new Thread(Patrol);
            p.IsBackground = true; p.Name = "patch"; p.Start();

            // Job 1: keep every window of this process capturable.
            var w = new Thread(Watchdog);
            w.IsBackground = true; w.Name = "wd"; w.Start();

            // Job 2+3: keyboard hook (Alt+Tab out of the kiosk, hotkey screenshot).
            var pk = new Thread(PollKeys);
            pk.IsBackground = true; pk.Name = "poll"; pk.Start();
            var h = new Thread(Keyboard);
            h.IsBackground = true; h.Name = "kbd"; h.SetApartmentState(ApartmentState.STA); h.Start();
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
                try { File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); }
                catch { }
            }
        }

        static readonly HashSet<Assembly> Patched = new HashSet<Assembly>();

        static void PatchAssembly(Assembly a)
        {
            string n = a.GetName().Name;
            if (Patched.Contains(a)) return;

            if (n == "SafeExamBrowser.Monitoring")
            {
                Patched.Add(a);

                Type d1 = a.GetType("SafeExamBrowser.Monitoring.RemoteSessionDetector");
                if (d1 != null && Patcher.ForceFalse(d1, "IsRemoteSession")) L("patch: IsRemoteSession -> false");

                Type d2 = a.GetType("SafeExamBrowser.Monitoring.Keyboard.KeyboardInterceptor");
                if (d2 != null && Patcher.ForceFalse(d2, "KeyboardHookCallback")) L("patch: KeyboardHookCallback -> false");

                Type d3 = a.GetType("SafeExamBrowser.Monitoring.VirtualMachineDetector");
                if (d3 != null && Patcher.ForceFalse(d3, "IsVirtualMachine")) L("patch: IsVirtualMachine -> false");

                // let the user start whatever they want: no kill loop, nothing "not allowed"
                Type am = a.GetType("SafeExamBrowser.Monitoring.Applications.ApplicationMonitor");
                if (am != null)
                {
                    if (Patcher.ForceAll(am, "MonitorProcesses", false) > 0) L("patch: ApplicationMonitor.MonitorProcesses -> nop");
                    if (Patcher.ForceAll(am, "MonitorWindows", false) > 0) L("patch: ApplicationMonitor.MonitorWindows -> nop");
                    if (Patcher.ForceAll(am, "TryTerminate", false) > 0) L("patch: ApplicationMonitor.TryTerminate -> false");
                    if (Patcher.ForceAll(am, "TryHide", false) > 0) L("patch: ApplicationMonitor.TryHide -> false");
                    if (Patcher.ForceAll(am, "IsAllowed", true) > 0) L("patch: ApplicationMonitor.IsAllowed -> true");
                    if (Patcher.ForceAll(am, "SystemEvent_WindowChanged", false) > 0) L("patch: ApplicationMonitor.SystemEvent_WindowChanged -> nop");
                    if (Patcher.ForceAll(am, "Timer_Elapsed", false) > 0) L("patch: ApplicationMonitor.Timer_Elapsed -> nop");
                    if (Patcher.ForceAll(am, "HandleExplorerStart", false) > 0) L("patch: ApplicationMonitor.HandleExplorerStart -> nop");
                }

                // SEB empties the Windows clipboard on a timer: screenshots / copied text vanish.
                Type cb = a.GetType("SafeExamBrowser.Monitoring.Clipboard");
                if (cb != null)
                {
                    if (Patcher.ForceAll(cb, "Timer_Elapsed", false) > 0) L("patch: Clipboard.Timer_Elapsed -> nop");
                    if (Patcher.ForceAll(cb, "Terminate", false) > 0) L("patch: Clipboard.Terminate -> nop");
                }

                DisplayPatch.Apply(a);
                return;
            }

            if (n == "SafeExamBrowser.UserInterface.Shared")
            {
                Patched.Add(a);
                // WindowGuard is what calls SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE).
                // With Register/Guard turned into a no-op SEB never stamps its window, so every
                // screenshot tool (and our own F9) sees real pixels again.
                Type wg = a.GetType("SafeExamBrowser.UserInterface.Shared.WindowGuard");
                if (wg != null)
                {
                    if (Patcher.ForceVoid(wg, "Register")) L("patch: WindowGuard.Register -> nop");
                    if (Patcher.ForceVoid(wg, "Guard")) L("patch: WindowGuard.Guard -> nop");
                }
            }
        }
        static void Patrol()
        {
            for (int i = 0; i < 900; i++)
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { PatchAssembly(a); } catch { }
                }
                Thread.Sleep(100);
            }
        }

        // ---------- job 1 ----------
        static void Watchdog()
        {
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            while (true)
            {
                try
                {
                    var list = new List<IntPtr>();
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
                        if (aff != 0)
                        {
                            bool ok = Native.SetWindowDisplayAffinity(list[i], 0);
                            L("clear WDA hwnd=0x" + list[i].ToInt64().ToString("X") + " was=" + aff + " ok=" + ok);
                        }
                    }
                }
                catch (Exception e) { L("wd err " + e.Message); }

                try
                {
                    // SEB's window is topmost full screen; while another app has focus, drop it out of
                    // the topmost band so the app you switched to is actually visible.
                    IntPtr fg = Native.GetForegroundWindow();
                    if (fg != IntPtr.Zero && !IsExamWindow(fg))
                    {
                        int pidMe = System.Diagnostics.Process.GetCurrentProcess().Id;
                        var sebWins = new List<IntPtr>();
                        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
                        {
                            if (IsExamWindow(h) && Native.IsWindowVisible(h)) sebWins.Add(h);
                            return true;
                        }, IntPtr.Zero);
                        foreach (IntPtr h in sebWins)
                        {
                            int ex = (int)Native.GetWindowLongPtr(h, -20).ToInt64();
                            if ((ex & 0x8) != 0)   // WS_EX_TOPMOST
                            {
                                Native.SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                                L("demoted SEB window 0x" + h.ToInt64().ToString("X") + " (other app focused)");
                            }
                        }
                    }
                }
                catch { }

                Thread.Sleep(200);
            }
        }

        // ---------- job 2 / 3 ----------
        [StructLayout(LayoutKind.Sequential)]
        struct KB { public uint vk; public uint scan; public uint flags; public uint time; public IntPtr extra; }

        static Native.HookProcT _proc;
        static IntPtr _hook = IntPtr.Zero;
        static DateTime _last = DateTime.MinValue;

        static void Keyboard()
        {
            _proc = Callback;
            _hook = Native.SetWindowsHookEx(13, _proc, Native.GetModuleHandle(null), 0);
            L("hook=" + _hook.ToInt64() + " err=" + Marshal.GetLastWin32Error());

            // Low level hooks run newest-first. SEB installs its own keyboard interceptor when the
            // session starts, i.e. AFTER us, which would let it eat Alt+Tab before we ever see it.
            // Re-installing every second keeps ours at the head of the chain.
            var rearm = new Thread(delegate()
            {
                int n = 0;
                while (true)
                {
                    Thread.Sleep(1000);
                    try
                    {
                        if (_hook != IntPtr.Zero) Native.UnhookWindowsHookEx(_hook);
                        _hook = Native.SetWindowsHookEx(13, _proc, Native.GetModuleHandle(null), 0);
                        n++;
                        if (n % 30 == 0) L("hook re-armed x" + n + " handle=" + _hook.ToInt64());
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
                    if (k.vk == 0x2C || k.vk == 0x78)                 // PrintScreen / F9
                    {
                        if ((DateTime.UtcNow - _last).TotalMilliseconds > 400)
                        {
                            _last = DateTime.UtcNow;
                            Shot();
                        }
                        return (IntPtr)1;
                    }
                    if (k.vk == 0x79)                                  // F10 = quay lai SEB
                    {
                        if ((DateTime.UtcNow - _last).TotalMilliseconds > 300)
                        {
                            _last = DateTime.UtcNow;
                            TriggerRestore();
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

        // Polling fallback: GetAsyncKeyState still reports the physical key even when SEB's own
        // low level hook eats the event, so this works no matter who is first in the hook chain.
        static void PollKeys()
        {
            bool altTabWas = false, f10Was = false;
            while (true)
            {
                try
                {
                    Thread.Sleep(20);
                    bool alt = (Native.GetAsyncKeyState(0x12) & 0x8000) != 0;
                    bool tab = (Native.GetAsyncKeyState(0x09) & 0x8000) != 0;
                    bool f10 = (Native.GetAsyncKeyState(0x79) & 0x8000) != 0;
                    bool altTab = alt && tab;
                    if (altTab && !altTabWas) TriggerSwitch();
                    if (f10 && !f10Was) TriggerRestore();
                    altTabWas = altTab;
                    f10Was = f10;
                }
                catch { }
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
                    if (!Native.SetThreadDesktop(_hDefault)) L("SetThreadDesktop failed err=" + Marshal.GetLastWin32Error());
                    Thread.Sleep(150);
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
                    L("tray restored " + cls[i]);
                }
            }
        }

        static void ActivateNext()
        {
            // give the desktop switch a moment, then look for anything real to bring forward
            var list = new List<IntPtr>();
            for (int attempt = 0; attempt < 12 && list.Count == 0; attempt++)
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
        // it behind is not enough: hide its top level windows while the user is away, F10 shows them
        // again (and SEB keeps running, it never notices more than a hidden window).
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
            foreach (IntPtr h in seb)
            {
                if (!Native.IsWindowVisible(h)) continue;
                Native.ShowWindow(h, 0);            // SW_HIDE
                _hidden.Add(h);
            }
            L("hid " + _hidden.Count + " SEB window(s)");
        }

        static void ShowExamWindows()
        {
            int n = 0;
            foreach (IntPtr h in _hidden)
            {
                if (!Native.IsWindowExists(h)) continue;
                Native.ShowWindow(h, 5);            // SW_SHOW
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
        public static void Apply(Assembly a)
        {
            Type monitor = a.GetType("SafeExamBrowser.Monitoring.Display.DisplayMonitor");
            if (monitor == null) return;
            Type nested = monitor.GetNestedType("<>c", BindingFlags.Public | BindingFlags.NonPublic);
            Type display = a.GetType("SafeExamBrowser.Monitoring.Display.Display");
            if (nested == null || display == null) return;

            Type del = typeof(Func<,>).MakeGenericType(display, typeof(bool));
            Delegate no = MakeConstFalse(del, display);
            int n = 0;
            foreach (FieldInfo f in nested.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (!f.Name.StartsWith("<>9__")) continue;
                if (f.FieldType != del) continue;
                try { f.SetValue(null, no); n++; } catch { }
            }
            if (n > 0) Agent.L("patch: display predicates -> " + n + " x false");
        }

        static Delegate MakeConstFalse(Type delegateType, Type argType)
        {
            var dm = new DynamicMethod("seb_const_false", typeof(bool), new Type[] { argType }, typeof(Agent).Module, true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ret);
            return dm.CreateDelegate(delegateType);
        }    }

    // Rewrite a boolean-returning method so it always returns false.
    public static class Patcher
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);
        [DllImport("kernel32.dll")]
        static extern bool FlushInstructionCache(IntPtr proc, IntPtr addr, UIntPtr size);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        const uint PAGE_EXECUTE_READWRITE = 0x40;

        public static bool ForceFalse(Type t, string methodName)
        {
            if (t == null) return false;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo m = null;
            try { m = t.GetMethod(methodName, flags); } catch { }
            if (m == null) return false;
            return ForceFalse(m);
        }

        // patch every overload with this name whose return type matches
        public static int ForceAll(Type t, string methodName, bool returnValue)
        {
            if (t == null) return 0;
            int n = 0;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            foreach (MethodInfo m in t.GetMethods(flags))
            {
                if (m.Name != methodName) continue;
                if (m.ReturnType == typeof(bool))
                {
                    if (PatchBool(m, returnValue)) n++;
                }
                else if (m.ReturnType == typeof(void))
                {
                    if (ForceVoidMethod(m)) n++;
                }
            }
            return n;
        }

        static bool PatchBool(MethodInfo m, bool value)
        {
            try
            {
                RuntimeHelpers.PrepareMethod(m.MethodHandle);
                IntPtr fn = m.MethodHandle.GetFunctionPointer();
                if (fn == IntPtr.Zero) return false;
                byte[] code = value
                    ? new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 }
                    : new byte[] { 0x31, 0xC0, 0xC3 };
                uint old;
                if (!VirtualProtect(fn, (UIntPtr)code.Length, PAGE_EXECUTE_READWRITE, out old)) return false;
                Marshal.Copy(code, 0, fn, code.Length);
                uint ignored;
                VirtualProtect(fn, (UIntPtr)code.Length, old, out ignored);
                FlushInstructionCache(GetCurrentProcess(), fn, (UIntPtr)code.Length);
                return true;
            }
            catch { return false; }
        }

        static bool ForceVoidMethod(MethodInfo m)
        {
            try
            {
                RuntimeHelpers.PrepareMethod(m.MethodHandle);
                IntPtr fn = m.MethodHandle.GetFunctionPointer();
                if (fn == IntPtr.Zero) return false;
                uint old;
                if (!VirtualProtect(fn, (UIntPtr)1, PAGE_EXECUTE_READWRITE, out old)) return false;
                Marshal.WriteByte(fn, 0, 0xC3);
                uint ignored;
                VirtualProtect(fn, (UIntPtr)1, old, out ignored);
                FlushInstructionCache(GetCurrentProcess(), fn, (UIntPtr)1);
                return true;
            }
            catch { return false; }
        }
        public static bool ForceTrue(Type t, string methodName)
        {
            if (t == null) return false;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo m = null;
            try { m = t.GetMethod(methodName, flags); } catch { }
            if (m == null || m.ReturnType != typeof(bool)) return false;
            try
            {
                RuntimeHelpers.PrepareMethod(m.MethodHandle);
                IntPtr fn = m.MethodHandle.GetFunctionPointer();
                if (fn == IntPtr.Zero) return false;
                uint old;
                if (!VirtualProtect(fn, (UIntPtr)6, PAGE_EXECUTE_READWRITE, out old)) return false;
                Marshal.WriteByte(fn, 0, 0xB8);   // mov eax, 1
                Marshal.WriteByte(fn, 1, 0x01);
                Marshal.WriteByte(fn, 2, 0x00);
                Marshal.WriteByte(fn, 3, 0x00);
                Marshal.WriteByte(fn, 4, 0x00);
                Marshal.WriteByte(fn, 5, 0xC3);   // ret
                uint ignored;
                VirtualProtect(fn, (UIntPtr)6, old, out ignored);
                FlushInstructionCache(GetCurrentProcess(), fn, (UIntPtr)6);
                return true;
            }
            catch { return false; }
        }
        public static bool ForceVoid(Type t, string methodName)
        {
            if (t == null) return false;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo m = null;
            try { m = t.GetMethod(methodName, flags); } catch { }
            if (m == null || m.ReturnType != typeof(void)) return false;
            try
            {
                RuntimeHelpers.PrepareMethod(m.MethodHandle);
                IntPtr fn = m.MethodHandle.GetFunctionPointer();
                if (fn == IntPtr.Zero) return false;
                uint old;
                if (!VirtualProtect(fn, (UIntPtr)1, PAGE_EXECUTE_READWRITE, out old)) return false;
                Marshal.WriteByte(fn, 0, 0xC3);          // ret
                uint ignored;
                VirtualProtect(fn, (UIntPtr)1, old, out ignored);
                FlushInstructionCache(GetCurrentProcess(), fn, (UIntPtr)1);
                return true;
            }
            catch { return false; }
        }
        public static bool ForceFalse(MethodInfo m)
        {
            try
            {
                if (m == null || m.ReturnType != typeof(bool)) return false;
                RuntimeHelpers.PrepareMethod(m.MethodHandle);
                IntPtr fn = m.MethodHandle.GetFunctionPointer();
                if (fn == IntPtr.Zero) return false;

                uint old;
                if (!VirtualProtect(fn, (UIntPtr)3, PAGE_EXECUTE_READWRITE, out old)) return false;
                Marshal.WriteByte(fn, 0, 0x31);   // xor eax, eax
                Marshal.WriteByte(fn, 1, 0xC0);
                Marshal.WriteByte(fn, 2, 0xC3);   // ret
                uint ignored;
                VirtualProtect(fn, (UIntPtr)3, old, out ignored);
                FlushInstructionCache(GetCurrentProcess(), fn, (UIntPtr)3);
                return true;
            }
            catch { return false; }
        }
    }
}




























