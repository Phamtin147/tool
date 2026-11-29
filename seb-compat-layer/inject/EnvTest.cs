using System;
using System.Diagnostics;
using System.IO;

class EnvTest
{
    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory;
        Console.WriteLine("parent pid=" + Process.GetCurrentProcess().Id);
        var psi = new ProcessStartInfo(Path.Combine(dir, "SafeExamBrowserLoadTest.exe"), "\"" + dir + "\"");
        psi.UseShellExecute = false;
        psi.EnvironmentVariables.Clear();                 // exactly what SEB does
        psi.EnvironmentVariables["PATH"] = @"C:\Windows\System32";
        var p = Process.Start(psi);
        p.WaitForExit(8000);
    }
}
