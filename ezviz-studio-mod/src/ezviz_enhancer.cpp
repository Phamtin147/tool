#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>
#include <string>
#include <vector>
#include <unordered_map>
#include <unordered_set>

#include "winmm_proxy.inc"

// ============================================================================
// Logging
// ============================================================================
static CRITICAL_SECTION g_logCs;
static wchar_t g_logPath[MAX_PATH] = { 0 };

static void InitLogPath() {
    InitializeCriticalSection(&g_logCs);
    if (GetFileAttributesW(L"F:\\camera\\ezviz-studio-enhancer") != INVALID_FILE_ATTRIBUTES) {
        lstrcpynW(g_logPath, L"F:\\camera\\ezviz-studio-enhancer\\enhancer.log", MAX_PATH);
    } else {
        wchar_t tmp[MAX_PATH] = { 0 };
        GetTempPathW(MAX_PATH, tmp);
        swprintf_s(g_logPath, MAX_PATH, L"%sezviz_enhancer.log", tmp);
    }
}

static void LogMsg(const char* fmt, ...) {
    if (!g_logPath[0]) return;
    EnterCriticalSection(&g_logCs);
    FILE* f = _wfopen(g_logPath, L"a");
    if (f) {
        SYSTEMTIME st;
        GetLocalTime(&st);
        fprintf(f, "[%04d-%02d-%02d %02d:%02d:%02d.%03d] ",
                st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond, st.wMilliseconds);
        va_list ap;
        va_start(ap, fmt);
        vfprintf(f, fmt, ap);
        va_end(ap);
        fprintf(f, "\n");
        fclose(f);
    }
    LeaveCriticalSection(&g_logCs);
}

// ============================================================================
// Part 1: Hikvision MPEG-PS Audio Fixer + Real-Time Chronological Renamer
// ============================================================================

static int FindBytes(const uint8_t* buf, size_t len, const uint8_t* pat, size_t patLen, size_t start = 0) {
    if (patLen == 0 || len < patLen || start > len - patLen) return -1;
    for (size_t i = start; i <= len - patLen; ++i) {
        if (buf[i] == pat[0] && memcmp(buf + i, pat, patLen) == 0) {
            return (int)i;
        }
    }
    return -1;
}

static int RFindBytes(const uint8_t* buf, size_t len, const uint8_t* pat, size_t patLen) {
    if (patLen == 0 || len < patLen) return -1;
    for (size_t i = len - patLen + 1; i-- > 0;) {
        if (buf[i] == pat[0] && memcmp(buf + i, pat, patLen) == 0) {
            return (int)i;
        }
    }
    return -1;
}

static uint64_t ParseScr(const uint8_t* b) {
    uint64_t b0 = b[0], b1 = b[1], b2 = b[2], b3 = b[3], b4 = b[4];
    return (((b0 >> 3) & 0x07ULL) << 30)
         | ((b0 & 0x03ULL) << 28)
         | (b1 << 20)
         | (((b2 >> 3) & 0x1FULL) << 15)
         | ((b2 & 0x03ULL) << 13)
         | (b3 << 5)
         | ((b4 >> 3) & 0x1FULL);
}

static bool ParseHikPsmTime(const uint8_t* buf, size_t len, SYSTEMTIME* outLocal, uint32_t* outMs) {
    static const uint8_t kPsm[4] = { 0x00, 0x00, 0x01, 0xBC };
    static const uint8_t kHk[4]  = { 0x48, 0x4B, 0x01, 0x00 };
    int ibc = FindBytes(buf, len, kPsm, 4, 0);
    if (ibc < 0) return false;
    size_t searchEnd = (size_t)ibc + 32;
    if (searchEnd > len) searchEnd = len;
    int hk = FindBytes(buf, searchEnd, kHk, 4, (size_t)ibc);
    if (hk < 0 || (size_t)hk + 10 > len) return false;

    uint64_t val = 0;
    for (int i = 0; i < 6; ++i) {
        val = (val << 8) | buf[hk + 4 + i];
    }
    int yr = (int)((val >> 40) & 0xFF) + 2000;
    int mo = (int)((val >> 36) & 0x0F);
    int dy = (int)((val >> 31) & 0x1F);
    int hr = (int)((val >> 26) & 0x1F);
    int mi = (int)((val >> 20) & 0x3F);
    int sc = (int)((val >> 14) & 0x3F);
    int ms = (int)((val >> 4)  & 0x3FF);

    if (yr < 2010 || yr > 2099 || mo < 1 || mo > 12 || dy < 1 || dy > 31 ||
        hr > 23 || mi > 59 || sc > 59) {
        return false;
    }

    SYSTEMTIME st = { 0 };
    st.wYear = (WORD)yr;
    st.wMonth = (WORD)mo;
    st.wDay = (WORD)dy;
    st.wHour = (WORD)hr;
    st.wMinute = (WORD)mi;
    st.wSecond = (WORD)sc;
    st.wMilliseconds = 0;

    // Normalize ms (can be 0..1000) via FILETIME arithmetic
    FILETIME ft = { 0 };
    if (!SystemTimeToFileTime(&st, &ft)) return false;
    ULARGE_INTEGER ui;
    ui.LowPart = ft.dwLowDateTime;
    ui.HighPart = ft.dwHighDateTime;
    ui.QuadPart += (uint64_t)ms * 10000ULL;
    ft.dwLowDateTime = ui.LowPart;
    ft.dwHighDateTime = ui.HighPart;
    if (!FileTimeToSystemTime(&ft, outLocal)) return false;
    if (outMs) *outMs = (uint32_t)ms;
    return true;
}

static bool AddSecondsToSystemTime(const SYSTEMTIME& baseSt, double addSec, SYSTEMTIME* outSt) {
    FILETIME ft = { 0 };
    if (!SystemTimeToFileTime(&baseSt, &ft)) return false;
    ULARGE_INTEGER ui;
    ui.LowPart = ft.dwLowDateTime;
    ui.HighPart = ft.dwHighDateTime;
    if (addSec < 0.0) addSec = 0.0;
    ui.QuadPart += (uint64_t)(addSec * 10000000.0);
    ft.dwLowDateTime = ui.LowPart;
    ft.dwHighDateTime = ui.HighPart;
    return FileTimeToSystemTime(&ft, outSt) != FALSE;
}

static void SetFileTimesFromLocalSystemTime(const wchar_t* path, const SYSTEMTIME& localSt) {
    SYSTEMTIME utcSt = { 0 };
    FILETIME utcFt = { 0 };
    if (!TzSpecificLocalTimeToSystemTime(NULL, &localSt, &utcSt)) {
        FILETIME localFt = { 0 };
        if (!SystemTimeToFileTime(&localSt, &localFt)) return;
        if (!LocalFileTimeToFileTime(&localFt, &utcFt)) return;
    } else {
        if (!SystemTimeToFileTime(&utcSt, &utcFt)) return;
    }
    HANDLE h = CreateFileW(path, FILE_WRITE_ATTRIBUTES, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                           NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h != INVALID_HANDLE_VALUE) {
        SetFileTime(h, &utcFt, NULL, &utcFt);
        CloseHandle(h);
    }
}

