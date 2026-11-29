using System;
using System.IO;
using System.Reflection;
using System.Threading;

// Loads the real SEB Monitoring assembly so the injected payload can patch it, then reports
// what the cached display predicates point at.
class LoadTest
{
    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory;
        Console.WriteLine("child pid=" + System.Diagnostics.Process.GetCurrentProcess().Id + " ASM=" + (Environment.GetEnvironmentVariable("APPDOMAIN_MANAGER_ASM") != null));
        Assembly a = Assembly.LoadFrom(Path.Combine(dir, "SafeExamBrowser.Monitoring.dll"));
        Console.WriteLine("loaded: " + a.FullName);

        Type t = a.GetType("SafeExamBrowser.Monitoring.Display.DisplayMonitor");
        Type nested = t.GetNestedType("<>c", BindingFlags.Public | BindingFlags.NonPublic);
        foreach (FieldInfo f in nested.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
        {
            if (!f.Name.StartsWith("<>9__")) continue;
            object v = f.GetValue(null);
            Console.WriteLine("  " + f.Name + " = " + (v == null ? "<null>" : v.GetType().Name + " / " +
                ((Delegate)v).Method.Name));
        }

        MethodInfo rm = a.GetType("SafeExamBrowser.Monitoring.RemoteSessionDetector")
            .GetMethod("IsRemoteSession", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Console.WriteLine("  IsRemoteSession entry: " + Hex(rm));

        Thread.Sleep(1200);
    }

    static string Hex(MethodInfo m)
    {
        IntPtr p = m.MethodHandle.GetFunctionPointer();
        string s = "";
        for (int i = 0; i < 6; i++) s += System.Runtime.InteropServices.Marshal.ReadByte(p, i).ToString("X2") + " ";
        return s;
    }
}

