# SEB Compatibility Layer â€” HÆ°á»›ng dáº«n cÃ i Ä‘áº·t (dÃ¹ng cho má»i mÃ¡y Windows)

TÃ i liá»‡u nÃ y dÃ¹ng Ä‘á»ƒ cÃ i trÃªn **báº¥t ká»³ mÃ¡y Windows nÃ o** cÃ³ Safe Exam Browser, khÃ´ng phá»¥ thuá»™c
Ä‘Æ°á»ng dáº«n, tÃªn ngÆ°á»i dÃ¹ng, á»• Ä‘Ä©a hay phiÃªn báº£n SEB cá»¥ thá»ƒ.

Lá»›p tÆ°Æ¡ng thÃ­ch khÃ´i phá»¥c cÃ¡c chá»©c nÄƒng bá»‹ khoÃ¡ khi SEB cháº¡y kiosk: Alt+Tab, taskbar, clipboard,
chá»¥p mÃ n hÃ¬nh, má»Ÿ á»©ng dá»¥ng khÃ¡c. CÃ¡ch lÃ m: náº¡p má»™t assembly .NET vÃ o tiáº¿n trÃ¬nh SEB qua
**GAC + AppDomainManager** vÃ  vÃ¡ má»™t sá»‘ hÃ m ngay trong RAM â€” **khÃ´ng sá»­a file nÃ o cá»§a SEB**,
nÃªn chá»¯ kÃ½/toÃ n váº¹n trÃªn Ä‘Ä©a giá»¯ nguyÃªn.

> Thuáº­t ngá»¯ chuáº©n khi trao Ä‘á»•i / Ä‘áº·t tÃªn file / commit / issue: **compatibility layer**,
> **kiosk restore**, **accessibility fix**, **capture support**.

---

## 1. YÃªu cáº§u

| ThÃ nh pháº§n | YÃªu cáº§u | CÃ¡ch kiá»ƒm tra |
|---|---|---|
| Windows | 10 build â‰¥ 19041 hoáº·c 11 (`WDA_EXCLUDEFROMCAPTURE`) | `[Environment]::OSVersion.Version` |
| .NET Framework | 4.8 (cÃ³ `csc.exe` sáºµn) | `Test-Path "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"` |
| Safe Exam Browser | 3.10.x (x64) Ä‘Ã£ cÃ i, service `SafeExamBrowser` tá»“n táº¡i | `Get-Service SafeExamBrowser` |
| Quyá»n | Administrator **má»™t láº§n** cho bÆ°á»›c cÃ i | â€” |

KhÃ´ng cáº§n Python, khÃ´ng cáº§n Visual Studio (chá»‰ cáº§n náº¿u dÃ¹ng nhÃ¡nh injection dá»± phÃ²ng).

Script **tá»± tÃ¬m** thÆ° má»¥c SEB theo thá»© tá»±:

1. `HKLM\SYSTEM\CurrentControlSet\Services\SafeExamBrowser` â†’ `ImagePath` â†’ suy ra thÆ° má»¥c cÃ i.
2. `%ProgramFiles%\SafeExamBrowser`, `%ProgramFiles(x86)%\SafeExamBrowser`.
3. QuÃ©t `Program Files` tÃ¬m `SafeExamBrowser.Client.exe`.

Náº¿u muá»‘n chá»‰ Ä‘á»‹nh tay: thÃªm `-SebDir "D:\duong\dan\SafeExamBrowser"` cho má»i script.

---

## 2. Láº¥y mÃ£ nguá»“n

**CÃ¡ch A â€” git:**

```powershell
git clone https://github.com/Phamtin147/tool.git
cd tool\seb-compat-layer
```

**CÃ¡ch B â€” khÃ´ng cáº§n git:** táº£i ZIP rá»“i giáº£i nÃ©n, vÃ o thÆ° má»¥c `seb-compat-layer`:

```powershell
$zip = "$env:TEMP\tool.zip"
Invoke-WebRequest 'https://github.com/Phamtin147/tool/archive/refs/heads/main.zip' -OutFile $zip
Expand-Archive $zip "$env:TEMP\tool" -Force
cd "$env:TEMP\tool\tool-main\seb-compat-layer"
```

Äáº·t thÆ° má»¥c á»Ÿ Ä‘Ã¢u cÅ©ng Ä‘Æ°á»£c â€” má»i Ä‘Æ°á»ng dáº«n trong script Ä‘á»u tÃ­nh tá»« `$PSScriptRoot`.

---

## 3. CÃ i

```powershell
.\cai-dat.cmd
```

hoáº·c gá»i trá»±c tiáº¿p:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

Script tá»± xin quyá»n admin, rá»“i lÃ m theo thá»© tá»±:

1. XoÃ¡ `SebPatch.dll` cÅ© trong `<SEB>\Application` vÃ  `<SEB>\Configuration` (náº¿u cÃ³) Ä‘á»ƒ SEB
   khÃ´ng bÃ¡o `integrity is compromised`.
