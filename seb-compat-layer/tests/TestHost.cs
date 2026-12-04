using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

// Smoke host for the payload: pretends to be a SEB process (process name must start with
// "SafeExamBrowser"), loads the real Monitoring/UI assemblies of the installed SEB and reports
// what the in-memory patches did to the JITted method entries.
class TestHost
{
    static int fails = 0;

    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : @"C:\Program Files\SafeExamBrowser\Application";
        Console.WriteLine("host pid=" + System.Diagnostics.Process.GetCurrentProcess().Id);
        Console.WriteLine("appdomain=" + AppDomain.CurrentDomain.FriendlyName);
        object dm = AppDomain.CurrentDomain.DomainManager;
        Console.WriteLine("DomainManager=" + (dm == null ? "<null>" : dm.GetType().FullName));
        Console.WriteLine("ASM=" + Environment.GetEnvironmentVariable("APPDOMAIN_MANAGER_ASM"));

        Assembly mon = Assembly.LoadFrom(System.IO.Path.Combine(dir, "SafeExamBrowser.Monitoring.dll"));
        Assembly ui = Assembly.LoadFrom(System.IO.Path.Combine(dir, "SafeExamBrowser.UserInterface.Shared.dll"));
        Thread.Sleep(1500);

        Check(mon, "SafeExamBrowser.Monitoring.RemoteSessionDetector", "IsRemoteSession", "31 C0 C3");
        Check(mon, "SafeExamBrowser.Monitoring.Keyboard.KeyboardInterceptor", "KeyboardHookCallback", "31 C0 C3");
        Check(mon, "SafeExamBrowser.Monitoring.Mouse.MouseInterceptor", "MouseHookCallback", "31 C0 C3");
        Check(mon, "SafeExamBrowser.Monitoring.Clipboard", "Timer_Elapsed", "C3");
        Check(mon, "SafeExamBrowser.Monitoring.Clipboard", "Terminate", "C3");
        Check(mon, "SafeExamBrowser.Monitoring.Applications.ApplicationMonitor", "MonitorProcesses", "C3");
        Check(mon, "SafeExamBrowser.Monitoring.Applications.ApplicationMonitor", "TryHide", "31 C0 C3");
        Check(mon, "SafeExamBrowser.Monitoring.Applications.ApplicationMonitor", "IsAllowed", "B8 01 00 00 00 C3");
        Check(ui, "SafeExamBrowser.UserInterface.Shared.WindowGuard", "Register", "C3");
        Check(ui, "SafeExamBrowser.UserInterface.Shared.WindowGuard", "Guard", "C3");
        Check(ui, "SafeExamBrowser.UserInterface.Shared.WindowGuard", "Triage", "C3");

        // display predicates: with the patch in place the delegate must answer false for null
        Type dm2 = mon.GetType("SafeExamBrowser.Monitoring.Display.DisplayMonitor");
        Type nested = dm2.GetNestedType("<>c", BindingFlags.Public | BindingFlags.NonPublic);
        int preds = 0, falsePreds = 0;
        foreach (FieldInfo f in nested.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
        {
            if (!f.Name.StartsWith("<>9__")) continue;
            preds++;
            object d = f.GetValue(null);
            if (d == null) continue;
            try { if (!(bool)((Delegate)d).DynamicInvoke(new object[] { null })) falsePreds++; }
            catch (TargetInvocationException) { /* unpatched lambda -> NullReference */ }
            catch (NullReferenceException) { }
        }
        Console.WriteLine((falsePreds == preds ? "PASS " : "FAIL ") + "display predicates " + falsePreds + "/" + preds);
        if (falsePreds != preds) fails++;

        Console.WriteLine(fails == 0 ? "RESULT: ALL PATCHES APPLIED" : "RESULT: " + fails + " FAILURE(S)");
        Environment.ExitCode = fails == 0 ? 0 : 1;
    }

    static void Check(Assembly a, string type, string method, string expect)
    {
        Type t = a.GetType(type);
        if (t == null) { Console.WriteLine("MISS type " + type); fails++; return; }
        MethodInfo m = null;
        foreach (MethodInfo x in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            if (x.Name == method) { m = x; break; }
        if (m == null) { Console.WriteLine("MISS method " + type + "." + method); fails++; return; }
        RuntimeHelpers.PrepareMethod(m.MethodHandle);
        IntPtr p = m.MethodHandle.GetFunctionPointer();
        string got = "";
        int n = expect.Split(' ').Length;
        for (int i = 0; i < n; i++) got += Marshal.ReadByte(p, i).ToString("X2") + (i + 1 < n ? " " : "");
        bool ok = got == expect;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + type.Split('.')[type.Split('.').Length - 1] + "." + method + "  got=[" + got + "] want=[" + expect + "]");
        if (!ok) fails++;
    }
}
