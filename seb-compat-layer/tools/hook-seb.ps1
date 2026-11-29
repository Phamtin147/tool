# hook-seb.ps1 - Simulates the exam client: installs a low-level keyboard hook that EATS Alt+Tab.
# Used to prove that a hook installed LATER still sees the key first.
param([int]$Seconds = 10, [string]$Log = "$PSScriptRoot\..\out\seb_hook.log")
$ErrorActionPreference = 'Stop'

if (-not ('FakeSeb.Hook' -as [type])) {
Add-Type -Language CSharp -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace FakeSeb {
  public static class Hook {
    public delegate IntPtr Proc(int nCode, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] public struct KB { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x; public int y; }

    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint tid);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string s);
    [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int v);

    static Proc _p = Callback;
    static IntPtr _h = IntPtr.Zero;
    static string _log = "seb_hook.log";
    public static int Eaten = 0;

    static void L(string s) { try { File.AppendAllText(_log, DateTime.Now.ToString("HH:mm:ss.fff") + " FAKE-SEB " + s + Environment.NewLine); } catch { } }

    static IntPtr Callback(int n, IntPtr w, IntPtr l) {
      if (n >= 0 && ((int)w == 0x100 || (int)w == 0x104)) {
        KB k = (KB)Marshal.PtrToStructure(l, typeof(KB));
        if ((int)k.vkCode == 0x09 && (GetAsyncKeyState(0x12) & 0x8000) != 0) {
          Eaten++;
          L("Alt+Tab EATEN (total " + Eaten + ")");
          return (IntPtr)1;
        }
      }
      return CallNextHookEx(_h, n, w, l);
    }

    public static void Run(string log, int seconds) {
      _log = log;
      _h = SetWindowsHookEx(13, _p, GetModuleHandle(null), 0);
      L("installed hook=" + _h + " err=" + Marshal.GetLastWin32Error());
      uint tid = GetCurrentThreadId();
      var t = new Thread(delegate() { Thread.Sleep(seconds * 1000); UnhookWindowsHookEx(_h); PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero); });
      t.IsBackground = true; t.Start();
      MSG m;
      while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
      L("exit, eaten=" + Eaten);
    }
  }
}
'@
}
New-Item -ItemType Directory -Force -Path (Split-Path $Log) | Out-Null
[FakeSeb.Hook]::Run($Log, $Seconds)
