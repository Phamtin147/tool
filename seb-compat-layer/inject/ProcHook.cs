using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SebPatch
{
    // Last resort that needs no native compiler:
    // patch the JITted entry of System.Diagnostics.Process.Start(ProcessStartInfo) so that every
    // child the exam runtime spawns gets APPDOMAIN_MANAGER_* injected, even if SEB builds a
    // cleared environment block. Self-restoring hook (no trampoline): we put the original bytes
    // back, call the real method, then re-arm.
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
                byte[] stub = BuildStub(target);
                Write(_entry, stub);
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

        static void Write(IntPtr addr, byte[] bytes)
        {
            uint old;
            VirtualProtect(addr, (UIntPtr)bytes.Length, PAGE_EXECUTE_READWRITE, out old);
            Marshal.Copy(bytes, 0, addr, bytes.Length);
            uint ignored;
            VirtualProtect(addr, (UIntPtr)bytes.Length, old, out ignored);
            FlushInstructionCache(GetCurrentProcess(), addr, (UIntPtr)bytes.Length);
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

