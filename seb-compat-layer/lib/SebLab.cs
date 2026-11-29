using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SebLab
{
    public static class Api
    {
        public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }

        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_QUIT = 0x0012;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const int SW_SHOW = 5;
        public const int SW_RESTORE = 9;

        public const int VK_TAB = 0x09;
        public const int VK_ESCAPE = 0x1B;
        public const int VK_MENU = 0x12;
        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;
        public const int VK_SNAPSHOT = 0x2C;
        public const int VK_F9 = 0x78;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")]
        public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
        [DllImport("user32.dll")]
        public static extern bool TranslateMessage(ref MSG lpMsg);
        [DllImport("user32.dll")]
        public static extern IntPtr DispatchMessage(ref MSG lpMsg);
        [DllImport("user32.dll")]
        public static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr hWndParent, EnumProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);
        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        [DllImport("user32.dll")]
        public static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint pdwAffinity);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr OpenDesktop(string lpszDesktop, uint dwFlags, bool fInherit, uint dwDesiredAccess);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SwitchDesktop(IntPtr hDesktop);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool CloseDesktop(IntPtr hDesktop);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool GetUserObjectInformation(IntPtr hObj, int nIndex, StringBuilder pvInfo, int nLength, out int lpnLengthNeeded);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindowDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
        [DllImport("gdi32.dll")]
        public static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int w, int h, IntPtr hdcSrc, int xSrc, int ySrc, uint rop);
        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int w, int h);
        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObj);
        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObj);
        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);

        public const uint SRCCOPY = 0x00CC0020;
        public const uint WDA_NONE = 0x0;
        public const uint WDA_MONITOR = 0x1;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

        // ---------- helpers ----------

        public static string Text(IntPtr h)
        {
            int n = GetWindowTextLength(h) + 2;
            var sb = new StringBuilder(n);
            GetWindowText(h, sb, n);
            return sb.ToString();
        }

        public static string Cls(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            return sb.ToString();
        }

        public static uint Pid(IntPtr h)
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            return pid;
        }

        public static List<IntPtr> TopWindows(bool includeInvisible)
        {
            var list = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!includeInvisible && !IsWindowVisible(h)) return true;
                int ex = (int)GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                if ((ex & WS_EX_TOOLWINDOW) != 0) return true;
                list.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static IntPtr FindChildByClass(IntPtr parent, string cls)
        {
            IntPtr found = IntPtr.Zero;
            EnumChildWindows(parent, delegate(IntPtr h, IntPtr l)
            {
                if (Cls(h) == cls) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static void RestoreTaskbar()
        {
            string[] cls = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };
            for (int i = 0; i < cls.Length; i++)
            {
                IntPtr t = FindWindow(cls[i], null);
                if (t != IntPtr.Zero)
                {
                    ShowWindow(t, SW_SHOW);
                    SetWindowPos(t, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                }
            }
        }

        public static string DesktopName(IntPtr desk)
        {
            int need;
            var sb = new StringBuilder(256);
            if (!GetUserObjectInformation(desk, 2, sb, 512, out need)) return "?";
            return sb.ToString();
        }

        // ---------- capture ----------

        public static Bitmap Screen(int x, int y, int w, int h)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(x, y, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
            return bmp;
        }

        public static Bitmap PrintWin(IntPtr hwnd, bool fullContent)
        {
            Api.RECT r;
            if (!GetWindowRect(hwnd, out r)) return null;
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) return null;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr hdc = g.GetHdc();
                PrintWindow(hwnd, hdc, fullContent ? 2u : 0u);
                g.ReleaseHdc(hdc);
            }
            return bmp;
        }

        public static Bitmap BitBlitWin(IntPtr hwnd)
        {
            Api.RECT r;
            if (!GetWindowRect(hwnd, out r)) return null;
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) return null;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            IntPtr src = GetWindowDC(hwnd);
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr dst = g.GetHdc();
                BitBlt(dst, 0, 0, w, h, src, 0, 0, SRCCOPY);
                g.ReleaseHdc(dst);
            }
            ReleaseDC(hwnd, src);
            return bmp;
        }

        public static double Luma(Bitmap b, out int distinct)
        {
            var set = new HashSet<int>();
            long sum = 0; long n = 0;
            for (int y = 0; y < b.Height; y += 3)
                for (int x = 0; x < b.Width; x += 3)
                {
                    Color c = b.GetPixel(x, y);
                    sum += (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
                    if (set.Count < 4096) set.Add((c.R >> 3) * 1024 + (c.G >> 3) * 32 + (c.B >> 3));
                    n++;
                }
            distinct = set.Count;
            return n == 0 ? 0 : (double)sum / n;
        }

        public static void SavePng(Bitmap b, string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            b.Save(path, ImageFormat.Png);
        }
    }

    // ---------- Alt+Tab style switcher installed AFTER SEB's hook ----------
    public static class AltTab
    {
        static Api.HookProc _proc = HookCallback;   // keep delegate alive
        static IntPtr _hook = IntPtr.Zero;
        static int _idx = -1;
        static string _log;
        static DateTime _last = DateTime.MinValue;

        public static int SwallowCount = 0;

        public static IntPtr Install()
        {
            IntPtr mod = Api.GetModuleHandle(null);
            _hook = Api.SetWindowsHookEx(Api.WH_KEYBOARD_LL, _proc, mod, 0);
            return _hook;
        }

        static void L(string s)
        {
            if (_log == null) return;
            try { File.AppendAllText(_log, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { }
        }

        static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    int msg = (int)wParam;
                    if (msg == Api.WM_KEYDOWN || msg == Api.WM_SYSKEYDOWN)
                    {
                        Api.KBDLLHOOKSTRUCT k = (Api.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Api.KBDLLHOOKSTRUCT));
                        int vk = (int)k.vkCode;
                        bool alt = (Api.GetAsyncKeyState(Api.VK_MENU) & 0x8000) != 0;
                        if (vk == Api.VK_TAB && alt)
                        {
                            if ((DateTime.UtcNow - _last).TotalMilliseconds > 120)
                            {
                                _last = DateTime.UtcNow;
                                SwallowCount++;
                                Switch(1);
                                L("alt+tab -> switch, swallowed=" + SwallowCount);
                            }
                            return (IntPtr)1;   // swallow: shell/SEB never see it
                        }
                        if (vk == Api.VK_ESCAPE && alt)
                        {
                            RestoreAll();
                            L("alt+esc -> taskbar restore");
                            return (IntPtr)1;
                        }
                        if (vk == Api.VK_LWIN || vk == Api.VK_RWIN)
                        {
                            RestoreAll();
                            L("win key -> taskbar restore");
                            return (IntPtr)1;
                        }
                    }
                }
            }
            catch (Exception e) { L("ERR " + e.Message); }
            return Api.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        static void RestoreAll()
        {
            Api.RestoreTaskbar();
        }

        static void Switch(int dir)
        {
            RestoreAll();
            var wins = Candidates();
            if (wins.Count == 0) { L("no candidates"); return; }
            _idx = (_idx + dir + wins.Count) % wins.Count;
            IntPtr target = wins[_idx];
            Activate(target);
        }

        static List<IntPtr> Candidates()
        {
            var res = new List<IntPtr>();
            var all = Api.TopWindows(false);
            uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            for (int i = 0; i < all.Count; i++)
            {
                IntPtr h = all[i];
                Api.RECT r;
                if (!Api.GetWindowRect(h, out r)) continue;
                if (r.Right - r.Left < 60 || r.Bottom - r.Top < 60) continue;
                if (Api.Pid(h) == self) continue;
                string t = Api.Text(h);
                if (string.IsNullOrEmpty(t)) continue;
                res.Add(h);
            }
            return res;
        }

        static void Activate(IntPtr h)
        {
            if (Api.IsIconic(h)) Api.ShowWindow(h, Api.SW_RESTORE);
            Api.ShowWindow(h, Api.SW_SHOW);
            Api.SetWindowPos(h, Api.HWND_TOPMOST, 0, 0, 0, 0, Api.SWP_NOMOVE | Api.SWP_NOSIZE | Api.SWP_SHOWWINDOW);
            Api.BringWindowToTop(h);
            Api.SetForegroundWindow(h);
            Api.SwitchToThisWindow(h, true);
            L("activate pid=" + Api.Pid(h) + " cls=" + Api.Cls(h) + " title=" + Api.Text(h));
        }

        public static void Run(string logPath, int seconds)
        {
            _log = logPath;
            SetProcessDpi();
            IntPtr h = Install();
            L("hook=" + h + " err=" + Marshal.GetLastWin32Error());
            if (h == IntPtr.Zero) throw new InvalidOperationException("SetWindowsHookEx failed, err=" + Marshal.GetLastWin32Error());
            if (seconds > 0)
            {
                uint tid = Api.GetCurrentThreadId();
                var t = new Thread(delegate()
                {
                    Thread.Sleep(seconds * 1000);
                    Api.UnhookWindowsHookEx(_hook);
                    Api.PostThreadMessage(tid, Api.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                });
                t.IsBackground = true;
                t.Start();
            }
            Api.MSG msg;
            while (Api.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Api.TranslateMessage(ref msg);
                Api.DispatchMessage(ref msg);
            }
            Api.UnhookWindowsHookEx(_hook);
            L("exit");
        }

        public static void SetProcessDpi()
        {
            try { Api.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        }
    }

    // ---------- screenshot hotkey ----------
    public static class Snap
    {
        static Api.HookProc _proc = HookCallback;
        static IntPtr _hook = IntPtr.Zero;
        static string _outDir, _log;
        static int _n = 0;
        public static string LastResult = string.Empty;
        public static IntPtr Target = IntPtr.Zero;

        public static IntPtr Install()
        {
            IntPtr mod = Api.GetModuleHandle(null);
            _hook = Api.SetWindowsHookEx(Api.WH_KEYBOARD_LL, _proc, mod, 0);
            return _hook;
        }

        static void L(string s)
        {
            if (_log == null) return;
            try { File.AppendAllText(_log, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { }
        }

        static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && ((int)wParam == Api.WM_KEYDOWN || (int)wParam == Api.WM_SYSKEYDOWN))
                {
                    Api.KBDLLHOOKSTRUCT k = (Api.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Api.KBDLLHOOKSTRUCT));
                    if ((int)k.vkCode == Api.VK_SNAPSHOT || (int)k.vkCode == Api.VK_F9)
                    {
                        _n++;
                        string path = Path.Combine(_outDir, "snap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                        string r = Grab(path);
                        LastResult = r;
                        L("capture #" + _n + " -> " + r);
                        return (IntPtr)1;
                    }
                }
            }
            catch (Exception e) { L("ERR " + e.Message); }
            return Api.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        // Try 4 strategies, score each, save the best one.
        public static string Grab(string path)
        {
            IntPtr target = (Target != IntPtr.Zero) ? Target : FindSebWindow();
            var report = new StringBuilder();
            Bitmap best = null; double bestScore = -1; string bestName = "none";
            string[] names = { "screen", "printwindow-full", "printwindow", "bitblt" };
            for (int i = 0; i < 4; i++)
            {
                Bitmap b = null;
                try
                {
                    if (i == 0)
                    {
                        if (target != IntPtr.Zero)
                        {
                            Api.RECT r; Api.GetWindowRect(target, out r);
                            b = Api.Screen(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                        }
                    }
                    else if (i == 1) b = Api.PrintWin(target, true);
                    else if (i == 2) b = Api.PrintWin(target, false);
                    else b = Api.BitBlitWin(target);
                }
                catch (Exception e) { report.Append(names[i] + ":EXC(" + e.Message + ") "); continue; }
                if (b == null) { report.Append(names[i] + ":null "); continue; }
                int distinct;
                double luma = Api.Luma(b, out distinct);
                double score = distinct;
                report.Append(names[i] + "=luma" + luma.ToString("F1") + "/col" + distinct + " ");
                if (score > bestScore) { bestScore = score; if (best != null) best.Dispose(); best = b; bestName = names[i]; }
                else b.Dispose();
            }
            if (best == null) return "FAIL " + report;
            Api.SavePng(best, path);
            best.Dispose();
            return bestName + " -> " + path + "  [" + report + "]";
        }

        public static IntPtr FindSebWindow()
        {
            IntPtr found = IntPtr.Zero;
            var all = Api.TopWindows(false);
            for (int i = 0; i < all.Count; i++)
            {
                IntPtr h = all[i];
                Api.RECT r;
                if (!Api.GetWindowRect(h, out r)) continue;
                int w = r.Right - r.Left, ht = r.Bottom - r.Top;
                if (w < 400 || ht < 300) continue;
                string t = Api.Text(h).ToLowerInvariant();
                string c = Api.Cls(h);
                if (t.Contains("safe exam") || t.Contains("exam") || c.Contains("HwndWrapper"))
                {
                    found = h;
                    if (t.Contains("safe exam")) break;
                }
            }
            return found;
        }

        public static void Run(string outDir, string logPath, int seconds)
        {
            _outDir = outDir; _log = logPath;
            Directory.CreateDirectory(outDir);
            AltTab.SetProcessDpi();
            IntPtr h = Install();
            L("hook=" + h + " err=" + Marshal.GetLastWin32Error() + " target=" + FindSebWindow() + " out=" + outDir);
            if (h == IntPtr.Zero) throw new InvalidOperationException("hook failed err=" + Marshal.GetLastWin32Error());
            if (seconds > 0)
            {
                uint tid = Api.GetCurrentThreadId();
                var t = new Thread(delegate()
                {
                    Thread.Sleep(seconds * 1000);
                    Api.UnhookWindowsHookEx(_hook);
                    Api.PostThreadMessage(tid, Api.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                });
                t.IsBackground = true; t.Start();
            }
            Api.MSG msg;
            while (Api.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Api.TranslateMessage(ref msg);
                Api.DispatchMessage(ref msg);
            }
        }
    }
}