static bool HasDatePrefix(const std::wstring& name) {
    // Matches YYYY-MM-DD_HHhMMmSSs-
    if (name.size() < 21) return false;
    return iswdigit(name[0]) && iswdigit(name[1]) && iswdigit(name[2]) && iswdigit(name[3])
        && name[4] == L'-' && iswdigit(name[5]) && iswdigit(name[6])
        && name[7] == L'-' && iswdigit(name[8]) && iswdigit(name[9])
        && name[10] == L'_' && iswdigit(name[11]) && iswdigit(name[12]) && name[13] == L'h';
}

static bool PostProcessDownloadedVideoW(const wchar_t* inputPath) {
    if (!inputPath || !inputPath[0]) return false;

    // Wait up to 4 seconds for HCNetSDK to release the file handle completely
    HANDLE hCheck = INVALID_HANDLE_VALUE;
    for (int attempt = 0; attempt < 40; ++attempt) {
        hCheck = CreateFileW(inputPath, GENERIC_READ | GENERIC_WRITE, 0, NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
        if (hCheck != INVALID_HANDLE_VALUE) break;
        Sleep(100);
    }
    if (hCheck == INVALID_HANDLE_VALUE) {
        LogMsg("PostProcess: failed to open exclusively (err=%lu)", GetLastError());
        return false;
    }

    LARGE_INTEGER fileSizeLI = { 0 };
    GetFileSizeEx(hCheck, &fileSizeLI);
    uint64_t fileSize = (uint64_t)fileSizeLI.QuadPart;
    if (fileSize < 4096) {
        CloseHandle(hCheck);
        LogMsg("PostProcess: skipped tiny file (%llu bytes)", fileSize);
        return false;
    }

    std::vector<uint8_t> head(8192);
    DWORD bytesRead = 0;
    ReadFile(hCheck, head.data(), (DWORD)head.size(), &bytesRead, NULL);
    CloseHandle(hCheck);

    static const uint8_t kBa[4] = { 0x00, 0x00, 0x01, 0xBA };
    static const uint8_t kBc[4] = { 0x00, 0x00, 0x01, 0xBC };
    static const uint8_t kC0[4] = { 0x00, 0x00, 0x01, 0xC0 };

    int iba = FindBytes(head.data(), bytesRead, kBa, 4, 0);
    int ibc = FindBytes(head.data(), bytesRead, kBc, 4, 0);
    int ic0 = FindBytes(head.data(), bytesRead, kC0, 4, 0);

    // Step 1: Trim stray pre-PSM 0xC0 audio packet so MPC-HC / VLC / PotPlayer play AAC audio cleanly
    if (iba > 0 && ibc > iba && ic0 >= 0 && ic0 < ibc) {
        std::wstring tmpPath = std::wstring(inputPath) + L".ezfix.tmp";
        HANDLE hSrc = CreateFileW(inputPath, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, NULL);
        HANDLE hDst = CreateFileW(tmpPath.c_str(), GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, FILE_FLAG_SEQUENTIAL_SCAN, NULL);
        bool copyOk = false;
        if (hSrc != INVALID_HANDLE_VALUE && hDst != INVALID_HANDLE_VALUE) {
            LARGE_INTEGER seekPos;
            seekPos.QuadPart = iba;
            if (SetFilePointerEx(hSrc, seekPos, NULL, FILE_BEGIN)) {
                std::vector<uint8_t> buf(4 * 1024 * 1024);
                DWORD r = 0, w = 0;
                copyOk = true;
                while (ReadFile(hSrc, buf.data(), (DWORD)buf.size(), &r, NULL) && r > 0) {
                    if (!WriteFile(hDst, buf.data(), r, &w, NULL) || w != r) {
                        copyOk = false;
                        break;
                    }
                }
            }
        }
        if (hSrc != INVALID_HANDLE_VALUE) CloseHandle(hSrc);
        if (hDst != INVALID_HANDLE_VALUE) CloseHandle(hDst);

        if (copyOk) {
            if (MoveFileExW(tmpPath.c_str(), inputPath, MOVEFILE_REPLACE_EXISTING)) {
                LogMsg("AUDIO FIXED: trimmed %d stray pre-PSM bytes (fileSize=%llu)", iba, fileSize);
            } else {
                DeleteFileW(tmpPath.c_str());
                LogMsg("AUDIO FIX WARN: MoveFileExW failed (err=%lu)", GetLastError());
            }
        } else {
            DeleteFileW(tmpPath.c_str());
            LogMsg("AUDIO FIX WARN: stream copy failed (err=%lu)", GetLastError());
        }
    }

    // Step 2: Read Hikvision PSM wall-clock start time & 90kHz SCR end time
    HANDLE hMeta = CreateFileW(inputPath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    if (hMeta == INVALID_HANDLE_VALUE) return false;

    GetFileSizeEx(hMeta, &fileSizeLI);
    fileSize = (uint64_t)fileSizeLI.QuadPart;

    size_t headSz = (size_t)(fileSize < 65536ULL ? fileSize : 65536ULL);
    std::vector<uint8_t> mHead(headSz);
    DWORD rHead = 0;
    ReadFile(hMeta, mHead.data(), (DWORD)headSz, &rHead, NULL);

    size_t tailSz = (size_t)(fileSize < 262144ULL ? fileSize : 262144ULL);
    std::vector<uint8_t> mTail(tailSz);
    LARGE_INTEGER tailPos;
    tailPos.QuadPart = (LONGLONG)(fileSize - tailSz);
    SetFilePointerEx(hMeta, tailPos, NULL, FILE_BEGIN);
    DWORD rTail = 0;
    ReadFile(hMeta, mTail.data(), (DWORD)tailSz, &rTail, NULL);
    CloseHandle(hMeta);

    SYSTEMTIME stStart = { 0 };
    if (!ParseHikPsmTime(mHead.data(), rHead, &stStart, NULL)) {
        LogMsg("PostProcess: no Hikvision PSM timestamp found, leaving filename unchanged.");
        return true;
    }

    int i1 = FindBytes(mHead.data(), rHead, kBa, 4, 0);
    int i2 = RFindBytes(mTail.data(), rTail, kBa, 4);
    double durSec = 0.0;
    if (i1 >= 0 && (size_t)i1 + 10 <= rHead && i2 >= 0 && (size_t)i2 + 10 <= rTail) {
        uint64_t scr0 = ParseScr(mHead.data() + i1 + 4);
        uint64_t scr1 = ParseScr(mTail.data() + i2 + 4);
        if (scr1 >= scr0) {
            durSec = (double)(scr1 - scr0) / 90000.0;
        }
    }

    SYSTEMTIME stEnd = stStart;
    AddSecondsToSystemTime(stStart, durSec, &stEnd);

    // Build chronological filename: YYYY-MM-DD_HHhMMmSSs-HHhMMmSSs_<origStem>.mp4
    std::wstring full(inputPath);
    size_t slash = full.find_last_of(L"\\/");
    std::wstring dir = (slash == std::wstring::npos) ? L"" : full.substr(0, slash + 1);
    std::wstring fname = (slash == std::wstring::npos) ? full : full.substr(slash + 1);

    std::wstring finalPath = full;
    if (!HasDatePrefix(fname)) {
        size_t dot = fname.find_last_of(L'.');
        std::wstring stem = (dot == std::wstring::npos) ? fname : fname.substr(0, dot);
        std::wstring ext  = (dot == std::wstring::npos) ? L".mp4" : fname.substr(dot);

        wchar_t prefix[128] = { 0 };
        swprintf_s(prefix, 128, L"%04u-%02u-%02u_%02uh%02um%02us-%02uh%02um%02us_",
                   stStart.wYear, stStart.wMonth, stStart.wDay,
                   stStart.wHour, stStart.wMinute, stStart.wSecond,
                   stEnd.wHour, stEnd.wMinute, stEnd.wSecond);

        std::wstring candidate = dir + prefix + stem + ext;
        for (int n = 1; n <= 99 && GetFileAttributesW(candidate.c_str()) != INVALID_FILE_ATTRIBUTES; ++n) {
            wchar_t suf[16];
            swprintf_s(suf, 16, L"_%d", n);
            candidate = dir + prefix + stem + suf + ext;
        }

        if (MoveFileW(full.c_str(), candidate.c_str())) {
            finalPath = candidate;
            LogMsg("RENAMED: %04u-%02u-%02u %02u:%02u:%02u -> %02u:%02u:%02u (dur=%.1fs)",
                   stStart.wYear, stStart.wMonth, stStart.wDay,
                   stStart.wHour, stStart.wMinute, stStart.wSecond,
                   stEnd.wHour, stEnd.wMinute, stEnd.wSecond, durSec);
        } else {
            LogMsg("RENAME WARN: MoveFileW failed (err=%lu)", GetLastError());
        }
    }

    SetFileTimesFromLocalSystemTime(finalPath.c_str(), stStart);
    return true;
}

extern "C" BOOL __stdcall EzvizTestPostProcessFileW(const wchar_t* path) {
    if (!g_logPath[0]) InitLogPath();
    return PostProcessDownloadedVideoW(path) ? TRUE : FALSE;
}

// ============================================================================
// Part 2: In-Memory IAT Hook on ShowRemConfig.dll -> HCNetSDK.dll Downloads
// ============================================================================

struct DownloadTrack {
    std::wstring path;
    int lastPos;
};

static CRITICAL_SECTION g_dlCs;
static std::unordered_map<LONG, DownloadTrack> g_dlMap;
static HMODULE g_hookedShowRemConfig = NULL;

typedef LONG (__stdcall *FnGetFileByName)(LONG lUserID, char* sDVRFileName, char* sSavedFileName);
typedef LONG (__stdcall *FnGetFileByTime)(LONG lUserID, LONG lChannel, void* lpStart, void* lpStop, char* sSavedFileName);
typedef LONG (__stdcall *FnGetFileByTimeV40)(LONG lUserID, char* sSavedFileName, void* lpCond);
typedef int  (__stdcall *FnGetDownloadPos)(LONG lFileHandle);
typedef BOOL (__stdcall *FnStopGetFile)(LONG lFileHandle);

static FnGetFileByName    g_origGetFileByName = NULL;
static FnGetFileByTime    g_origGetFileByTime = NULL;
static FnGetFileByTimeV40 g_origGetFileByTimeV40 = NULL;
static FnGetDownloadPos   g_origGetDownloadPos = NULL;
static FnStopGetFile      g_origStopGetFile = NULL;

static std::wstring ResolveSavedPath(const char* rawPath) {
    if (!rawPath || !rawPath[0]) return L"";
    // Try UTF-8 first, then local ANSI codepage (CP_ACP)
    for (int pass = 0; pass < 2; ++pass) {
        UINT cp = (pass == 0) ? CP_UTF8 : CP_ACP;
        DWORD flags = (pass == 0) ? MB_ERR_INVALID_CHARS : 0;
        int wlen = MultiByteToWideChar(cp, flags, rawPath, -1, NULL, 0);
        if (wlen <= 1) continue;
        std::wstring ws((size_t)wlen - 1, L'\0');
        MultiByteToWideChar(cp, flags, rawPath, -1, &ws[0], wlen);
        // Normalize forward slashes to backslashes
        for (size_t i = 0; i < ws.size(); ++i) {
            if (ws[i] == L'/') ws[i] = L'\\';
        }
        // Check if parent directory exists (strong match for Unicode paths like F:\camera\rộng)
        size_t sl = ws.find_last_of(L'\\');
        if (sl != std::wstring::npos) {
            std::wstring parent = ws.substr(0, sl);
            if (GetFileAttributesW(parent.c_str()) != INVALID_FILE_ATTRIBUTES) {
                return ws;
            }
        }
        if (pass == 1) return ws;
    }
    return L"";
}

struct PostProcessJob {
    std::wstring path;
};

static DWORD WINAPI PostProcessWorker(LPVOID param) {
    PostProcessJob* job = (PostProcessJob*)param;
    if (job) {
        PostProcessDownloadedVideoW(job->path.c_str());
        delete job;
    }
    return 0;
}

static void TrackDownloadHandle(LONG handle, const char* savedFile) {
    if (handle < 0 || !savedFile) return;
    std::wstring wp = ResolveSavedPath(savedFile);
    if (wp.size() < 4) return;
    // Only post-process .mp4 camera recordings
    std::wstring tail = wp.substr(wp.size() - 4);
    if (_wcsicmp(tail.c_str(), L".mp4") != 0) return;

    EnterCriticalSection(&g_dlCs);
    g_dlMap[handle] = { wp, 0 };
    LeaveCriticalSection(&g_dlCs);
    LogMsg("DL START handle=%ld", handle);
}

static LONG __stdcall Hook_NET_DVR_GetFileByName(LONG lUserID, char* sDVRFileName, char* sSavedFileName) {
    LONG h = g_origGetFileByName ? g_origGetFileByName(lUserID, sDVRFileName, sSavedFileName) : -1;
    TrackDownloadHandle(h, sSavedFileName);
    return h;
}

static LONG __stdcall Hook_NET_DVR_GetFileByTime(LONG lUserID, LONG lChannel, void* lpStart, void* lpStop, char* sSavedFileName) {
    LONG h = g_origGetFileByTime ? g_origGetFileByTime(lUserID, lChannel, lpStart, lpStop, sSavedFileName) : -1;
    TrackDownloadHandle(h, sSavedFileName);
    return h;
}

static LONG __stdcall Hook_NET_DVR_GetFileByTime_V40(LONG lUserID, char* sSavedFileName, void* lpCond) {
    LONG h = g_origGetFileByTimeV40 ? g_origGetFileByTimeV40(lUserID, sSavedFileName, lpCond) : -1;
    TrackDownloadHandle(h, sSavedFileName);
    return h;
}

static int __stdcall Hook_NET_DVR_GetDownloadPos(LONG lFileHandle) {
    int pos = g_origGetDownloadPos ? g_origGetDownloadPos(lFileHandle) : -1;
    if (pos >= 0) {
        EnterCriticalSection(&g_dlCs);
        auto it = g_dlMap.find(lFileHandle);
        if (it != g_dlMap.end()) {
            it->second.lastPos = pos;
        }
        LeaveCriticalSection(&g_dlCs);
    }
    return pos;
}

static BOOL __stdcall Hook_NET_DVR_StopGetFile(LONG lFileHandle) {
    BOOL ok = g_origStopGetFile ? g_origStopGetFile(lFileHandle) : FALSE;
    DownloadTrack track;
    bool found = false;
    EnterCriticalSection(&g_dlCs);
    auto it = g_dlMap.find(lFileHandle);
    if (it != g_dlMap.end()) {
        track = it->second;
        g_dlMap.erase(it);
        found = true;
    }
    LeaveCriticalSection(&g_dlCs);

    if (found && !track.path.empty()) {
        LogMsg("DL STOP handle=%ld pos=%d -> spawning async audio-fix & sort", lFileHandle, track.lastPos);
        PostProcessJob* job = new PostProcessJob();
        job->path = track.path;
        HANDLE hThread = CreateThread(NULL, 0, PostProcessWorker, job, 0, NULL);
        if (hThread) {
            CloseHandle(hThread);
        } else {
            delete job;
        }
    }
    return ok;
}

static bool PatchModuleIAT(HMODULE hMod, const char* targetDll, const char* funcName, void* newFunc, void** outOrig) {
    if (!hMod) return false;
    uint8_t* base = (uint8_t*)hMod;
    IMAGE_DOS_HEADER* dos = (IMAGE_DOS_HEADER*)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return false;
    IMAGE_NT_HEADERS* nt = (IMAGE_NT_HEADERS*)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return false;
    DWORD impRva = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT].VirtualAddress;
    if (!impRva) return false;

    IMAGE_IMPORT_DESCRIPTOR* imp = (IMAGE_IMPORT_DESCRIPTOR*)(base + impRva);
    for (; imp->Name; ++imp) {
        const char* dllName = (const char*)(base + imp->Name);
        if (_stricmp(dllName, targetDll) != 0) continue;

        IMAGE_THUNK_DATA* origThunk = (IMAGE_THUNK_DATA*)(base + (imp->OriginalFirstThunk ? imp->OriginalFirstThunk : imp->FirstThunk));
        IMAGE_THUNK_DATA* firstThunk = (IMAGE_THUNK_DATA*)(base + imp->FirstThunk);
        for (; origThunk->u1.AddressOfData; ++origThunk, ++firstThunk) {
            if (IMAGE_SNAP_BY_ORDINAL(origThunk->u1.Ordinal)) continue;
            IMAGE_IMPORT_BY_NAME* ibn = (IMAGE_IMPORT_BY_NAME*)(base + origThunk->u1.AddressOfData);
            if (strcmp((const char*)ibn->Name, funcName) == 0) {
                DWORD oldProt = 0;
                if (VirtualProtect(&firstThunk->u1.Function, sizeof(void*), PAGE_READWRITE, &oldProt)) {
                    if (outOrig && !*outOrig) {
                        *outOrig = (void*)(uintptr_t)firstThunk->u1.Function;
                    }
                    firstThunk->u1.Function = (DWORD)(uintptr_t)newFunc;
                    VirtualProtect(&firstThunk->u1.Function, sizeof(void*), oldProt, &oldProt);
                    return true;
                }
            }
        }
    }
    return false;
}

static void EnsureShowRemConfigHooked() {
    HMODULE hSrc = GetModuleHandleW(L"ShowRemConfig.dll");
    if (!hSrc) {
        g_hookedShowRemConfig = NULL;
        return;
    }
    if (hSrc == g_hookedShowRemConfig) return;

    int hooked = 0;
    if (PatchModuleIAT(hSrc, "HCNetSDK.dll", "NET_DVR_GetFileByName", (void*)Hook_NET_DVR_GetFileByName, (void**)&g_origGetFileByName)) hooked++;
    if (PatchModuleIAT(hSrc, "HCNetSDK.dll", "NET_DVR_GetFileByTime", (void*)Hook_NET_DVR_GetFileByTime, (void**)&g_origGetFileByTime)) hooked++;
    if (PatchModuleIAT(hSrc, "HCNetSDK.dll", "NET_DVR_GetFileByTime_V40", (void*)Hook_NET_DVR_GetFileByTime_V40, (void**)&g_origGetFileByTimeV40)) hooked++;
    if (PatchModuleIAT(hSrc, "HCNetSDK.dll", "NET_DVR_GetDownloadPos", (void*)Hook_NET_DVR_GetDownloadPos, (void**)&g_origGetDownloadPos)) hooked++;
    if (PatchModuleIAT(hSrc, "HCNetSDK.dll", "NET_DVR_StopGetFile", (void*)Hook_NET_DVR_StopGetFile, (void**)&g_origStopGetFile)) hooked++;

    g_hookedShowRemConfig = hSrc;
    LogMsg("Hooked ShowRemConfig.dll @ %p (%d HCNetSDK download IAT slots patched)", hSrc, hooked);
}

// ============================================================================
// Part 3: Qt 4.8.5 Modal Resizer & Layout Unlocker (Runs strictly on GUI thread)
// ============================================================================

struct QMetaObject;
struct QObject;
struct QWidget;
struct QLayout;
struct QHeaderView;
struct QListData;

typedef QWidget*     (__cdecl    *FnQWidget_find)(HWND);
typedef bool         (__thiscall *FnQObject_inherits)(void* self, const char* cls);
typedef QMetaObject* (__thiscall *FnQObject_metaObject)(void* self);
typedef const char*  (__thiscall *FnQMetaObject_className)(void* self);
typedef QListData*   (__thiscall *FnQObject_children)(void* self);
typedef void**       (__thiscall *FnQListData_begin)(void* self);
typedef void**       (__thiscall *FnQListData_end)(void* self);

typedef QLayout*     (__thiscall *FnQWidget_layout)(void* self);
typedef void         (__thiscall *FnQWidget_setMaximumSize)(void* self, int w, int h);
typedef void         (__thiscall *FnQWidget_setMinimumSize)(void* self, int w, int h);
typedef void         (__thiscall *FnQWidget_resize)(void* self, int w, int h);
typedef int          (__thiscall *FnQWidget_width)(void* self);
typedef int          (__thiscall *FnQWidget_height)(void* self);
typedef bool         (__thiscall *FnQWidget_isVisible)(void* self);
typedef void         (__thiscall *FnQWidget_updateGeometry)(void* self);
typedef void         (__thiscall *FnQLayout_setSizeConstraint)(void* self, int constraint);
typedef void         (__thiscall *FnQDialog_setSizeGripEnabled)(void* self, bool enabled);
typedef QHeaderView* (__thiscall *FnQTableView_hHeader)(void* self);
typedef QHeaderView* (__thiscall *FnQTreeView_header)(void* self);
typedef void         (__thiscall *FnQHeaderView_setResizeMode)(void* self, int mode);
typedef void         (__thiscall *FnQHeaderView_setStretchLast)(void* self, bool stretch);
typedef int          (__thiscall *FnQHeaderView_count)(void* self);
typedef void         (__thiscall *FnQTableView_setColWidth)(void* self, int col, int width);
typedef void         (__thiscall *FnQTreeView_setColWidth)(void* self, int col, int width);
typedef void         (__thiscall *FnQScrollArea_setWidgetResizable)(void* self, bool resizable);
typedef QWidget*     (__thiscall *FnQScrollArea_widget)(void* self);

struct QtApi {
    bool loaded;
    FnQWidget_find                QWidget_find;
    FnQObject_inherits            QObject_inherits;
    FnQObject_metaObject          QObject_metaObject;
    FnQMetaObject_className       QMetaObject_className;
    FnQObject_children            QObject_children;
    FnQListData_begin             QListData_begin;
    FnQListData_end               QListData_end;
    FnQWidget_layout              QWidget_layout;
    FnQWidget_setMaximumSize      QWidget_setMaximumSize;
    FnQWidget_setMinimumSize      QWidget_setMinimumSize;
    FnQWidget_resize              QWidget_resize;
    FnQWidget_width               QWidget_width;
    FnQWidget_height              QWidget_height;
    FnQWidget_isVisible           QWidget_isVisible;
    FnQWidget_updateGeometry      QWidget_updateGeometry;
    FnQLayout_setSizeConstraint   QLayout_setSizeConstraint;
    FnQDialog_setSizeGripEnabled  QDialog_setSizeGripEnabled;
    FnQTableView_hHeader          QTableView_hHeader;
    FnQTreeView_header            QTreeView_header;
    FnQHeaderView_setResizeMode   QHeaderView_setResizeMode;
    FnQHeaderView_setStretchLast  QHeaderView_setStretchLast;
    FnQHeaderView_count           QHeaderView_count;
    FnQTableView_setColWidth      QTableView_setColWidth;
    FnQTreeView_setColWidth       QTreeView_setColWidth;
    FnQScrollArea_setWidgetResizable QScrollArea_setWidgetResizable;
    FnQScrollArea_widget          QScrollArea_widget;
};

static QtApi g_qt = { 0 };
static std::unordered_set<HWND> g_enhancedHwnds;
static std::unordered_set<void*> g_configuredTables;
static std::unordered_set<void*> g_unlockedWidgets;

static bool InitQtApi() {
    if (g_qt.loaded) return true;
    HMODULE hCore = GetModuleHandleW(L"QtCore4.dll");
    HMODULE hGui  = GetModuleHandleW(L"QtGui4.dll");
    if (!hCore || !hGui) return false;

    g_qt.QObject_inherits       = (FnQObject_inherits)GetProcAddress(hCore, "?inherits@QObject@@QBE_NPBD@Z");
    g_qt.QObject_metaObject     = (FnQObject_metaObject)GetProcAddress(hCore, "?metaObject@QObject@@UBEPBUQMetaObject@@XZ");
    g_qt.QMetaObject_className  = (FnQMetaObject_className)GetProcAddress(hCore, "?className@QMetaObject@@QBEPBDXZ");
    g_qt.QObject_children       = (FnQObject_children)GetProcAddress(hCore, "?children@QObject@@QBEABV?$QList@PAVQObject@@@@XZ");
    g_qt.QListData_begin        = (FnQListData_begin)GetProcAddress(hCore, "?begin@QListData@@QBEPAPAXXZ");
    g_qt.QListData_end          = (FnQListData_end)GetProcAddress(hCore, "?end@QListData@@QBEPAPAXXZ");

    g_qt.QWidget_find           = (FnQWidget_find)GetProcAddress(hGui, "?find@QWidget@@SAPAV1@PAUHWND__@@@Z");
    g_qt.QWidget_layout         = (FnQWidget_layout)GetProcAddress(hGui, "?layout@QWidget@@QBEPAVQLayout@@XZ");
    g_qt.QWidget_setMaximumSize = (FnQWidget_setMaximumSize)GetProcAddress(hGui, "?setMaximumSize@QWidget@@QAEXHH@Z");
    g_qt.QWidget_setMinimumSize = (FnQWidget_setMinimumSize)GetProcAddress(hGui, "?setMinimumSize@QWidget@@QAEXHH@Z");
    g_qt.QWidget_resize         = (FnQWidget_resize)GetProcAddress(hGui, "?resize@QWidget@@QAEXHH@Z");
    g_qt.QWidget_width          = (FnQWidget_width)GetProcAddress(hGui, "?width@QWidget@@QBEHXZ");
    g_qt.QWidget_height         = (FnQWidget_height)GetProcAddress(hGui, "?height@QWidget@@QBEHXZ");
    g_qt.QWidget_isVisible      = (FnQWidget_isVisible)GetProcAddress(hGui, "?isVisible@QWidget@@QBE_NXZ");
    g_qt.QWidget_updateGeometry = (FnQWidget_updateGeometry)GetProcAddress(hGui, "?updateGeometry@QWidget@@QAEXXZ");
    g_qt.QLayout_setSizeConstraint = (FnQLayout_setSizeConstraint)GetProcAddress(hGui, "?setSizeConstraint@QLayout@@QAEXW4SizeConstraint@1@@Z");
    g_qt.QDialog_setSizeGripEnabled = (FnQDialog_setSizeGripEnabled)GetProcAddress(hGui, "?setSizeGripEnabled@QDialog@@QAEX_N@Z");
    g_qt.QTableView_hHeader     = (FnQTableView_hHeader)GetProcAddress(hGui, "?horizontalHeader@QTableView@@QBEPAVQHeaderView@@XZ");
    g_qt.QTreeView_header       = (FnQTreeView_header)GetProcAddress(hGui, "?header@QTreeView@@QBEPAVQHeaderView@@XZ");
    g_qt.QHeaderView_setResizeMode = (FnQHeaderView_setResizeMode)GetProcAddress(hGui, "?setResizeMode@QHeaderView@@QAEXW4ResizeMode@1@@Z");
    g_qt.QHeaderView_setStretchLast = (FnQHeaderView_setStretchLast)GetProcAddress(hGui, "?setStretchLastSection@QHeaderView@@QAEX_N@Z");
    g_qt.QHeaderView_count      = (FnQHeaderView_count)GetProcAddress(hGui, "?count@QHeaderView@@QBEHXZ");
    g_qt.QTableView_setColWidth = (FnQTableView_setColWidth)GetProcAddress(hGui, "?setColumnWidth@QTableView@@QAEXHH@Z");
    g_qt.QTreeView_setColWidth  = (FnQTreeView_setColWidth)GetProcAddress(hGui, "?setColumnWidth@QTreeView@@QAEXHH@Z");
    g_qt.QScrollArea_setWidgetResizable = (FnQScrollArea_setWidgetResizable)GetProcAddress(hGui, "?setWidgetResizable@QScrollArea@@QAEX_N@Z");
    g_qt.QScrollArea_widget     = (FnQScrollArea_widget)GetProcAddress(hGui, "?widget@QScrollArea@@QBEPAVQWidget@@XZ");

    g_qt.loaded = (g_qt.QWidget_find && g_qt.QObject_inherits && g_qt.QWidget_setMaximumSize && g_qt.QWidget_resize);
    LogMsg("InitQtApi: loaded=%d (QtCore4=%p QtGui4=%p)", g_qt.loaded ? 1 : 0, hCore, hGui);
    return g_qt.loaded;
}

static const char* SafeClassName(void* qobj) {
    if (!qobj || !g_qt.QMetaObject_className) return "";
    // QObject::metaObject() is virtual vtable slot 0 in Qt 4.8 MSVC ABI
    void** vtbl = *(void***)qobj;
    if (!vtbl || !vtbl[0]) return "";
    FnQObject_metaObject virtMeta = (FnQObject_metaObject)vtbl[0];
    QMetaObject* mo = virtMeta(qobj);
    if (!mo) return "";
    const char* cn = g_qt.QMetaObject_className(mo);
    return cn ? cn : "";
}

static bool IsLeafControl(void* w) {
    if (!g_qt.QObject_inherits) return true;
    if (g_qt.QObject_inherits(w, "QAbstractButton")) return true;
    if (g_qt.QObject_inherits(w, "QLabel")) return true;
    if (g_qt.QObject_inherits(w, "QLineEdit")) return true;
    if (g_qt.QObject_inherits(w, "QComboBox")) return true;
    if (g_qt.QObject_inherits(w, "QAbstractSpinBox")) return true;
    if (g_qt.QObject_inherits(w, "QAbstractSlider")) return true;
    if (g_qt.QObject_inherits(w, "QProgressBar")) return true;
    if (g_qt.QObject_inherits(w, "QHeaderView")) return true;
    if (g_qt.QObject_inherits(w, "QSizeGrip")) return true;
    return false;
}

static void WalkAndUnlockChildren(void* obj, bool isDownloadDlg, bool isRemConfigDlg, int depth) {
    if (!obj || depth > 10 || !g_qt.QObject_children || !g_qt.QListData_begin || !g_qt.QListData_end) return;

    QListData* list = g_qt.QObject_children(obj);
    if (!list) return;
    void** it = g_qt.QListData_begin(list);
    void** end = g_qt.QListData_end(list);
    if (!it || !end || end < it || (end - it) > 2000) return;

    for (; it < end; ++it) {
        void* child = *it;
        if (!child) continue;
        if (!g_qt.QObject_inherits(child, "QWidget")) continue;

        bool isTable = g_qt.QObject_inherits(child, "QTableView");
        bool isTree  = g_qt.QObject_inherits(child, "QTreeView");
        bool isScroll = g_qt.QObject_inherits(child, "QScrollArea");
        bool isStack = g_qt.QObject_inherits(child, "QStackedWidget") || g_qt.QObject_inherits(child, "QTabWidget") || g_qt.QObject_inherits(child, "QSplitter");
        QLayout* lay = g_qt.QWidget_layout ? g_qt.QWidget_layout(child) : NULL;

        if (lay && g_qt.QLayout_setSizeConstraint) {
            g_qt.QLayout_setSizeConstraint(lay, 0); // QLayout::SetDefaultConstraint
        }

        if (isTable) {
            if (g_unlockedWidgets.insert(child).second) {
                g_qt.QWidget_setMaximumSize(child, 16777215, 16777215);
            }
            if (g_configuredTables.find(child) == g_configuredTables.end() && g_qt.QTableView_hHeader) {
                QHeaderView* hh = g_qt.QTableView_hHeader(child);
                int colCount = (hh && g_qt.QHeaderView_count) ? g_qt.QHeaderView_count(hh) : 6;
                if (hh && colCount > 0) {
                    if (g_qt.QHeaderView_setResizeMode) g_qt.QHeaderView_setResizeMode(hh, 0); // Interactive
                    if (g_qt.QHeaderView_setStretchLast) g_qt.QHeaderView_setStretchLast(hh, true);
                    if (isDownloadDlg && colCount >= 5 && g_qt.QTableView_setColWidth) {
                        // FileDownloadDialog columns: Index | File Name | Size | Start Time | End Time | Status
                        g_qt.QTableView_setColWidth(child, 0, 58);
                        g_qt.QTableView_setColWidth(child, 1, 290);
                        g_qt.QTableView_setColWidth(child, 2, 110);
                        g_qt.QTableView_setColWidth(child, 3, 180);
                        g_qt.QTableView_setColWidth(child, 4, 180);
                        if (colCount >= 6) g_qt.QTableView_setColWidth(child, 5, 140);
                    }
                    if (!isDownloadDlg || colCount >= 5) {
                        g_configuredTables.insert(child);
                    }
                }
            }
        } else if (isTree) {
            if (g_unlockedWidgets.insert(child).second) {
                if (isRemConfigDlg && depth <= 3) {
                    // Left navigation tree in Remote Configuration: widen cleanly so "System/Storage/Event" never clips
                    g_qt.QWidget_setMinimumSize(child, 230, 120);
                    g_qt.QWidget_setMaximumSize(child, 420, 16777215);
                } else {
                    g_qt.QWidget_setMaximumSize(child, 16777215, 16777215);
                }
                if (g_qt.QTreeView_header) {
                    QHeaderView* hh = g_qt.QTreeView_header(child);
                    if (hh) {
                        if (g_qt.QHeaderView_setResizeMode) g_qt.QHeaderView_setResizeMode(hh, 0);
                        if (g_qt.QHeaderView_setStretchLast) g_qt.QHeaderView_setStretchLast(hh, true);
                    }
                }
            }
        } else if (isScroll) {
            if (g_unlockedWidgets.insert(child).second) {
                g_qt.QWidget_setMaximumSize(child, 16777215, 16777215);
                if (g_qt.QScrollArea_widget && g_qt.QScrollArea_setWidgetResizable) {
                    QWidget* inner = g_qt.QScrollArea_widget(child);
                    if (inner && g_qt.QWidget_layout && g_qt.QWidget_layout(inner)) {
                        g_qt.QScrollArea_setWidgetResizable(child, true);
                    }
                }
            }
        } else if (!IsLeafControl(child)) {
            int cw = g_qt.QWidget_width ? g_qt.QWidget_width(child) : 0;
            int ch = g_qt.QWidget_height ? g_qt.QWidget_height(child) : 0;
            // Unlock container frames/widgets that hold layouts or fill most of the dialog (skip thin button bars <= 60px high)
            if ((isStack || (lay != NULL && ch >= 80 && cw >= 180)) && g_unlockedWidgets.insert(child).second) {
                g_qt.QWidget_setMaximumSize(child, 16777215, 16777215);
            }
        }

        WalkAndUnlockChildren(child, isDownloadDlg, isRemConfigDlg, depth + 1);
    }
}

static void EnhanceTopLevelWindow(HWND hwnd) {
    if (!IsWindowVisible(hwnd)) return;

    wchar_t wcls[128] = { 0 };
    wchar_t title[256] = { 0 };
    GetClassNameW(hwnd, wcls, 128);
    GetWindowTextW(hwnd, title, 256);

    // Only process Qt windows (QWidget / QTool), skip QPopup / menus / IME
    if (wcscmp(wcls, L"QWidget") != 0 && wcscmp(wcls, L"QTool") != 0) return;

    RECT wr = { 0 };
    GetWindowRect(hwnd, &wr);
    int w = wr.right - wr.left;
    int h = wr.bottom - wr.top;
    if (w < 220 || h < 120) return;

    // Skip the main full-screen Ezviz Studio window
    if (wcscmp(title, L"Ezviz Studio") == 0 || wcscmp(title, L"EzvizStudio") == 0) return;

    QWidget* qw = g_qt.QWidget_find(hwnd);
    if (!qw) return;

    const char* qtCls = SafeClassName(qw);
    // Skip popups, tooltips, dropdowns, splash/hint overlays, and frameless login form
    if (g_qt.QObject_inherits(qw, "QMenu") ||
        strstr(qtCls, "LoginWidget") != NULL ||
        strstr(qtCls, "HintFm") != NULL ||
        strstr(qtCls, "TipWidget") != NULL ||
        strstr(qtCls, "ComboBox") != NULL ||
        strstr(qtCls, "SplashScreen") != NULL ||
        strstr(qtCls, "MainFrame") != NULL ||
        strstr(qtCls, "MainWidget") != NULL) {
        return;
    }

    bool isRemConfig = (wcsstr(title, L"Remote Configuration") != NULL || strstr(qtCls, "CMainWindow") != NULL);
    bool isDownload  = (wcscmp(title, L"Download") == 0 || strstr(qtCls, "FileDownloadDialog") != NULL);
    bool isDeviceMgr = (wcscmp(title, L"CDeviceMgrFm") == 0 || strstr(qtCls, "CDeviceMgrFm") != NULL);
    bool isDialog    = g_qt.QObject_inherits(qw, "QDialog");

    DWORD style = (DWORD)GetWindowLongW(hwnd, GWL_STYLE);
    bool hasCaption = (style & WS_CAPTION) == WS_CAPTION;

    // Target: Remote Configuration, Download, CDeviceMgrFm, or any QDialog / captioned modal popup
    if (!isRemConfig && !isDownload && !isDeviceMgr && !isDialog && !hasCaption) return;

    bool firstTime = (g_enhancedHwnds.find(hwnd) == g_enhancedHwnds.end());

    // Always ensure Qt max size & layout constraints stay unlocked (even if sub-pages switch)
    g_qt.QWidget_setMaximumSize(qw, 16777215, 16777215);
    QLayout* rootLay = g_qt.QWidget_layout ? g_qt.QWidget_layout(qw) : NULL;
    if (rootLay && g_qt.QLayout_setSizeConstraint) {
        g_qt.QLayout_setSizeConstraint(rootLay, 0);
    }

    if (firstTime) {
        g_enhancedHwnds.insert(hwnd);
        LogMsg("ENHANCE HWND=%p qtClass='%s' title='%ls' orig=%dx%d layout=%p style=0x%08lX",
               hwnd, qtCls, title, w, h, rootLay, style);

        // Allow shrinking/growing freely above a sensible floor
        g_qt.QWidget_setMinimumSize(qw, 360, 240);

        if (isDialog && g_qt.QDialog_setSizeGripEnabled) {
            g_qt.QDialog_setSizeGripEnabled(qw, true);
        }

        // Enable Win32 resize border & maximize button
        DWORD newStyle = style | WS_THICKFRAME;
        if (hasCaption) {
            newStyle |= WS_MAXIMIZEBOX;
        }
        if (newStyle != style) {
            SetWindowLongW(hwnd, GWL_STYLE, (LONG)newStyle);
            SetWindowPos(hwnd, NULL, 0, 0, 0, 0,
                         SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        // Smart initial size so modals open spacious & readable immediately at 150% DPI
        RECT wa = { 0, 0, 1920, 1080 };
        SystemParametersInfoW(SPI_GETWORKAREA, 0, &wa, 0);
        int workW = wa.right - wa.left;
        int workH = wa.bottom - wa.top;

        int targetW = 0, targetH = 0;
        if (isRemConfig) {
            targetW = (workW * 82 / 100 < 1260) ? (workW * 82 / 100) : 1260;
            targetH = (workH * 82 / 100 < 860)  ? (workH * 82 / 100) : 860;
        } else if (isDownload) {
            targetW = (workW * 78 / 100 < 1120) ? (workW * 78 / 100) : 1120;
            targetH = (workH * 75 / 100 < 660)  ? (workH * 75 / 100) : 660;
        } else if (isDeviceMgr) {
            targetW = (workW * 80 / 100 < 1180) ? (workW * 80 / 100) : 1180;
            targetH = (workH * 78 / 100 < 780)  ? (workH * 78 / 100) : 780;
        } else if (rootLay && w >= 420 && w < 860) {
            targetW = (w * 135) / 100;
            targetH = (h * 125) / 100;
            if (targetW > workW * 80 / 100) targetW = workW * 80 / 100;
            if (targetH > workH * 80 / 100) targetH = workH * 80 / 100;
        }

        if (targetW > w || targetH > h) {
            if (targetW < w) targetW = w;
            if (targetH < h) targetH = h;
            g_qt.QWidget_resize(qw, targetW, targetH);
            int nx = wa.left + (workW - targetW) / 2;
            int ny = wa.top + (workH - targetH) / 2;
            SetWindowPos(hwnd, NULL, nx, ny, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            LogMsg("  -> Initial resize to %dx%d (centered at %d,%d)", targetW, targetH, nx, ny);
        }
    }

    WalkAndUnlockChildren(qw, isDownload, isRemConfig, 0);
}

static BOOL CALLBACK EnumOwnWindowsProc(HWND hwnd, LPARAM lParam) {
    DWORD myPid = (DWORD)lParam;
    DWORD pid = 0;
    GetWindowThreadProcessId(hwnd, &pid);
    if (pid == myPid) {
        EnhanceTopLevelWindow(hwnd);
    }
    return TRUE;
}

static void PruneDeadHandles() {
    for (auto it = g_enhancedHwnds.begin(); it != g_enhancedHwnds.end(); ) {
        if (!IsWindow(*it)) {
            it = g_enhancedHwnds.erase(it);
        } else {
            ++it;
        }
    }
}

static void CALLBACK GuiTimerProc(HWND, UINT, UINT_PTR, DWORD) {
    EnsureShowRemConfigHooked();
    if (!InitQtApi()) return;

    static int tickCount = 0;
    if ((++tickCount % 25) == 0) {
        PruneDeadHandles();
        if (g_unlockedWidgets.size() > 4096) g_unlockedWidgets.clear();
        if (g_configuredTables.size() > 1024) g_configuredTables.clear();
    }
    EnumWindows(EnumOwnWindowsProc, (LPARAM)GetCurrentProcessId());
}

// ============================================================================
// Part 4: Safe GUI-Thread Bootstrap (One-shot WH_CALLWNDPROC -> HWND_MESSAGE timer)
// ============================================================================

static HINSTANCE g_myHinst = NULL;
static HHOOK g_guiHook = NULL;
static LONG g_guiInitDone = 0;
static HWND g_msgHwnd = NULL;

static LRESULT CALLBACK OneShotCallWndProc(int code, WPARAM wParam, LPARAM lParam) {
    if (code >= 0 && InterlockedCompareExchange(&g_guiInitDone, 1, 0) == 0) {
        if (g_guiHook) {
            UnhookWindowsHookEx(g_guiHook);
            g_guiHook = NULL;
        }
        g_msgHwnd = CreateWindowExW(0, L"STATIC", L"EzvizEnhancerTimer", 0, 0, 0, 0, 0, HWND_MESSAGE, NULL, NULL, NULL);
        if (g_msgHwnd) {
            SetTimer(g_msgHwnd, 1, 200, GuiTimerProc);
            LogMsg("GUI-thread timer active (tid=%lu, hMsg=%p)", GetCurrentThreadId(), g_msgHwnd);
        } else {
            LogMsg("CreateWindowExW(HWND_MESSAGE) failed err=%lu", GetLastError());
        }
    }
    return CallNextHookEx(NULL, code, wParam, lParam);
}

struct FindGuiCtx {
    DWORD pid;
    DWORD tid;
    HWND hwnd;
};

static BOOL CALLBACK FindGuiThreadEnum(HWND hwnd, LPARAM lParam) {
    FindGuiCtx* ctx = (FindGuiCtx*)lParam;
    DWORD pid = 0;
    DWORD tid = GetWindowThreadProcessId(hwnd, &pid);
    if (pid == ctx->pid && IsWindowVisible(hwnd)) {
        wchar_t cls[64] = { 0 };
        GetClassNameW(hwnd, cls, 64);
        if (wcscmp(cls, L"QWidget") == 0) {
            ctx->tid = tid;
            ctx->hwnd = hwnd;
            return FALSE;
        }
    }
    return TRUE;
}

static DWORD WINAPI BootstrapThread(LPVOID) {
    LogMsg("=== EzvizStudio Enhancer loaded (PID=%lu) ===", GetCurrentProcessId());
    DWORD myPid = GetCurrentProcessId();

    for (int i = 0; i < 120 && g_guiInitDone == 0; ++i) {
        FindGuiCtx ctx = { myPid, 0, NULL };
        EnumWindows(FindGuiThreadEnum, (LPARAM)&ctx);
        if (ctx.tid != 0 && ctx.hwnd != NULL && GetModuleHandleW(L"QtGui4.dll") != NULL) {
            g_guiHook = SetWindowsHookExW(WH_CALLWNDPROC, OneShotCallWndProc, NULL, ctx.tid);
            if (g_guiHook) {
                DWORD_PTR res = 0;
                SendMessageTimeoutW(ctx.hwnd, WM_NULL, 0, 0, SMTO_NORMAL, 2000, &res);
                if (g_guiInitDone) {
                    LogMsg("Bootstrap confirmed on GUI tid=%lu hwnd=%p", ctx.tid, ctx.hwnd);
                    return 0;
                }
                if (g_guiHook) {
                    UnhookWindowsHookEx(g_guiHook);
                    g_guiHook = NULL;
                }
            } else {
                LogMsg("SetWindowsHookExW(WH_CALLWNDPROC) failed err=%lu", GetLastError());
            }
        }
        Sleep(250);
    }
    LogMsg("BootstrapThread: finished (initDone=%ld)", g_guiInitDone);
    return 0;
}

static bool IsTargetEzvizStudio() {
    wchar_t exePath[MAX_PATH] = { 0 };
    GetModuleFileNameW(NULL, exePath, MAX_PATH);
    const wchar_t* base = wcsrchr(exePath, L'\\');
    base = base ? (base + 1) : exePath;
    return _wcsicmp(base, L"EzvizStudio.exe") == 0;
}

BOOL WINAPI DllMain(HINSTANCE hinst, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        g_myHinst = hinst;
        DisableThreadLibraryCalls(hinst);
        InitRealWinmm();
        if (IsTargetEzvizStudio()) {
            InitLogPath();
            InitializeCriticalSection(&g_dlCs);
            HANDLE h = CreateThread(NULL, 0, BootstrapThread, NULL, 0, NULL);
            if (h) CloseHandle(h);
        }
    }
    return TRUE;
}
