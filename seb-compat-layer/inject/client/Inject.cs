using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

// Minimal remote LoadLibrary injector (works for any process the caller can open).
class Inject
{
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, UIntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateRemoteThread(IntPtr h, IntPtr attr, UIntPtr stack, IntPtr start, IntPtr param, uint flags, out uint tid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeThread(IntPtr h, out uint code);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr mod, string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);

    const uint PROCESS_ALL = 0x1F0FFF;
    const uint MEM_COMMIT_RESERVE = 0x3000;
    const uint PAGE_RW = 0x04;

    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: Inject.exe <processName|pid> <dllPath>");
            return 2;
        }

        int pid;
        if (!int.TryParse(args[0], out pid))
        {
            var procs = Process.GetProcessesByName(args[0]);
            if (procs.Length == 0) { Console.WriteLine("process not found: " + args[0]); return 3; }
            pid = procs[0].Id;
        }

        string dll = Path.GetFullPath(args[1]);
        if (!File.Exists(dll)) { Console.WriteLine("dll not found: " + dll); return 4; }

        IntPtr h = OpenProcess(PROCESS_ALL, false, pid);
        if (h == IntPtr.Zero) { Console.WriteLine("OpenProcess failed, err=" + Marshal.GetLastWin32Error() + " (run as admin?)"); return 5; }

        byte[] bytes = System.Text.Encoding.Unicode.GetBytes(dll + "\0");
        IntPtr remote = VirtualAllocEx(h, IntPtr.Zero, (UIntPtr)bytes.Length, MEM_COMMIT_RESERVE, PAGE_RW);
        if (remote == IntPtr.Zero) { Console.WriteLine("VirtualAllocEx failed err=" + Marshal.GetLastWin32Error()); return 6; }

        UIntPtr written;
        if (!WriteProcessMemory(h, remote, bytes, (UIntPtr)bytes.Length, out written)) { Console.WriteLine("WriteProcessMemory failed err=" + Marshal.GetLastWin32Error()); return 7; }

        IntPtr loadLibrary = GetProcAddress(GetModuleHandle("kernel32.dll"), "LoadLibraryW");
        uint tid;
        IntPtr thread = CreateRemoteThread(h, IntPtr.Zero, UIntPtr.Zero, loadLibrary, remote, 0, out tid);
        if (thread == IntPtr.Zero) { Console.WriteLine("CreateRemoteThread failed err=" + Marshal.GetLastWin32Error()); return 8; }

        WaitForSingleObject(thread, 10000);
        uint code;
        GetExitCodeThread(thread, out code);
        CloseHandle(thread);
        CloseHandle(h);
        Console.WriteLine("injected into pid " + pid + " -> " + dll + "  (module handle: 0x" + code.ToString("X") + ")");
        return code == 0 ? 9 : 0;
    }
}
