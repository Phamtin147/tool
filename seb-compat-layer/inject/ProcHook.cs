using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SebPatch
{
    // OPT-IN last resort (SEBPATCH_PROCHOOK=1) for clients that rebuild a cleared environment block
    // before spawning their child processes.
    //
    // Status: EnvBridge.Install() already puts APPDOMAIN_MANAGER_* back into this process' own
    // environment, so every child inherits them unless the parent explicitly clears psi.Environment.
    // This JIT-entry detour only exists for that case. It is the most fragile construct of the whole
    // payload (12 raw bytes at a shared method entry, restore/re-arm on every call), therefore it is
    // disabled by default and every write is done with the other threads suspended.
    public static class ProcHook
    {
        const string ASM = "APPDOMAIN_MANAGER_ASM";
        const string TYP = "APPDOMAIN_MANAGER_TYPE";

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint prot, out uint old);
        [DllImport("kernel32.dll")]
        static extern bool FlushInstructionCache(IntPtr proc, IntPtr addr, UIntPtr size);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        const uint PAGE_EXECUTE_READWRITE = 0x40;
        const int STUB = 12;                        // mov rax, imm64 ; jmp rax

        static IntPtr _entry;
        static byte[] _original = new byte[STUB];
        static Func<ProcessStartInfo, Process> _detour;   // keep alive
        static object _gate = new object();
        static bool _installed;

        public static bool Install()
        {
            if (_installed) return true;
            try
            {
                MethodInfo m = typeof(Process).GetMethod("Start", BindingFlags.Public | BindingFlags.Static,
                    null, new Type[] { typeof(ProcessStartInfo) }, null);
                if (m == null) { Agent.L("prochook: Process.Start(psi) not found"); return false; }

                RuntimeHelpers.PrepareMethod(m.MethodHandle);
                _entry = m.MethodHandle.GetFunctionPointer();
                if (_entry == IntPtr.Zero) return false;

                Marshal.Copy(_entry, _original, 0, STUB);

                _detour = Detour;
                IntPtr target = Marshal.GetFunctionPointerForDelegate(_detour);
                Write(_entry, BuildStub(target));
                _installed = true;
                Agent.L("prochook: Process.Start(ProcessStartInfo) hooked at 0x" + _entry.ToInt64().ToString("X"));
                return true;
            }
            catch (Exception e) { Agent.L("prochook err " + e.Message); return false; }
        }

        static byte[] BuildStub(IntPtr target)
        {
            byte[] b = new byte[STUB];
            b[0] = 0x48; b[1] = 0xB8;                       // mov rax, imm64
            BitConverter.GetBytes(target.ToInt64()).CopyTo(b, 2);
            b[10] = 0xFF; b[11] = 0xE0;                     // jmp rax
            return b;
        }

        // freeze the other threads: a thread parked inside the 12 bytes we are restoring would
        // otherwise execute a torn instruction stream.
        static void Write(IntPtr addr, byte[] bytes)
        {
            Freezer.Run(delegate
            {
                uint old;
                VirtualProtect(addr, (UIntPtr)bytes.Length, PAGE_EXECUTE_READWRITE, out old);
                for (int i = 0; i < bytes.Length; i++) Marshal.WriteByte(addr, i, bytes[i]);
                uint ignored;
                VirtualProtect(addr, (UIntPtr)bytes.Length, old, out ignored);
                FlushInstructionCache(GetCurrentProcess(), addr, (UIntPtr)bytes.Length);
            });
        }

        static Process Detour(ProcessStartInfo psi)
        {
            Process ok = null;
            lock (_gate)
            {
                Write(_entry, _original);                   // disarm
                try
                {
                    string asm = Lookup(ASM), typ = Lookup(TYP);
                    if (psi != null && !string.IsNullOrEmpty(asm) && !string.IsNullOrEmpty(typ))
                    {
                        try
                        {
                            psi.EnvironmentVariables[ASM] = asm;
                            psi.EnvironmentVariables[TYP] = typ;
                            Agent.L("prochook: injected env into child '" + psi.FileName + "'");
                        }
                        catch (Exception e) { Agent.L("prochook: psi err " + e.Message); }
                    }
                    ok = Process.Start(psi);
                }
                finally
                {
                    Write(_entry, BuildStub(Marshal.GetFunctionPointerForDelegate(_detour)));  // re-arm
                }
            }
            return ok;
        }

        static string Lookup(string name)
        {
            string v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
            if (string.IsNullOrEmpty(v)) v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
            return v;
        }
    }
}
