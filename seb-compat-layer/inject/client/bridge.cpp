#include <windows.h>
#include <vcclr.h>
#using <System.dll>

using namespace System;
using namespace System::IO;
using namespace System::Reflection;

// Mixed-mode (C++/CLI) bridge dropped next to SafeExamBrowser.Client.exe.
// DllMain starts a thread that loads SebPatch.dll into the client's AppDomain and runs
// SebPatch.Entry.Run(), i.e. the exact same patches the Runtime already uses.

static WCHAR g_dir[MAX_PATH];

static void Log(String^ msg)
{
    try
    {
        String^ p = gcnew String(g_dir) + "inject.log";
        File::AppendAllText(p, DateTime::Now.ToString("HH:mm:ss.fff ") + msg + "\r\n");
    }
    catch (...) { }
}

static void RunManaged()
{
    try
    {
        Log("bridge: start");
        String^ dll = gcnew String(g_dir) + "SebPatch.dll";
        Assembly^ a = Assembly::LoadFrom(dll);
        Type^ t = a->GetType("SebPatch.Entry");
        if (t == nullptr) { Log("bridge: type not found"); return; }
        MethodInfo^ m = t->GetMethod("Run");
        array<Object^>^ args = gcnew array<Object^>(1);
        args[0] = "";
        m->Invoke(nullptr, args);
        Log("bridge: managed payload executed");
    }
    catch (Exception^ e) { Log("bridge: ERROR " + e->ToString()); }
    catch (...) { Log("bridge: unknown error"); }
}

static DWORD WINAPI Worker(LPVOID)
{
    RunManaged();
    return 0;
}

BOOL WINAPI DllMain(HINSTANCE inst, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(inst);
        GetModuleFileNameW(inst, g_dir, MAX_PATH);
        WCHAR* slash = wcsrchr(g_dir, L'\\');
        if (slash) *(slash + 1) = 0;
        CreateThread(NULL, 0, Worker, NULL, 0, NULL);
    }
    return TRUE;
}