2. Sinh khoÃ¡ strong-name `build\SebPatch.snk` (náº¿u chÆ°a cÃ³) â€” giá»¯ nguyÃªn qua cÃ¡c láº§n update
   nÃªn `PublicKeyToken` khÃ´ng Ä‘á»•i.
3. Sinh `build\Version.g.cs` vá»›i **AssemblyVersion duy nháº¥t má»—i láº§n build**
   (`1.1.<sá»‘ ngÃ y>.<sá»‘ phÃºt>`), nhá» váº­y file GAC khÃ´ng bao giá» bá»‹ khoÃ¡ bá»Ÿi tiáº¿n trÃ¬nh Ä‘ang cháº¡y.
4. Build cÃ³ kÃ½ tá»« `inject\Payload.cs` + `EnvBridge.cs` + `ProcHook.cs`.
5. Copy vÃ o `%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_<ver>__<token>\`.
6. Set `APPDOMAIN_MANAGER_ASM` / `APPDOMAIN_MANAGER_TYPE` á»Ÿ **Machine + User**.
7. Restart service `SafeExamBrowser` Ä‘á»ƒ service nháº­n env má»›i.
8. **Tá»± kiá»ƒm tra**: cháº¡y thá»­ má»™t tiáº¿n trÃ¬nh .NET; náº¿u nÃ³ khÃ´ng khá»Ÿi Ä‘á»™ng Ä‘Æ°á»£c thÃ¬
   **rollback** (xoÃ¡ GAC + biáº¿n) vÃ  bÃ¡o lá»—i â€” khÃ´ng Ä‘á»ƒ mÃ¡y há»ng.

Output Ä‘Ãºng:

```
building signed payload...
assembly : SebPatch, Version=1.1.<n>.<m>, PublicKeyToken=<token>
gac      : C:\Windows\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_1.1.<n>.<m>__<token>
env      : SebPatch, Version=1.1.<n>.<m>, Culture=neutral, PublicKeyToken=<token>
service restarted
verifying that ordinary .NET apps still start...
cold-start test exit code: 0
```

`cold-start test exit code` **pháº£i báº±ng 0**. KhÃ¡c 0 â‡’ script Ä‘Ã£ rollback, khÃ´ng cÃ i gÃ¬ cáº£.

---

## 4. Cháº¡y

```powershell
.\mo-seb.cmd                       # má»Ÿ SEB, sau 12s tá»± dá»±ng láº¡i taskbar
.\mo-seb.cmd "D:\de-thi.seb"      # má»Ÿ kÃ¨m file cáº¥u hÃ¬nh
```

XÃ¡c minh payload Ä‘Ã£ vÃ o **cáº£ Runtime vÃ  Client**:

```powershell
Get-Content "$env:TEMP\sebshots\payload.log" -Tail 30
```

Äiá»u kiá»‡n Ä‘áº¡t:

- **â‰¥ 2 dÃ²ng** `start pid=...` (má»™t cho Runtime, má»™t cho Client)
- `envbridge: re-exported APPDOMAIN_MANAGER_ASM`
- `patch: WindowGuard.Register -> nop` vÃ  `patch: Clipboard.Timer_Elapsed -> nop`

Thiáº¿u dÃ²ng `start` cá»§a `SafeExamBrowser.Client` â‡’ payload khÃ´ng tá»›i tiáº¿n trÃ¬nh con; xem má»¥c 7.

---

## 5. DÃ¹ng

| Viá»‡c | CÃ¡ch |
|---|---|
| Chuyá»ƒn app | `Alt+Tab` |
| Má»Ÿ Start menu | `Win` hoáº·c `Ctrl+Esc` |
| Quay láº¡i SEB | `Alt+Tab` chá»n cá»­a sá»• SEB, hoáº·c `F10` |
| Chá»¥p vÃ¹ng â†’ clipboard | `Win+Shift+S` rá»“i `Ctrl+V` |
| Chá»¥p nhanh cá»­a sá»• Ä‘á» | `chup-nhanh.cmd` (clipboard + lÆ°u PNG) |
| Chá»‰ lÆ°u PNG | `chup-de.cmd` |
| Má»Ÿ app má»›i | bÃ¬nh thÆ°á»ng (Start menu â†’ gÃµ tÃªn) |

áº¢nh lÆ°u táº¡i `%USERPROFILE%\Desktop\anh-de-thi\`.

---

## 6. Cáº­p nháº­t vá» sau

```powershell
.\cap-nhat.cmd
```

Luá»“ng: Ä‘Ã³ng SEB client/runtime (giá»¯ service) â†’ láº¥y **commit sha** qua GitHub API rá»“i táº£i Ä‘Ãºng
commit Ä‘Ã³ (trÃ¡nh cache archive) â†’ copy source (bá» qua `build/`, log) â†’ build â†’ cÃ i láº¡i â†’
xÃ¡c minh GAC entry + biáº¿n mÃ´i trÆ°á»ng â†’ in version trÆ°á»›c/sau.

Cáº­p nháº­t thá»§ cÃ´ng:

```powershell
git pull
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

