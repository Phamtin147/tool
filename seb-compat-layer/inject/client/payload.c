#include <windows.h>
#include <metahost.h>
#include <stdio.h>

#pragma comment(lib, "mscoree.lib")

// Injected into SafeExamBrowser.Client.exe. Starts the managed payload
// (SebPatch.Entry.Run) inside the client's default AppDomain via the CLR hosting API.

static WCHAR g_managed[MAX_PATH];
static WCHAR g_log[MAX_PATH];

static void LogA(const char* msg)
{
    HANDLE h = CreateFileW(g_log, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL,
                           OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h == INVALID_HANDLE_VALUE) return;
    DWORD written = 0;
    SetFilePointer(h, 0, NULL, FILE_END);
    WriteFile(h, msg, (DWORD)lstrlenA(msg), &written, NULL);
    WriteFile(h, "\r\n", 2, &written, NULL);
    CloseHandle(h);
}

typedef HRESULT (STDAPICALLTYPE *PFN_CLRCreateInstance)(REFCLSID, REFIID, LPVOID*);

static DWORD WINAPI Worker(LPVOID unused)
{
    LogA("payload: worker started");

    HMODULE mscoree = LoadLibraryW(L"mscoree.dll");
    if (!mscoree) { LogA("payload: mscoree not found"); return 1; }

    PFN_CLRCreateInstance create = (PFN_CLRCreateInstance)GetProcAddress(mscoree, "CLRCreateInstance");
    if (!create) { LogA("payload: CLRCreateInstance missing"); return 1; }

    ICLRMetaHost* meta = NULL;
    HRESULT hr = create(CLSID_CLRMetaHost, IID_ICLRMetaHost, (LPVOID*)&meta);
    if (FAILED(hr) || !meta) { LogA("payload: meta host failed"); return 1; }

    ICLRRuntimeInfo* info = NULL;
    hr = meta->GetRuntime(L"v4.0.30319", IID_ICLRRuntimeInfo, (LPVOID*)&info);
    if (FAILED(hr) || !info) { LogA("payload: runtime info failed"); meta->Release(); return 1; }

    ICLRRuntimeHost* host = NULL;
    hr = info->GetInterface(CLSID_CLRRuntimeHost, IID_ICLRRuntimeHost, (LPVOID*)&host);
    if (FAILED(hr) || !host) { LogA("payload: runtime host failed"); info->Release(); meta->Release(); return 1; }

    DWORD ret = 0;
    hr = host->ExecuteInDefaultAppDomain(g_managed, L"SebPatch.Entry", L"Run", L"", &ret);
    if (FAILED(hr)) LogA("payload: ExecuteInDefaultAppDomain FAILED"); else LogA("payload: managed code ran");

    host->Release();
    info->Release();
    meta->Release();
    return 0;
}

BOOL WINAPI DllMain(HINSTANCE inst, DWORD reason, LPVOID reserved)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(inst);
        GetModuleFileNameW(inst, g_managed, MAX_PATH);
        WCHAR* slash = wcsrchr(g_managed, L'\\');
        if (slash) *(slash + 1) = 0;
        lstrcpynW(g_log, g_managed, MAX_PATH);
        lstrcatW(g_log, L"inject.log");
        lstrcatW(g_managed, L"SebPatch.dll");

        CreateThread(NULL, 0, Worker, NULL, 0, NULL);
    }
    return TRUE;
}
