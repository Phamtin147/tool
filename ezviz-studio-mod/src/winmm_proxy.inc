// Auto-generated from C:\Windows\SysWOW64\winmm.dll
static FARPROC g_realWinmm[193] = { 0 };
static HMODULE g_hRealWinmm = NULL;

static void InitRealWinmm(void) {
    if (g_hRealWinmm) return;
    wchar_t sysDir[MAX_PATH] = { 0 };
    GetSystemDirectoryW(sysDir, MAX_PATH);
    wchar_t path[MAX_PATH] = { 0 };
    lstrcpynW(path, sysDir, MAX_PATH);
    lstrcatW(path, L"\\winmm.dll");
    g_hRealWinmm = LoadLibraryW(path);
    if (!g_hRealWinmm) return;
    g_realWinmm[0] = GetProcAddress(g_hRealWinmm, MAKEINTRESOURCEA(2));
    g_realWinmm[1] = GetProcAddress(g_hRealWinmm, "mciExecute");
    g_realWinmm[2] = GetProcAddress(g_hRealWinmm, "CloseDriver");
    g_realWinmm[3] = GetProcAddress(g_hRealWinmm, "DefDriverProc");
    g_realWinmm[4] = GetProcAddress(g_hRealWinmm, "DriverCallback");
    g_realWinmm[5] = GetProcAddress(g_hRealWinmm, "DrvGetModuleHandle");
    g_realWinmm[6] = GetProcAddress(g_hRealWinmm, "GetDriverModuleHandle");
    g_realWinmm[7] = GetProcAddress(g_hRealWinmm, "NotifyCallbackData");
    g_realWinmm[8] = GetProcAddress(g_hRealWinmm, "OpenDriver");
    g_realWinmm[9] = GetProcAddress(g_hRealWinmm, "PlaySound");
    g_realWinmm[10] = GetProcAddress(g_hRealWinmm, "PlaySoundA");
    g_realWinmm[11] = GetProcAddress(g_hRealWinmm, "PlaySoundW");
    g_realWinmm[12] = GetProcAddress(g_hRealWinmm, "SendDriverMessage");
    g_realWinmm[13] = GetProcAddress(g_hRealWinmm, "WOW32DriverCallback");
    g_realWinmm[14] = GetProcAddress(g_hRealWinmm, "WOW32ResolveMultiMediaHandle");
    g_realWinmm[15] = GetProcAddress(g_hRealWinmm, "WOWAppExit");
    g_realWinmm[16] = GetProcAddress(g_hRealWinmm, "aux32Message");
    g_realWinmm[17] = GetProcAddress(g_hRealWinmm, "auxGetDevCapsA");
    g_realWinmm[18] = GetProcAddress(g_hRealWinmm, "auxGetDevCapsW");
    g_realWinmm[19] = GetProcAddress(g_hRealWinmm, "auxGetNumDevs");
    g_realWinmm[20] = GetProcAddress(g_hRealWinmm, "auxGetVolume");
    g_realWinmm[21] = GetProcAddress(g_hRealWinmm, "auxOutMessage");
    g_realWinmm[22] = GetProcAddress(g_hRealWinmm, "auxSetVolume");
    g_realWinmm[23] = GetProcAddress(g_hRealWinmm, "joy32Message");
    g_realWinmm[24] = GetProcAddress(g_hRealWinmm, "joyConfigChanged");
    g_realWinmm[25] = GetProcAddress(g_hRealWinmm, "joyGetDevCapsA");
    g_realWinmm[26] = GetProcAddress(g_hRealWinmm, "joyGetDevCapsW");
    g_realWinmm[27] = GetProcAddress(g_hRealWinmm, "joyGetNumDevs");
    g_realWinmm[28] = GetProcAddress(g_hRealWinmm, "joyGetPos");
    g_realWinmm[29] = GetProcAddress(g_hRealWinmm, "joyGetPosEx");
    g_realWinmm[30] = GetProcAddress(g_hRealWinmm, "joyGetThreshold");
    g_realWinmm[31] = GetProcAddress(g_hRealWinmm, "joyReleaseCapture");
    g_realWinmm[32] = GetProcAddress(g_hRealWinmm, "joySetCapture");
    g_realWinmm[33] = GetProcAddress(g_hRealWinmm, "joySetThreshold");
    g_realWinmm[34] = GetProcAddress(g_hRealWinmm, "mci32Message");
    g_realWinmm[35] = GetProcAddress(g_hRealWinmm, "mciDriverNotify");
    g_realWinmm[36] = GetProcAddress(g_hRealWinmm, "mciDriverYield");
    g_realWinmm[37] = GetProcAddress(g_hRealWinmm, "mciFreeCommandResource");
    g_realWinmm[38] = GetProcAddress(g_hRealWinmm, "mciGetCreatorTask");
    g_realWinmm[39] = GetProcAddress(g_hRealWinmm, "mciGetDeviceIDA");
    g_realWinmm[40] = GetProcAddress(g_hRealWinmm, "mciGetDeviceIDFromElementIDA");
    g_realWinmm[41] = GetProcAddress(g_hRealWinmm, "mciGetDeviceIDFromElementIDW");
    g_realWinmm[42] = GetProcAddress(g_hRealWinmm, "mciGetDeviceIDW");
    g_realWinmm[43] = GetProcAddress(g_hRealWinmm, "mciGetDriverData");
    g_realWinmm[44] = GetProcAddress(g_hRealWinmm, "mciGetErrorStringA");
    g_realWinmm[45] = GetProcAddress(g_hRealWinmm, "mciGetErrorStringW");
    g_realWinmm[46] = GetProcAddress(g_hRealWinmm, "mciGetYieldProc");
    g_realWinmm[47] = GetProcAddress(g_hRealWinmm, "mciLoadCommandResource");
    g_realWinmm[48] = GetProcAddress(g_hRealWinmm, "mciSendCommandA");
    g_realWinmm[49] = GetProcAddress(g_hRealWinmm, "mciSendCommandW");
    g_realWinmm[50] = GetProcAddress(g_hRealWinmm, "mciSendStringA");
    g_realWinmm[51] = GetProcAddress(g_hRealWinmm, "mciSendStringW");
    g_realWinmm[52] = GetProcAddress(g_hRealWinmm, "mciSetDriverData");
    g_realWinmm[53] = GetProcAddress(g_hRealWinmm, "mciSetYieldProc");
    g_realWinmm[54] = GetProcAddress(g_hRealWinmm, "mid32Message");
    g_realWinmm[55] = GetProcAddress(g_hRealWinmm, "midiConnect");
    g_realWinmm[56] = GetProcAddress(g_hRealWinmm, "midiDisconnect");
    g_realWinmm[57] = GetProcAddress(g_hRealWinmm, "midiInAddBuffer");
    g_realWinmm[58] = GetProcAddress(g_hRealWinmm, "midiInClose");
    g_realWinmm[59] = GetProcAddress(g_hRealWinmm, "midiInGetDevCapsA");
    g_realWinmm[60] = GetProcAddress(g_hRealWinmm, "midiInGetDevCapsW");
    g_realWinmm[61] = GetProcAddress(g_hRealWinmm, "midiInGetErrorTextA");
    g_realWinmm[62] = GetProcAddress(g_hRealWinmm, "midiInGetErrorTextW");
    g_realWinmm[63] = GetProcAddress(g_hRealWinmm, "midiInGetID");
    g_realWinmm[64] = GetProcAddress(g_hRealWinmm, "midiInGetNumDevs");
    g_realWinmm[65] = GetProcAddress(g_hRealWinmm, "midiInMessage");
    g_realWinmm[66] = GetProcAddress(g_hRealWinmm, "midiInOpen");
    g_realWinmm[67] = GetProcAddress(g_hRealWinmm, "midiInPrepareHeader");
    g_realWinmm[68] = GetProcAddress(g_hRealWinmm, "midiInReset");
    g_realWinmm[69] = GetProcAddress(g_hRealWinmm, "midiInStart");
    g_realWinmm[70] = GetProcAddress(g_hRealWinmm, "midiInStop");
    g_realWinmm[71] = GetProcAddress(g_hRealWinmm, "midiInUnprepareHeader");
    g_realWinmm[72] = GetProcAddress(g_hRealWinmm, "midiOutCacheDrumPatches");
    g_realWinmm[73] = GetProcAddress(g_hRealWinmm, "midiOutCachePatches");
    g_realWinmm[74] = GetProcAddress(g_hRealWinmm, "midiOutClose");
    g_realWinmm[75] = GetProcAddress(g_hRealWinmm, "midiOutGetDevCapsA");
    g_realWinmm[76] = GetProcAddress(g_hRealWinmm, "midiOutGetDevCapsW");
    g_realWinmm[77] = GetProcAddress(g_hRealWinmm, "midiOutGetErrorTextA");
    g_realWinmm[78] = GetProcAddress(g_hRealWinmm, "midiOutGetErrorTextW");
    g_realWinmm[79] = GetProcAddress(g_hRealWinmm, "midiOutGetID");
    g_realWinmm[80] = GetProcAddress(g_hRealWinmm, "midiOutGetNumDevs");
    g_realWinmm[81] = GetProcAddress(g_hRealWinmm, "midiOutGetVolume");
    g_realWinmm[82] = GetProcAddress(g_hRealWinmm, "midiOutLongMsg");
    g_realWinmm[83] = GetProcAddress(g_hRealWinmm, "midiOutMessage");
    g_realWinmm[84] = GetProcAddress(g_hRealWinmm, "midiOutOpen");
    g_realWinmm[85] = GetProcAddress(g_hRealWinmm, "midiOutPrepareHeader");
    g_realWinmm[86] = GetProcAddress(g_hRealWinmm, "midiOutReset");
    g_realWinmm[87] = GetProcAddress(g_hRealWinmm, "midiOutSetVolume");
    g_realWinmm[88] = GetProcAddress(g_hRealWinmm, "midiOutShortMsg");
    g_realWinmm[89] = GetProcAddress(g_hRealWinmm, "midiOutUnprepareHeader");
    g_realWinmm[90] = GetProcAddress(g_hRealWinmm, "midiStreamClose");
    g_realWinmm[91] = GetProcAddress(g_hRealWinmm, "midiStreamOpen");
    g_realWinmm[92] = GetProcAddress(g_hRealWinmm, "midiStreamOut");
    g_realWinmm[93] = GetProcAddress(g_hRealWinmm, "midiStreamPause");
    g_realWinmm[94] = GetProcAddress(g_hRealWinmm, "midiStreamPosition");
    g_realWinmm[95] = GetProcAddress(g_hRealWinmm, "midiStreamProperty");
    g_realWinmm[96] = GetProcAddress(g_hRealWinmm, "midiStreamRestart");
    g_realWinmm[97] = GetProcAddress(g_hRealWinmm, "midiStreamStop");
    g_realWinmm[98] = GetProcAddress(g_hRealWinmm, "mixerClose");
    g_realWinmm[99] = GetProcAddress(g_hRealWinmm, "mixerGetControlDetailsA");
    g_realWinmm[100] = GetProcAddress(g_hRealWinmm, "mixerGetControlDetailsW");
    g_realWinmm[101] = GetProcAddress(g_hRealWinmm, "mixerGetDevCapsA");
    g_realWinmm[102] = GetProcAddress(g_hRealWinmm, "mixerGetDevCapsW");
    g_realWinmm[103] = GetProcAddress(g_hRealWinmm, "mixerGetID");
    g_realWinmm[104] = GetProcAddress(g_hRealWinmm, "mixerGetLineControlsA");
    g_realWinmm[105] = GetProcAddress(g_hRealWinmm, "mixerGetLineControlsW");
    g_realWinmm[106] = GetProcAddress(g_hRealWinmm, "mixerGetLineInfoA");
    g_realWinmm[107] = GetProcAddress(g_hRealWinmm, "mixerGetLineInfoW");
    g_realWinmm[108] = GetProcAddress(g_hRealWinmm, "mixerGetNumDevs");
    g_realWinmm[109] = GetProcAddress(g_hRealWinmm, "mixerMessage");
    g_realWinmm[110] = GetProcAddress(g_hRealWinmm, "mixerOpen");
    g_realWinmm[111] = GetProcAddress(g_hRealWinmm, "mixerSetControlDetails");
    g_realWinmm[112] = GetProcAddress(g_hRealWinmm, "mmDrvInstall");
    g_realWinmm[113] = GetProcAddress(g_hRealWinmm, "mmGetCurrentTask");
    g_realWinmm[114] = GetProcAddress(g_hRealWinmm, "mmTaskBlock");
    g_realWinmm[115] = GetProcAddress(g_hRealWinmm, "mmTaskCreate");
    g_realWinmm[116] = GetProcAddress(g_hRealWinmm, "mmTaskSignal");
    g_realWinmm[117] = GetProcAddress(g_hRealWinmm, "mmTaskYield");
    g_realWinmm[118] = GetProcAddress(g_hRealWinmm, "mmioAdvance");
    g_realWinmm[119] = GetProcAddress(g_hRealWinmm, "mmioAscend");
    g_realWinmm[120] = GetProcAddress(g_hRealWinmm, "mmioClose");
    g_realWinmm[121] = GetProcAddress(g_hRealWinmm, "mmioCreateChunk");
    g_realWinmm[122] = GetProcAddress(g_hRealWinmm, "mmioDescend");
    g_realWinmm[123] = GetProcAddress(g_hRealWinmm, "mmioFlush");
    g_realWinmm[124] = GetProcAddress(g_hRealWinmm, "mmioGetInfo");
    g_realWinmm[125] = GetProcAddress(g_hRealWinmm, "mmioInstallIOProcA");
    g_realWinmm[126] = GetProcAddress(g_hRealWinmm, "mmioInstallIOProcW");
    g_realWinmm[127] = GetProcAddress(g_hRealWinmm, "mmioOpenA");
    g_realWinmm[128] = GetProcAddress(g_hRealWinmm, "mmioOpenW");
    g_realWinmm[129] = GetProcAddress(g_hRealWinmm, "mmioRead");
    g_realWinmm[130] = GetProcAddress(g_hRealWinmm, "mmioRenameA");
    g_realWinmm[131] = GetProcAddress(g_hRealWinmm, "mmioRenameW");
    g_realWinmm[132] = GetProcAddress(g_hRealWinmm, "mmioSeek");
    g_realWinmm[133] = GetProcAddress(g_hRealWinmm, "mmioSendMessage");
    g_realWinmm[134] = GetProcAddress(g_hRealWinmm, "mmioSetBuffer");
    g_realWinmm[135] = GetProcAddress(g_hRealWinmm, "mmioSetInfo");
    g_realWinmm[136] = GetProcAddress(g_hRealWinmm, "mmioStringToFOURCCA");
    g_realWinmm[137] = GetProcAddress(g_hRealWinmm, "mmioStringToFOURCCW");
    g_realWinmm[138] = GetProcAddress(g_hRealWinmm, "mmioWrite");
    g_realWinmm[139] = GetProcAddress(g_hRealWinmm, "mmsystemGetVersion");
    g_realWinmm[140] = GetProcAddress(g_hRealWinmm, "mod32Message");
    g_realWinmm[141] = GetProcAddress(g_hRealWinmm, "mxd32Message");
    g_realWinmm[142] = GetProcAddress(g_hRealWinmm, "sndPlaySoundA");
    g_realWinmm[143] = GetProcAddress(g_hRealWinmm, "sndPlaySoundW");
    g_realWinmm[144] = GetProcAddress(g_hRealWinmm, "tid32Message");
    g_realWinmm[145] = GetProcAddress(g_hRealWinmm, "timeBeginPeriod");
    g_realWinmm[146] = GetProcAddress(g_hRealWinmm, "timeEndPeriod");
    g_realWinmm[147] = GetProcAddress(g_hRealWinmm, "timeGetDevCaps");
    g_realWinmm[148] = GetProcAddress(g_hRealWinmm, "timeGetSystemTime");
    g_realWinmm[149] = GetProcAddress(g_hRealWinmm, "timeGetTime");
    g_realWinmm[150] = GetProcAddress(g_hRealWinmm, "timeKillEvent");
    g_realWinmm[151] = GetProcAddress(g_hRealWinmm, "timeSetEvent");
    g_realWinmm[152] = GetProcAddress(g_hRealWinmm, "waveInAddBuffer");
    g_realWinmm[153] = GetProcAddress(g_hRealWinmm, "waveInClose");
    g_realWinmm[154] = GetProcAddress(g_hRealWinmm, "waveInGetDevCapsA");
    g_realWinmm[155] = GetProcAddress(g_hRealWinmm, "waveInGetDevCapsW");
    g_realWinmm[156] = GetProcAddress(g_hRealWinmm, "waveInGetErrorTextA");
    g_realWinmm[157] = GetProcAddress(g_hRealWinmm, "waveInGetErrorTextW");
    g_realWinmm[158] = GetProcAddress(g_hRealWinmm, "waveInGetID");
    g_realWinmm[159] = GetProcAddress(g_hRealWinmm, "waveInGetNumDevs");
    g_realWinmm[160] = GetProcAddress(g_hRealWinmm, "waveInGetPosition");
    g_realWinmm[161] = GetProcAddress(g_hRealWinmm, "waveInMessage");
    g_realWinmm[162] = GetProcAddress(g_hRealWinmm, "waveInOpen");
    g_realWinmm[163] = GetProcAddress(g_hRealWinmm, "waveInPrepareHeader");
    g_realWinmm[164] = GetProcAddress(g_hRealWinmm, "waveInReset");
    g_realWinmm[165] = GetProcAddress(g_hRealWinmm, "waveInStart");
    g_realWinmm[166] = GetProcAddress(g_hRealWinmm, "waveInStop");
    g_realWinmm[167] = GetProcAddress(g_hRealWinmm, "waveInUnprepareHeader");
    g_realWinmm[168] = GetProcAddress(g_hRealWinmm, "waveOutBreakLoop");
    g_realWinmm[169] = GetProcAddress(g_hRealWinmm, "waveOutClose");
    g_realWinmm[170] = GetProcAddress(g_hRealWinmm, "waveOutGetDevCapsA");
    g_realWinmm[171] = GetProcAddress(g_hRealWinmm, "waveOutGetDevCapsW");
    g_realWinmm[172] = GetProcAddress(g_hRealWinmm, "waveOutGetErrorTextA");
    g_realWinmm[173] = GetProcAddress(g_hRealWinmm, "waveOutGetErrorTextW");
    g_realWinmm[174] = GetProcAddress(g_hRealWinmm, "waveOutGetID");
    g_realWinmm[175] = GetProcAddress(g_hRealWinmm, "waveOutGetNumDevs");
    g_realWinmm[176] = GetProcAddress(g_hRealWinmm, "waveOutGetPitch");
    g_realWinmm[177] = GetProcAddress(g_hRealWinmm, "waveOutGetPlaybackRate");
    g_realWinmm[178] = GetProcAddress(g_hRealWinmm, "waveOutGetPosition");
    g_realWinmm[179] = GetProcAddress(g_hRealWinmm, "waveOutGetVolume");
    g_realWinmm[180] = GetProcAddress(g_hRealWinmm, "waveOutMessage");
    g_realWinmm[181] = GetProcAddress(g_hRealWinmm, "waveOutOpen");
    g_realWinmm[182] = GetProcAddress(g_hRealWinmm, "waveOutPause");
    g_realWinmm[183] = GetProcAddress(g_hRealWinmm, "waveOutPrepareHeader");
    g_realWinmm[184] = GetProcAddress(g_hRealWinmm, "waveOutReset");
    g_realWinmm[185] = GetProcAddress(g_hRealWinmm, "waveOutRestart");
    g_realWinmm[186] = GetProcAddress(g_hRealWinmm, "waveOutSetPitch");
    g_realWinmm[187] = GetProcAddress(g_hRealWinmm, "waveOutSetPlaybackRate");
    g_realWinmm[188] = GetProcAddress(g_hRealWinmm, "waveOutSetVolume");
    g_realWinmm[189] = GetProcAddress(g_hRealWinmm, "waveOutUnprepareHeader");
    g_realWinmm[190] = GetProcAddress(g_hRealWinmm, "waveOutWrite");
    g_realWinmm[191] = GetProcAddress(g_hRealWinmm, "wid32Message");
    g_realWinmm[192] = GetProcAddress(g_hRealWinmm, "wod32Message");
}