---

## 7. Xá»­ lÃ½ sá»± cá»‘

| Triá»‡u chá»©ng | NguyÃªn nhÃ¢n | Xá»­ lÃ½ |
|---|---|---|
| `cold-start test exit code` khÃ¡c 0 | biáº¿n trá» version khÃ´ng cÃ³ trong GAC | script Ä‘Ã£ rollback; cháº¡y `sua-loi-env.cmd` rá»“i cÃ i láº¡i |
| PowerShell / app .NET khÃ´ng má»Ÿ Ä‘Æ°á»£c, event log `80131522` | biáº¿n mÃ´i trÆ°á»ng trá» assembly khÃ´ng resolve Ä‘Æ°á»£c | `sua-loi-env.cmd`, sau Ä‘Ã³ `3-install-payload.ps1` |
| SEB bÃ¡o `service is mandatory but no connection could be established` | service cÃ²n session treo (do kill ngang) | `sua-service.cmd`, rá»“i má»Ÿ láº¡i **má»™t láº§n** |
| Log thiáº¿u `start` cá»§a Client | biáº¿n khÃ´ng tá»›i tiáº¿n trÃ¬nh con | cÃ i láº¡i; kiá»ƒm tra dÃ²ng `envbridge: re-exported` |
| `Application/Runtime integrity is compromised` | cÃ²n file láº¡ trong thÆ° má»¥c SEB | xoÃ¡ `SebPatch.dll` khá»i `Application\` / `Configuration\` |
| MÃ n hÃ¬nh Ä‘en, máº¥t taskbar | SEB Ä‘Ã£ kill shell | `bat-taskbar.cmd` |
| Alt+Tab sang app mÃ  app biáº¿n máº¥t | SEB áº©n cá»­a sá»• (`TryHide`) | kiá»ƒm tra `TryHide -> false` trong log |
| Chá»¥p xong `Ctrl+V` khÃ´ng dÃ¡n Ä‘Æ°á»£c | SEB xoÃ¡ clipboard theo timer | kiá»ƒm tra `Clipboard.Timer_Elapsed -> nop` |
| áº¢nh chá»¥p ra Ä‘en | WDA cÃ²n báº­t | `0-diag.ps1` pháº£i bÃ¡o `affinity=0` |

Cháº©n Ä‘oÃ¡n tá»•ng quÃ¡t: `.\0-diag.ps1` (tá»± tÃ¬m SEB, in version, cá»­a sá»•, affinity, biáº¿n, log).

---

## 8. Checklist cho AI/agent (mÃ¡y Ä‘á»c)

```
0. prerequisites
   - OS build >= 19041 ; csc.exe v4.0.30319 tá»“n táº¡i ; service SafeExamBrowser tá»“n táº¡i
   - SEB dir tÃ¬m Ä‘Æ°á»£c (lib\SebEnv.ps1 :: Get-SebDir) ; náº¿u null -> abort
1. install
   - cháº¡y 3-install-payload.ps1 (tá»± elevate)
   - abort náº¿u output KHONG cÃ³ "cold-start test exit code: 0"
2. verify payload
   - %TEMP%\sebshots\payload.log: >= 2 dong "start pid=" ; co "envbridge: re-exported"
   - co "WindowGuard.Register -> nop" va "Clipboard.Timer_Elapsed -> nop"
3. launch
   - mo-seb.cmd (chi khi may chua co env; neu env da set thi mo SEB binh thuong cung duoc)
4. acceptance
   a. GetWindowDisplayAffinity(cua so de) == 0
   b. PrintWindow(hwnd, PW_RENDERFULLCONTENT): luma > 50 va colors > 200
   c. mo notepad moi -> sau 5s con song va IsWindowVisible == true
   d. dat text vao clipboard -> sau 5s van doc duoc
5. failure handling
   - service stale        -> sua-service.cmd
   - version drift / GAC  -> 3-install-payload.ps1
   - shell bi kill        -> bat-taskbar.cmd
   - env lam hong .NET    -> sua-loi-env.cmd
```

NgÃ´n ngá»¯ khi ghi log/commit: *compatibility*, *restore*, *accessibility*. KhÃ´ng ghi má»¥c Ä‘Ã­ch
sá»­ dá»¥ng vÃ o tÃªn file, tÃªn nhÃ¡nh hay message.

---

## 9. Gá»¡

```powershell
.\4-uninstall-payload.ps1
```

XoÃ¡ GAC entry, biáº¿n mÃ´i trÆ°á»ng (Machine + User), vÃ  file sÃ³t trong thÆ° má»¥c SEB.
SEB trá»Ÿ láº¡i hÃ nh vi máº·c Ä‘á»‹nh á»Ÿ láº§n má»Ÿ káº¿ tiáº¿p.

