using System;

namespace SebPatch
{
    // The CLR consumes APPDOMAIN_MANAGER_* while creating the AppDomain and REMOVES them from the
    // process environment block. Any child process the exam client spawns then inherits an
    // environment without them, which is why SafeExamBrowser.Client.exe never got the payload.
    // Putting them back into our own process environment makes every child inherit them again.
    public static class EnvBridge
    {
        const string ASM = "APPDOMAIN_MANAGER_ASM";
        const string TYP = "APPDOMAIN_MANAGER_TYPE";

        public static void Install()
        {
            try
            {
                string asm = Lookup(ASM);
                string typ = Lookup(TYP);
                if (string.IsNullOrEmpty(asm) || string.IsNullOrEmpty(typ)) { Agent.L("envbridge: no values found"); return; }
                Environment.SetEnvironmentVariable(ASM, asm);
                Environment.SetEnvironmentVariable(TYP, typ);
                Agent.L("envbridge: re-exported " + ASM);
            }
            catch (Exception e) { Agent.L("envbridge err " + e.Message); }
        }

        static string Lookup(string name)
        {
            string v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
            if (string.IsNullOrEmpty(v)) v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
            if (string.IsNullOrEmpty(v)) v = Environment.GetEnvironmentVariable(name);
            return v;
        }
    }
}