extern "C" {
__declspec(naked) void __cdecl proxy_0(void) { __asm { jmp dword ptr [g_realWinmm + 0] } }
__declspec(naked) void __cdecl proxy_1(void) { __asm { jmp dword ptr [g_realWinmm + 4] } }
__declspec(naked) void __cdecl proxy_2(void) { __asm { jmp dword ptr [g_realWinmm + 8] } }
__declspec(naked) void __cdecl proxy_3(void) { __asm { jmp dword ptr [g_realWinmm + 12] } }
__declspec(naked) void __cdecl proxy_4(void) { __asm { jmp dword ptr [g_realWinmm + 16] } }
__declspec(naked) void __cdecl proxy_5(void) { __asm { jmp dword ptr [g_realWinmm + 20] } }
__declspec(naked) void __cdecl proxy_6(void) { __asm { jmp dword ptr [g_realWinmm + 24] } }
__declspec(naked) void __cdecl proxy_7(void) { __asm { jmp dword ptr [g_realWinmm + 28] } }
__declspec(naked) void __cdecl proxy_8(void) { __asm { jmp dword ptr [g_realWinmm + 32] } }
__declspec(naked) void __cdecl proxy_9(void) { __asm { jmp dword ptr [g_realWinmm + 36] } }
__declspec(naked) void __cdecl proxy_10(void) { __asm { jmp dword ptr [g_realWinmm + 40] } }
__declspec(naked) void __cdecl proxy_11(void) { __asm { jmp dword ptr [g_realWinmm + 44] } }
__declspec(naked) void __cdecl proxy_12(void) { __asm { jmp dword ptr [g_realWinmm + 48] } }
__declspec(naked) void __cdecl proxy_13(void) { __asm { jmp dword ptr [g_realWinmm + 52] } }
__declspec(naked) void __cdecl proxy_14(void) { __asm { jmp dword ptr [g_realWinmm + 56] } }
__declspec(naked) void __cdecl proxy_15(void) { __asm { jmp dword ptr [g_realWinmm + 60] } }
__declspec(naked) void __cdecl proxy_16(void) { __asm { jmp dword ptr [g_realWinmm + 64] } }
__declspec(naked) void __cdecl proxy_17(void) { __asm { jmp dword ptr [g_realWinmm + 68] } }
__declspec(naked) void __cdecl proxy_18(void) { __asm { jmp dword ptr [g_realWinmm + 72] } }
__declspec(naked) void __cdecl proxy_19(void) { __asm { jmp dword ptr [g_realWinmm + 76] } }
__declspec(naked) void __cdecl proxy_20(void) { __asm { jmp dword ptr [g_realWinmm + 80] } }
__declspec(naked) void __cdecl proxy_21(void) { __asm { jmp dword ptr [g_realWinmm + 84] } }
__declspec(naked) void __cdecl proxy_22(void) { __asm { jmp dword ptr [g_realWinmm + 88] } }
__declspec(naked) void __cdecl proxy_23(void) { __asm { jmp dword ptr [g_realWinmm + 92] } }
__declspec(naked) void __cdecl proxy_24(void) { __asm { jmp dword ptr [g_realWinmm + 96] } }
__declspec(naked) void __cdecl proxy_25(void) { __asm { jmp dword ptr [g_realWinmm + 100] } }
__declspec(naked) void __cdecl proxy_26(void) { __asm { jmp dword ptr [g_realWinmm + 104] } }
__declspec(naked) void __cdecl proxy_27(void) { __asm { jmp dword ptr [g_realWinmm + 108] } }
__declspec(naked) void __cdecl proxy_28(void) { __asm { jmp dword ptr [g_realWinmm + 112] } }
__declspec(naked) void __cdecl proxy_29(void) { __asm { jmp dword ptr [g_realWinmm + 116] } }
__declspec(naked) void __cdecl proxy_30(void) { __asm { jmp dword ptr [g_realWinmm + 120] } }
__declspec(naked) void __cdecl proxy_31(void) { __asm { jmp dword ptr [g_realWinmm + 124] } }
__declspec(naked) void __cdecl proxy_32(void) { __asm { jmp dword ptr [g_realWinmm + 128] } }
__declspec(naked) void __cdecl proxy_33(void) { __asm { jmp dword ptr [g_realWinmm + 132] } }
__declspec(naked) void __cdecl proxy_34(void) { __asm { jmp dword ptr [g_realWinmm + 136] } }
__declspec(naked) void __cdecl proxy_35(void) { __asm { jmp dword ptr [g_realWinmm + 140] } }
__declspec(naked) void __cdecl proxy_36(void) { __asm { jmp dword ptr [g_realWinmm + 144] } }
__declspec(naked) void __cdecl proxy_37(void) { __asm { jmp dword ptr [g_realWinmm + 148] } }
__declspec(naked) void __cdecl proxy_38(void) { __asm { jmp dword ptr [g_realWinmm + 152] } }
__declspec(naked) void __cdecl proxy_39(void) { __asm { jmp dword ptr [g_realWinmm + 156] } }
__declspec(naked) void __cdecl proxy_40(void) { __asm { jmp dword ptr [g_realWinmm + 160] } }
__declspec(naked) void __cdecl proxy_41(void) { __asm { jmp dword ptr [g_realWinmm + 164] } }
__declspec(naked) void __cdecl proxy_42(void) { __asm { jmp dword ptr [g_realWinmm + 168] } }
__declspec(naked) void __cdecl proxy_43(void) { __asm { jmp dword ptr [g_realWinmm + 172] } }
__declspec(naked) void __cdecl proxy_44(void) { __asm { jmp dword ptr [g_realWinmm + 176] } }
__declspec(naked) void __cdecl proxy_45(void) { __asm { jmp dword ptr [g_realWinmm + 180] } }
__declspec(naked) void __cdecl proxy_46(void) { __asm { jmp dword ptr [g_realWinmm + 184] } }
__declspec(naked) void __cdecl proxy_47(void) { __asm { jmp dword ptr [g_realWinmm + 188] } }
__declspec(naked) void __cdecl proxy_48(void) { __asm { jmp dword ptr [g_realWinmm + 192] } }
__declspec(naked) void __cdecl proxy_49(void) { __asm { jmp dword ptr [g_realWinmm + 196] } }
__declspec(naked) void __cdecl proxy_50(void) { __asm { jmp dword ptr [g_realWinmm + 200] } }
__declspec(naked) void __cdecl proxy_51(void) { __asm { jmp dword ptr [g_realWinmm + 204] } }
__declspec(naked) void __cdecl proxy_52(void) { __asm { jmp dword ptr [g_realWinmm + 208] } }
__declspec(naked) void __cdecl proxy_53(void) { __asm { jmp dword ptr [g_realWinmm + 212] } }
__declspec(naked) void __cdecl proxy_54(void) { __asm { jmp dword ptr [g_realWinmm + 216] } }
__declspec(naked) void __cdecl proxy_55(void) { __asm { jmp dword ptr [g_realWinmm + 220] } }
__declspec(naked) void __cdecl proxy_56(void) { __asm { jmp dword ptr [g_realWinmm + 224] } }
__declspec(naked) void __cdecl proxy_57(void) { __asm { jmp dword ptr [g_realWinmm + 228] } }
__declspec(naked) void __cdecl proxy_58(void) { __asm { jmp dword ptr [g_realWinmm + 232] } }
__declspec(naked) void __cdecl proxy_59(void) { __asm { jmp dword ptr [g_realWinmm + 236] } }
__declspec(naked) void __cdecl proxy_60(void) { __asm { jmp dword ptr [g_realWinmm + 240] } }
__declspec(naked) void __cdecl proxy_61(void) { __asm { jmp dword ptr [g_realWinmm + 244] } }
__declspec(naked) void __cdecl proxy_62(void) { __asm { jmp dword ptr [g_realWinmm + 248] } }
__declspec(naked) void __cdecl proxy_63(void) { __asm { jmp dword ptr [g_realWinmm + 252] } }
__declspec(naked) void __cdecl proxy_64(void) { __asm { jmp dword ptr [g_realWinmm + 256] } }
__declspec(naked) void __cdecl proxy_65(void) { __asm { jmp dword ptr [g_realWinmm + 260] } }
__declspec(naked) void __cdecl proxy_66(void) { __asm { jmp dword ptr [g_realWinmm + 264] } }
__declspec(naked) void __cdecl proxy_67(void) { __asm { jmp dword ptr [g_realWinmm + 268] } }
__declspec(naked) void __cdecl proxy_68(void) { __asm { jmp dword ptr [g_realWinmm + 272] } }
__declspec(naked) void __cdecl proxy_69(void) { __asm { jmp dword ptr [g_realWinmm + 276] } }
__declspec(naked) void __cdecl proxy_70(void) { __asm { jmp dword ptr [g_realWinmm + 280] } }
__declspec(naked) void __cdecl proxy_71(void) { __asm { jmp dword ptr [g_realWinmm + 284] } }
__declspec(naked) void __cdecl proxy_72(void) { __asm { jmp dword ptr [g_realWinmm + 288] } }
__declspec(naked) void __cdecl proxy_73(void) { __asm { jmp dword ptr [g_realWinmm + 292] } }
__declspec(naked) void __cdecl proxy_74(void) { __asm { jmp dword ptr [g_realWinmm + 296] } }
__declspec(naked) void __cdecl proxy_75(void) { __asm { jmp dword ptr [g_realWinmm + 300] } }
__declspec(naked) void __cdecl proxy_76(void) { __asm { jmp dword ptr [g_realWinmm + 304] } }
__declspec(naked) void __cdecl proxy_77(void) { __asm { jmp dword ptr [g_realWinmm + 308] } }
__declspec(naked) void __cdecl proxy_78(void) { __asm { jmp dword ptr [g_realWinmm + 312] } }
__declspec(naked) void __cdecl proxy_79(void) { __asm { jmp dword ptr [g_realWinmm + 316] } }
__declspec(naked) void __cdecl proxy_80(void) { __asm { jmp dword ptr [g_realWinmm + 320] } }
__declspec(naked) void __cdecl proxy_81(void) { __asm { jmp dword ptr [g_realWinmm + 324] } }
__declspec(naked) void __cdecl proxy_82(void) { __asm { jmp dword ptr [g_realWinmm + 328] } }
__declspec(naked) void __cdecl proxy_83(void) { __asm { jmp dword ptr [g_realWinmm + 332] } }
__declspec(naked) void __cdecl proxy_84(void) { __asm { jmp dword ptr [g_realWinmm + 336] } }
__declspec(naked) void __cdecl proxy_85(void) { __asm { jmp dword ptr [g_realWinmm + 340] } }
__declspec(naked) void __cdecl proxy_86(void) { __asm { jmp dword ptr [g_realWinmm + 344] } }
__declspec(naked) void __cdecl proxy_87(void) { __asm { jmp dword ptr [g_realWinmm + 348] } }
__declspec(naked) void __cdecl proxy_88(void) { __asm { jmp dword ptr [g_realWinmm + 352] } }
__declspec(naked) void __cdecl proxy_89(void) { __asm { jmp dword ptr [g_realWinmm + 356] } }
__declspec(naked) void __cdecl proxy_90(void) { __asm { jmp dword ptr [g_realWinmm + 360] } }
__declspec(naked) void __cdecl proxy_91(void) { __asm { jmp dword ptr [g_realWinmm + 364] } }
__declspec(naked) void __cdecl proxy_92(void) { __asm { jmp dword ptr [g_realWinmm + 368] } }
__declspec(naked) void __cdecl proxy_93(void) { __asm { jmp dword ptr [g_realWinmm + 372] } }
__declspec(naked) void __cdecl proxy_94(void) { __asm { jmp dword ptr [g_realWinmm + 376] } }
__declspec(naked) void __cdecl proxy_95(void) { __asm { jmp dword ptr [g_realWinmm + 380] } }
__declspec(naked) void __cdecl proxy_96(void) { __asm { jmp dword ptr [g_realWinmm + 384] } }
__declspec(naked) void __cdecl proxy_97(void) { __asm { jmp dword ptr [g_realWinmm + 388] } }
__declspec(naked) void __cdecl proxy_98(void) { __asm { jmp dword ptr [g_realWinmm + 392] } }
__declspec(naked) void __cdecl proxy_99(void) { __asm { jmp dword ptr [g_realWinmm + 396] } }
__declspec(naked) void __cdecl proxy_100(void) { __asm { jmp dword ptr [g_realWinmm + 400] } }
__declspec(naked) void __cdecl proxy_101(void) { __asm { jmp dword ptr [g_realWinmm + 404] } }
__declspec(naked) void __cdecl proxy_102(void) { __asm { jmp dword ptr [g_realWinmm + 408] } }
__declspec(naked) void __cdecl proxy_103(void) { __asm { jmp dword ptr [g_realWinmm + 412] } }
__declspec(naked) void __cdecl proxy_104(void) { __asm { jmp dword ptr [g_realWinmm + 416] } }
__declspec(naked) void __cdecl proxy_105(void) { __asm { jmp dword ptr [g_realWinmm + 420] } }
__declspec(naked) void __cdecl proxy_106(void) { __asm { jmp dword ptr [g_realWinmm + 424] } }
__declspec(naked) void __cdecl proxy_107(void) { __asm { jmp dword ptr [g_realWinmm + 428] } }
__declspec(naked) void __cdecl proxy_108(void) { __asm { jmp dword ptr [g_realWinmm + 432] } }
__declspec(naked) void __cdecl proxy_109(void) { __asm { jmp dword ptr [g_realWinmm + 436] } }
__declspec(naked) void __cdecl proxy_110(void) { __asm { jmp dword ptr [g_realWinmm + 440] } }
__declspec(naked) void __cdecl proxy_111(void) { __asm { jmp dword ptr [g_realWinmm + 444] } }
__declspec(naked) void __cdecl proxy_112(void) { __asm { jmp dword ptr [g_realWinmm + 448] } }
__declspec(naked) void __cdecl proxy_113(void) { __asm { jmp dword ptr [g_realWinmm + 452] } }
__declspec(naked) void __cdecl proxy_114(void) { __asm { jmp dword ptr [g_realWinmm + 456] } }
__declspec(naked) void __cdecl proxy_115(void) { __asm { jmp dword ptr [g_realWinmm + 460] } }
__declspec(naked) void __cdecl proxy_116(void) { __asm { jmp dword ptr [g_realWinmm + 464] } }
__declspec(naked) void __cdecl proxy_117(void) { __asm { jmp dword ptr [g_realWinmm + 468] } }
__declspec(naked) void __cdecl proxy_118(void) { __asm { jmp dword ptr [g_realWinmm + 472] } }
__declspec(naked) void __cdecl proxy_119(void) { __asm { jmp dword ptr [g_realWinmm + 476] } }
__declspec(naked) void __cdecl proxy_120(void) { __asm { jmp dword ptr [g_realWinmm + 480] } }
__declspec(naked) void __cdecl proxy_121(void) { __asm { jmp dword ptr [g_realWinmm + 484] } }
__declspec(naked) void __cdecl proxy_122(void) { __asm { jmp dword ptr [g_realWinmm + 488] } }
__declspec(naked) void __cdecl proxy_123(void) { __asm { jmp dword ptr [g_realWinmm + 492] } }
__declspec(naked) void __cdecl proxy_124(void) { __asm { jmp dword ptr [g_realWinmm + 496] } }
__declspec(naked) void __cdecl proxy_125(void) { __asm { jmp dword ptr [g_realWinmm + 500] } }
__declspec(naked) void __cdecl proxy_126(void) { __asm { jmp dword ptr [g_realWinmm + 504] } }
__declspec(naked) void __cdecl proxy_127(void) { __asm { jmp dword ptr [g_realWinmm + 508] } }
__declspec(naked) void __cdecl proxy_128(void) { __asm { jmp dword ptr [g_realWinmm + 512] } }
__declspec(naked) void __cdecl proxy_129(void) { __asm { jmp dword ptr [g_realWinmm + 516] } }
__declspec(naked) void __cdecl proxy_130(void) { __asm { jmp dword ptr [g_realWinmm + 520] } }
__declspec(naked) void __cdecl proxy_131(void) { __asm { jmp dword ptr [g_realWinmm + 524] } }
__declspec(naked) void __cdecl proxy_132(void) { __asm { jmp dword ptr [g_realWinmm + 528] } }
__declspec(naked) void __cdecl proxy_133(void) { __asm { jmp dword ptr [g_realWinmm + 532] } }
__declspec(naked) void __cdecl proxy_134(void) { __asm { jmp dword ptr [g_realWinmm + 536] } }
__declspec(naked) void __cdecl proxy_135(void) { __asm { jmp dword ptr [g_realWinmm + 540] } }
__declspec(naked) void __cdecl proxy_136(void) { __asm { jmp dword ptr [g_realWinmm + 544] } }
__declspec(naked) void __cdecl proxy_137(void) { __asm { jmp dword ptr [g_realWinmm + 548] } }
__declspec(naked) void __cdecl proxy_138(void) { __asm { jmp dword ptr [g_realWinmm + 552] } }
__declspec(naked) void __cdecl proxy_139(void) { __asm { jmp dword ptr [g_realWinmm + 556] } }
__declspec(naked) void __cdecl proxy_140(void) { __asm { jmp dword ptr [g_realWinmm + 560] } }
__declspec(naked) void __cdecl proxy_141(void) { __asm { jmp dword ptr [g_realWinmm + 564] } }
__declspec(naked) void __cdecl proxy_142(void) { __asm { jmp dword ptr [g_realWinmm + 568] } }
__declspec(naked) void __cdecl proxy_143(void) { __asm { jmp dword ptr [g_realWinmm + 572] } }
__declspec(naked) void __cdecl proxy_144(void) { __asm { jmp dword ptr [g_realWinmm + 576] } }
__declspec(naked) void __cdecl proxy_145(void) { __asm { jmp dword ptr [g_realWinmm + 580] } }
__declspec(naked) void __cdecl proxy_146(void) { __asm { jmp dword ptr [g_realWinmm + 584] } }
__declspec(naked) void __cdecl proxy_147(void) { __asm { jmp dword ptr [g_realWinmm + 588] } }
__declspec(naked) void __cdecl proxy_148(void) { __asm { jmp dword ptr [g_realWinmm + 592] } }
__declspec(naked) void __cdecl proxy_149(void) { __asm { jmp dword ptr [g_realWinmm + 596] } }
__declspec(naked) void __cdecl proxy_150(void) { __asm { jmp dword ptr [g_realWinmm + 600] } }
__declspec(naked) void __cdecl proxy_151(void) { __asm { jmp dword ptr [g_realWinmm + 604] } }
__declspec(naked) void __cdecl proxy_152(void) { __asm { jmp dword ptr [g_realWinmm + 608] } }
__declspec(naked) void __cdecl proxy_153(void) { __asm { jmp dword ptr [g_realWinmm + 612] } }
__declspec(naked) void __cdecl proxy_154(void) { __asm { jmp dword ptr [g_realWinmm + 616] } }
__declspec(naked) void __cdecl proxy_155(void) { __asm { jmp dword ptr [g_realWinmm + 620] } }
__declspec(naked) void __cdecl proxy_156(void) { __asm { jmp dword ptr [g_realWinmm + 624] } }
__declspec(naked) void __cdecl proxy_157(void) { __asm { jmp dword ptr [g_realWinmm + 628] } }
__declspec(naked) void __cdecl proxy_158(void) { __asm { jmp dword ptr [g_realWinmm + 632] } }
__declspec(naked) void __cdecl proxy_159(void) { __asm { jmp dword ptr [g_realWinmm + 636] } }
__declspec(naked) void __cdecl proxy_160(void) { __asm { jmp dword ptr [g_realWinmm + 640] } }
__declspec(naked) void __cdecl proxy_161(void) { __asm { jmp dword ptr [g_realWinmm + 644] } }
__declspec(naked) void __cdecl proxy_162(void) { __asm { jmp dword ptr [g_realWinmm + 648] } }
__declspec(naked) void __cdecl proxy_163(void) { __asm { jmp dword ptr [g_realWinmm + 652] } }
__declspec(naked) void __cdecl proxy_164(void) { __asm { jmp dword ptr [g_realWinmm + 656] } }
__declspec(naked) void __cdecl proxy_165(void) { __asm { jmp dword ptr [g_realWinmm + 660] } }
__declspec(naked) void __cdecl proxy_166(void) { __asm { jmp dword ptr [g_realWinmm + 664] } }
__declspec(naked) void __cdecl proxy_167(void) { __asm { jmp dword ptr [g_realWinmm + 668] } }
__declspec(naked) void __cdecl proxy_168(void) { __asm { jmp dword ptr [g_realWinmm + 672] } }
__declspec(naked) void __cdecl proxy_169(void) { __asm { jmp dword ptr [g_realWinmm + 676] } }
__declspec(naked) void __cdecl proxy_170(void) { __asm { jmp dword ptr [g_realWinmm + 680] } }
__declspec(naked) void __cdecl proxy_171(void) { __asm { jmp dword ptr [g_realWinmm + 684] } }
__declspec(naked) void __cdecl proxy_172(void) { __asm { jmp dword ptr [g_realWinmm + 688] } }
__declspec(naked) void __cdecl proxy_173(void) { __asm { jmp dword ptr [g_realWinmm + 692] } }
__declspec(naked) void __cdecl proxy_174(void) { __asm { jmp dword ptr [g_realWinmm + 696] } }
__declspec(naked) void __cdecl proxy_175(void) { __asm { jmp dword ptr [g_realWinmm + 700] } }
__declspec(naked) void __cdecl proxy_176(void) { __asm { jmp dword ptr [g_realWinmm + 704] } }
__declspec(naked) void __cdecl proxy_177(void) { __asm { jmp dword ptr [g_realWinmm + 708] } }
__declspec(naked) void __cdecl proxy_178(void) { __asm { jmp dword ptr [g_realWinmm + 712] } }
__declspec(naked) void __cdecl proxy_179(void) { __asm { jmp dword ptr [g_realWinmm + 716] } }
__declspec(naked) void __cdecl proxy_180(void) { __asm { jmp dword ptr [g_realWinmm + 720] } }
__declspec(naked) void __cdecl proxy_181(void) { __asm { jmp dword ptr [g_realWinmm + 724] } }
__declspec(naked) void __cdecl proxy_182(void) { __asm { jmp dword ptr [g_realWinmm + 728] } }
__declspec(naked) void __cdecl proxy_183(void) { __asm { jmp dword ptr [g_realWinmm + 732] } }
__declspec(naked) void __cdecl proxy_184(void) { __asm { jmp dword ptr [g_realWinmm + 736] } }
__declspec(naked) void __cdecl proxy_185(void) { __asm { jmp dword ptr [g_realWinmm + 740] } }
__declspec(naked) void __cdecl proxy_186(void) { __asm { jmp dword ptr [g_realWinmm + 744] } }
__declspec(naked) void __cdecl proxy_187(void) { __asm { jmp dword ptr [g_realWinmm + 748] } }
__declspec(naked) void __cdecl proxy_188(void) { __asm { jmp dword ptr [g_realWinmm + 752] } }
__declspec(naked) void __cdecl proxy_189(void) { __asm { jmp dword ptr [g_realWinmm + 756] } }
__declspec(naked) void __cdecl proxy_190(void) { __asm { jmp dword ptr [g_realWinmm + 760] } }
__declspec(naked) void __cdecl proxy_191(void) { __asm { jmp dword ptr [g_realWinmm + 764] } }
__declspec(naked) void __cdecl proxy_192(void) { __asm { jmp dword ptr [g_realWinmm + 768] } }
}

