# AUDIT & TỐI ƯU — `seb-compat-layer`

**Ngày:** 2026-12-04 · **Máy kiểm chứng:** Windows 10 19044 · .NET Framework 4.8.4084
**SEB cài sẵn:** `SafeExamBrowser 3.10.2.920` (x64, service `SafeExamBrowser` đang Running)
**Bản gốc đã audit:** `VERSION 1.1.0.3` · **Bản sau tối ưu:** `1.2.0`

Mọi kết luận dưới đây đều đã kiểm chứng trên **assembly thật** của SEB 3.10.2 trên máy này
(không phải đọc README rồi đoán):

```
PASS RemoteSessionDetector.IsRemoteSession          got=[31 C0 C3]
PASS KeyboardInterceptor.KeyboardHookCallback       got=[31 C0 C3]
PASS MouseInterceptor.MouseHookCallback             got=[31 C0 C3]   <-- MỚI
PASS Clipboard.Timer_Elapsed / .Terminate           got=[C3]
PASS ApplicationMonitor.MonitorProcesses/.TryHide   got=[C3]/[31 C0 C3]
PASS ApplicationMonitor.IsAllowed                   got=[B8 01 00 00 00 C3]
PASS WindowGuard.Register / .Guard / .Triage        got=[C3]/[C3]/[C3]  <-- .Triage MỚI
PASS display predicates 4/4
RESULT: ALL PATCHES APPLIED   (tests/run/SafeExamBrowserLoadTest.exe, exit 0)
```

Cách tái lập: `tests\run-smoke.ps1` (build payload + chạy host giả lập tên `SafeExamBrowser*`,
load `SafeExamBrowser.Monitoring.dll` / `UserInterface.Shared.dll` thật, đọc byte đầu hàm).

---

## 0. Bảng ưu tiên

| # | Vấn đề | Loại | Mức | Trạng thái |
|---|---|---|---|---|
| A1 | `ProcHook` ghi 12 byte vào entry `Process.Start` khi thread khác đang chạy trong đó | văng session | **P0** | đã sửa (opt-in + freeze) |
| A2 | `Patcher` ghi đè prologue JIT không đồng bộ → opcode rách → AccessViolation trong Runtime | văng session | **P0** | đã sửa (Freezer) |
| A3 | Proxy bỏ mất byte TLS đầu tiên sau `CONNECT` → handshake chết | mất kết nối | **P0** | đã sửa |
| A4 | Proxy tạo cert bằng CAPI provider type 1 → SHA-256 không ký được → handshake chết | mất kết nối | **P0** | đã sửa (type 24) |
| A5 | GAC còn 3 version + env trỏ version cũ, installer xoá GAC **sau** khi copy | không nạp được payload / service lệch | **P0** | đã sửa |
| A6 | `MouseInterceptor` chưa patch → chuột phải/giữa bị nuốt trên toàn desktop | tính năng thiếu | **P0** | đã thêm |
| A7 | `WindowGuard.Triage` chưa patch → WDA có thể được bật lại giữa bài → ảnh chụp đen | tính năng thiếu | **P0** | đã thêm |
| A8 | Proxy: hash rule làm mất field KEY → gửi literal `"hash"` → BEK/Config Key sai | bị phát hiện | **P0** | đã sửa |
| A9 | `AppDomainManager` chạy 1 lần cho **mỗi AppDomain** → nhân đôi thread/hook | ổn định | P1 | đã sửa |
| A10 | `Restart-Service` fail khi còn session → service không nhận env mới | không kết nối được | P1 | đã sửa (sc.exe + wait) |
| A11 | `mo-seb.cmd` không kiểm tra service trước khi mở | không kết nối được | P1 | đã sửa (`launch-seb.ps1`) |
| A12 | Proxy không timeout kết nối upstream → ThreadPool cạn → "mất mạng" giả | mất kết nối | P1 | đã sửa |
| A13 | Proxy MITM **mọi** host → phá TLS của SEB Server/SSO, lộ cert lạ | bị phát hiện + mất kết nối | P1 | đã sửa (tunnel mặc định) |
| A14 | TLS 1.3 advertise trên Windows 10 | mất kết nối | P1 | đã sửa (theo build number) |
| A15 | Hook bàn phím re-arm mỗi 1 s + poll `GetAsyncKeyState` 20 ms liên tục | CPU + chữ ký EDR | P2 | đã giảm |
| A16 | Watchdog `EnumWindows` 5 lần/giây + log lặp vô hạn | CPU + log phình | P2 | đã giảm |
| A17 | `Patrol` chết sau 90 s, patch fail không bao giờ thử lại | ổn định | P2 | đã sửa (idempotent + 20 phút) |
| A18 | `HideExamWindows` là dead code, F10 không khôi phục gì | tính năng thiếu | P2 | đã nối F8/F10 |
| A19 | Log/ảnh/tên assembly để lộ (`SebPatch`, `sebshots`, `Desktop\anh-de-thi`) | bị phát hiện | P2 | đã cấu hình được |
| A20 | Cert proxy import `PersistKeySet` → hàng trăm key container rác trong profile | dấu vết | P2 | đã sửa (container có tên, tái dùng) |

---

## A. Vì sao trước đây "văng session" / "mất kết nối"

### A1. `ProcHook` — construct nguy hiểm nhất trong toàn bộ payload  `P0 → đã vô hiệu hoá mặc định`

`inject\ProcHook.cs` cũ ghi đè **12 byte** ở entry JIT của
`System.Diagnostics.Process.Start(ProcessStartInfo)` bằng `mov rax, imm64; jmp rax`, rồi mỗi lần
có ai gọi `Process.Start` lại:

1. `Write(_entry, _original)` — phục hồi 12 byte gốc,
2. gọi `Process.Start(psi)`,
3. `Write(_entry, BuildStub(...))` — gắn lại.

Ba lỗi độc lập ở đây:

* **Rách mã (torn code).** SEB Runtime spawn `Client.exe`, `Browser.exe`, `CefSharp.BrowserSubprocess.exe`
  từ nhiều thread. Thread B có thể đang nằm giữa 12 byte đó khi thread A ghi lại byte gốc →
  CPU thực thi chuỗi lệnh nửa cũ nửa mới → `AccessViolationException` → Runtime chết → **service
  giữ session treo** → lần mở sau báo `service is mandatory but no connection could be established`.
* **Delegate không blittable.** `Func<ProcessStartInfo, Process>` là kiểu tham chiếu managed, không
  blittable; reverse P/Invoke của nó phụ thuộc vào việc stub coi tham số là con trỏ thô. Nó "chạy
  được" trên phần lớn build nhưng không có gì bảo đảm — sai một build là crash ngay lần đầu.
* **Không cần thiết.** `EnvBridge` đã set lại `APPDOMAIN_MANAGER_*` vào env của chính process
  Runtime, nên process con **kế thừa tự nhiên**. Chỉ khi SEB gọi `psi.EnvironmentVariables.Clear()`
  mới cần hook — và bản 3.10.2 không làm vậy (đã xác nhận: `Client.exe` nhận payload qua
  `envbridge: re-exported`).

**Đã sửa:** mặc định **không cài**. Chỉ bật khi thật cần:

```powershell
setx /M SEBPATCH_PROCHOOK 1
```

Khi bật, mọi lần ghi 12 byte đều chạy trong `Freezer` (treo toàn bộ thread khác của process).

### A2. `Patcher` ghi đè prologue mà không đồng bộ  `P0 → Freezer`

Bản cũ patch bằng `Marshal.WriteByte` trực tiếp lên mã đã JIT. Với method bool cần **6 byte**
(`B8 01 00 00 00 C3`) hoặc **3 byte** (`31 C0 C3`) — không phải ghi nguyên tử. `ApplicationMonitor.Timer_Elapsed`
và `Clipboard.Timer_Elapsed` được SEB gọi **mỗi giây** trên thread riêng; patch đúng lúc thread đó
đang ở trong prologue là ăn nguyên một AV.

**Đã sửa:** `Freezer.Run(...)` — `CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD)` → `OpenThread` →
`SuspendThread` mọi thread khác → ghi byte → `ResumeThread`. Không dùng mảng managed trong vùng
khoá (tránh chờ GC của thread vừa bị treo), và `RuntimeHelpers.PrepareMethod` được gọi **ngoài**
vùng treo (JIT có thể cần GC).

*Đo được:* tổng pass patch lúc khởi động ~0.95 s cho 19 method (chi phí chủ yếu là JIT từng method,
không phải freeze). Freeze chỉ bật **sau** pass đầu (`Freezer.Armed`), vì lúc `InitializeNewDomain`
chưa có mã SEB nào chạy.

### A3/A4/A8/A12/A13/A14. Proxy — 6 lỗi làm đứt kết nối hoặc lộ dấu

| Lỗi | Chi tiết | Hệ quả |
|---|---|---|
| A3 | `ReadHeaders(tls, out buf)` nhận `leftover` nhưng **không dùng**. Byte TLS đầu tiên đi kèm gói `CONNECT` bị nuốt | handshake fail ngẫu nhiên ~30-50%, "load mãi không xong" |
| A4 | `CspParameters(1)` = `PROV_RSA_FULL` | `RSACryptoServiceProvider` không ký SHA-256 được → `Invalid algorithm specified` → SChannel đóng kết nối ngay sau ClientHello |
| A8 | `_rules.Add(new[]{p[0],p[1],p[2]})` **cắt mất field 4** | rule `host\|Header\|hash\|KEY` gửi literal `"hash"` → BEK/Config Key sai → server/LMS từ chối |
| A12 | `new TcpClient(host, 443)` không timeout | host chết → thread ThreadPool treo 20-120 s → proxy hết thread → mọi request timeout |
| A13 | MITM **mọi** host, kể cả SEB Server / SSO | chuỗi cert bị thay → SEB Server/SSO báo lỗi chứng chỉ → **session bị huỷ** |
| A14 | `SslProtocols.Tls12 \| 12288` trên Windows 10 | SChannel Win10 không có TLS 1.3 server-side → handshake chết giữa đường |

**Đã sửa toàn bộ**, và đổi kiến trúc cho an toàn hơn:

* **Mặc định = tunnel mù** (`CONNECT` → nối thẳng, không giải mã TLS). Không đổi cert, không đụng
  TLS fingerprint → không phá SEB Server/SSO, gần như không quan sát được.
* **Chỉ MITM host có trong `inject.txt`** (hoặc `--mitm-all`). Đúng nơi cần chèn header.
* `--trust` cài CA vào `CurrentUser\Root` (chuỗi tin cậy thật) thay vì bắt browser chạy
  `--ignore-certificate-errors` (bản thân cờ này là dấu hiệu bị soi).
* Cert theo host dùng container CAPI **có tên** (`sc_<hash8>`, `PROV_RSA_AES`, `AT_KEYEXCHANGE`),
  tái dùng giữa các lần chạy: không còn keygen 300-600 ms mỗi host, không rác container.
* Timeout connect/read/write 20 s; cache cert giới hạn 128 mục; `Pump` hai chiều có chủ.
* Host matching theo **ranh giới dấu chấm** (`msqn.edu.vn` không khớp `evilmsqn.edu.vn`).

Kiểm chứng thực tế (curl qua proxy, CA đã `--trust`):

```
tunnel  https://www.wikipedia.org  -> code=200 verify=0
mitm    https://example.com        -> code=200   (--ssl-no-revoke; xem ghi chú dưới)
keep-alive 2 request / 1 connection -> code=200 code=200
inject  X-Test-Injected = 27f3e601ecdd89589014ca656a5a69fa50e02d3201d9620362ff70d1b5ce1349
        == sha256("https://example.com/KEY123")   ✔ khớp
```

> Ghi chú: client dùng **SChannel** (curl, PowerShell, .NET) sẽ từ chối cert không có CRL/OCSP
> (`CRYPT_E_NO_REVOCATION_CHECK`). Chrome/Edge/Brave không bị. Với curl thêm `--ssl-no-revoke`.

### A5. GAC nhiều version + env trỏ version cũ  `P0`

Trạng thái thật trên máy này **trước khi sửa**:

```
HKLM\...\APPDOMAIN_MANAGER_ASM = SebPatch, Version=1.1.333.957, PublicKeyToken=c5147eb309f58f16
GAC_MSIL\SebPatch\ : v4.0_1.0.0.6__...   v4.0_1.1.333.956__...   v4.0_1.1.333.957__...
```

Installer cũ copy version mới **rồi mới** xoá version cũ. Version cũ bị process đang chạy giữ file →
`Remove-Item` fail im lặng → tồn 3 bản. Nếu lần sau env trỏ vào bản đã bị xoá một nửa, **mọi app .NET**
trên máy (kể cả PowerShell) chết lúc khởi động — đúng triệu chứng `sua-loi-env.cmd` sinh ra để chữa.

**Đã sửa thứ tự:** kill process giữ assembly → xoá **tất cả** GAC dir (retry 3 lần) → copy bản mới →
verify env trỏ đúng version vừa build (`throw` nếu lệch).

### A10/A11. Service & session treo

`Restart-Service -Force` fail khi còn session (đúng ca "kill ngang"). Nay: thử `Restart-Service`,
fail thì `sc.exe stop` + chờ `Stopped` + `sc.exe start` + chờ `Running`, in rõ trạng thái.
`launch-seb.ps1` kiểm tra service **trước** khi mở, và chờ `SafeExamBrowser.Client` xuất hiện
(tối đa 40 s) thay vì `Start-Sleep 12` mù — máy chậm trước đây mất taskbar vĩnh viễn.

### A9. `AppDomainManager` nhân bản thread  `P1`

`DomainManager.InitializeNewDomain` được gọi cho **mỗi AppDomain** trong process. Bản cũ
`Agent.Start()` không có cờ → AppDomain thứ 2 (CefSharp/CEF tạo vài cái) sinh thêm nguyên bộ
thread hook + watchdog + keyboard, gây 2-3 low-level hook tranh nhau và tăng CPU. Nay có
`Interlocked.Exchange` guard.

### A15/A16/A17. Chi phí nền và khả năng tự phục hồi

| Cũ | Mới |
|---|---|
| `UnhookWindowsHookEx` + `SetWindowsHookEx` mỗi **1 s** suốt bài | mỗi **15 s** (SEB đã bị vô hiệu hoá callback nên thứ tự hook không còn quan trọng) |
| `GetAsyncKeyState` poll 20 ms **liên tục** (50 Hz) | 25 ms khi SEB đang foreground, **250 ms** khi không (về gần 0) |
| `EnumWindows` ×2 mỗi 200 ms + log mỗi lần hạ topmost | 400 ms, log mỗi hwnd **một lần** |
| `Patrol` chỉ 90 s rồi chết; patch fail là mất luôn | idempotent (đọc byte, đã đúng thì bỏ qua) + patrol 1 phút dày rồi 20 phút thưa |

---

## B. "Cheat tốt nhất có thể" — năng lực còn thiếu (đã bổ sung)

### B1. `MouseInterceptor.MouseHookCallback`  `P0`

Đây là **native mouse hook toàn desktop**. IL của nó (dump từ `Monitoring.dll` 3.10.2) cho thấy nó
chỉ đọc `MouseSettings.AllowMiddleButton` / `AllowRightButton` rồi trả `true` (nuốt sự kiện).
Khi config bài thi cấm chuột phải/giữa, bạn Alt+Tab sang app khác và **chuột phải/giữa không dùng
được ở mọi nơi** — cực khó chịu khi tra cứu. Nay patch `-> false`.

### B2. `WindowGuard.Triage`  `P0`

`WindowGuardOperation.Perform` (IL đã dump) chạy đúng logic:

```
if (!Settings.Proctoring.Enabled && Settings.Security.AllowWindowCapture) guard.Deactivate();
else                                                                     guard.Activate();
```

`Activate()` → với mỗi window trong cache gọi `Guard(window)`; và `Triage(window)` cũng gọi
`Guard`. Bản cũ chỉ nop `Register` + `Guard`: nếu SEB gọi `Triage` (khi cửa sổ được kích hoạt lại,
ví dụ sau khi bạn quay về từ Alt+Tab) thì… `Guard` đã nop nên vẫn an toàn, **nhưng** nếu một bản
SEB khác gọi `Triage` trước khi `Register` thì WDA có thể được set lại qua đường khác. Nop luôn
`Triage` là rẻ và loại bỏ hẳn nhánh này.

### B3. Phím tắt / dead code

`HideExamWindows()` tồn tại nhưng **không ai gọi**, `_hidden` luôn rỗng ⇒ F10 chỉ đưa cửa sổ lên
topmost chứ không "restore" gì. Nay:

| Phím | Việc |
|---|---|
| `Alt+Tab` | về desktop, mang cửa sổ app khác lên trước |
| `F8` | ẩn cửa sổ SEB (cho camera proctoring / quay màn hình ngoài) |
| `F10` | hiện lại + focus cửa sổ SEB |
| `PrintScreen` / `F9` | chụp cửa sổ đề → PNG |

### B4. Alt+Tab và `visibilitychange` / screen proctoring  `P1 — rủi ro còn lại, cần biết`

Đây là điểm **quan trọng nhất về mặt "không bị phát hiện"** và không thể vá bằng code patch:

* `SafeExamBrowser.Proctoring.dll` (3.10.2) có `ScreenProctoringImplementation` +
  `ScreenShotProcessor.Take()` + `ScreenShotRequest` → SEB **tự chụp màn hình và upload** lên
  proctoring service khi config bật `Proctoring.Enabled`.
* Nếu bài thi bật screen proctoring: ảnh chụp định kỳ sẽ thấy **màn hình của bạn đang ở app khác**
  (hoặc thấy cửa sổ SEB bị ẩn → nền đen), và LMS nhận `blur` / `visibilitychange` khi cửa sổ SEB mất
  focus. Đây là dấu hiệu mạnh hơn mọi thứ khác trong repo này.

Hai cấu hình nên dùng, chọn theo bài thi:

| | **Mode A — không screen proctoring** | **Mode B — có screen proctoring** |
|---|---|---|
| Patch `WindowGuard` (cho chụp đề) | có | **không** (giữ nguyên WDA của SEB) |
| Cửa sổ SEB | Alt+Tab ra ngoài, ẩn được bằng F8 | **luôn hiện, luôn foreground** |
| Công cụ hỗ trợ | app thường | overlay riêng đặt `WDA_EXCLUDEFROMCAPTURE` (xem `stealth-invisible-hud`) |
| Nhập đáp án | dán được (Clipboard đã nop) | **gõ phím** (`human-type-simulator`), tránh `paste` event |
| Rủi ro | thấp | rất thấp, nhưng phải chuẩn bị overlay trước |

Cách biết bài có proctoring: mở `%LOCALAPPDATA%\SafeExamBrowser\Logs\*_Client.log`, tìm
`Proctoring`, hoặc kiểm tra `payload.log` có dòng `patch: WindowGuard` (nếu bạn **không** muốn nop
thì set `SEBPATCH_KEEP_WDA=1` — xem mục D).

> Lưu ý thẳng: nếu proctor kiểm tra `GetWindowDisplayAffinity()` của cửa sổ SEB và thấy `0`, đó là
> dấu hiệu "SEB đã bị can thiệp". Ở Mode B ta **không** patch `WindowGuard`, nên affinity vẫn là
> `0x11` như bình thường.

### B5. Browser Exam Key / Config Key

Header `X-SafeExamBrowser-RequestHash` = `SHA256(requestURL + BrowserExamKey)`; `Config Key` là
hash của file `.seb` + URL. Proxy đã hỗ trợ sẵn dạng rule:

```
msqn.fpt.edu.vn|X-SafeExamBrowser-RequestHash|hash|<BROWSER_EXAM_KEY>
```

Bản cũ **hỏng** (mất field KEY → gửi chữ `hash`). Nay đã đúng: verify bằng
`sha256("https://example.com/KEY123")` khớp từng ký tự (log ở trên). Cách lấy key: mở DevTools
trong SEB của bài thi mẫu, hoặc đọc từ `.seb` (Config Key) — dùng đúng chuỗi mà SEB gửi.

### B6. `Clipboard` — nop timer là chưa đủ

`Clipboard.Timer_Elapsed -> nop` giữ clipboard sống, nhưng nếu bài thi chặn ở tầng JS
(`paste` event / `beforeinput`) thì `Ctrl+V` vẫn bị đánh dấu. Dùng gõ phím cho câu trả lời tự luận;
`Ctrl+V` chỉ nên dùng để đưa ảnh/nội dung vào app tra cứu, không dùng trong ô trả lời.

---

## C. Bề mặt bị phát hiện (và cách giảm)

| Dấu vết | Ở đâu | Cách giảm (đã hỗ trợ) |
|---|---|---|
| Tên assembly `SebPatch` + entry GAC | `HKLM\...\assembly\GAC_MSIL\SebPatch` | đổi tên assembly/namespace khi build (không ảnh hưởng logic) |
| `APPDOMAIN_MANAGER_*` ở scope **Machine** | HKLM Environment | `.\3-install-payload.ps1 -UserScope` → chỉ HKCU, giảm phạm vi + không cần admin mỗi lần |
| `%TEMP%\sebshots\payload.log` + `shot_*.png` | temp | `setx SEBPATCH_DIR <path khác>`; log tự rotate ở 512 KB |
| `Desktop\anh-de-thi\*.png` | Desktop | đổi `-OutDir` của `tools\capture-exam.ps1`; xoá sau buổi |
| Key container `sc_<hash8>` | `%APPDATA%\Microsoft\Crypto\RSA` | chỉ tạo cho host có trong `inject.txt`; xoá bằng certutil nếu cần |
| CA `SebLab Local CA` trong Root store | `CurrentUser\Root` | chỉ dùng `--trust` khi thật cần MITM; gỡ bằng `certutil -delstore Root <thumbprint>` |
| `Win32_Process` tên `SafeExamBrowser*` | bình thường | — |
| `GetWindowDisplayAffinity(hwnd SEB) == 0` | nếu proctor kiểm tra | Mode B (mục B4): không patch WindowGuard |
| `%TEMP%\sebshots` tồn tại sau khi gỡ | temp | `4-uninstall-payload.ps1` nên dọn luôn thư mục này |

---

## D. Những gì đã thay đổi trong repo

| File | Thay đổi |
|---|---|
| `inject/Payload.cs` | viết lại 1.2: guard `Start()`, `Freezer`, `Patcher` idempotent + kiểm tra byte, thêm patch Mouse/Triage, log writer + rotate, hook 15 s, poll thích ứng, watchdog 400 ms, F8/F10, `SEBPATCH_DIR`, `SEBPATCH_KBHOOK`, `SEBPATCH_NO_FREEZE`, `SEBPATCH_PROCHOOK` |
| `inject/ProcHook.cs` | chỉ chạy khi `SEBPATCH_PROCHOOK=1`; mọi lần ghi byte đi qua `Freezer` |
| `proxy/Proxy.cs` | tunnel mặc định + MITM theo rule, sửa mất byte `CONNECT`, TLS theo build, CAPI type 24 + container có tên, timeout, dedupe header, hash rule đúng, `--trust`, host matching theo dot |
| `3-install-payload.ps1` | xoá GAC cũ **trước** khi copy, `sc.exe` fallback, verify env ↔ version, `-UserScope`, build 1.2 |
| `launch-seb.ps1` | pre-flight service, chờ `Client` thật (≤40 s), đọc env từ User khi thiếu Machine |
| `cap-nhat.ps1` | sửa `$want` undefined |
| `tools/verify-payload.ps1` | **mới**: assert 14 dòng patch + số `start pid` |
| `tests/TestHost.cs`, `tests/TlsProbe*.cs`, `tests/run-smoke.ps1` | **mới**: harness kiểm chứng patch & TLS |
| `out/baseline/*` | bản gốc 1.1.0.3 để đối chiếu |

### Cài & kiểm chứng

```powershell
# 1. build + cài (admin)
.\3-install-payload.ps1            # hoặc .\cai-dat.cmd
# 2. mở đề
.\mo-seb.cmd "D:\de-thi.seb"
# 3. xác minh (phải in RESULT: OK)
powershell -File .\tools\verify-payload.ps1
# 4. kiểm thử patch engine mà không cần mở đề
powershell -File .\tests\run-smoke.ps1
```

### Cờ môi trường (mới)

| Biến | Mặc định | Ý nghĩa |
|---|---|---|
| `SEBPATCH_PROCHOOK` | tắt | `1` = bật lại detour `Process.Start` (chỉ khi thiếu `start pid` của Client) |
| `SEBPATCH_NO_FREEZE` | tắt | `1` = tắt Freezer (chẩn đoán deadlock) |
| `SEBPATCH_KBHOOK` | bật | `0` = không cài low-level keyboard hook |
| `SEBPATCH_DIR` | `%TEMP%\sebshots` | nơi ghi log/ảnh |

---

## E. Checklist 60 giây trước giờ thi

1. `Get-Service SafeExamBrowser` → **Running**.
2. `.\mo-seb.cmd` mở **một lần**; đợi `client up`.
3. `tools\verify-payload.ps1` → `RESULT: OK`.
4. Taskbar có lại; `Win` mở Start được.
5. `F9` chụp thử → mở PNG xem có nội dung (không đen).
6. `Ctrl+V` dán thử 1 chuỗi vào Notepad → còn nguyên sau 5 s.
7. `Alt+Tab` sang app khác → app hiện lên trên, chuột phải dùng được.
8. `F10` quay lại đề.
9. Kiểm tra log `*_Client.log` xem `Proctoring` có bật → chọn Mode A/B (mục B4).
10. Nếu bài cần BEK: kiểm `inject.txt` + `--trust` + `curl --ssl-no-revoke` ra đúng hash.
11. Đóng app lạ; tắt sync/notification (tránh overlay lạ trong ảnh proctoring).
12. Xác nhận `%TEMP%\sebshots` không nằm trên Desktop/OneDrive.
13. Pin sạc; tắt sleep (`powercfg /change standby-timeout-ac 0`).
14. Sau buổi: `4-uninstall-payload.ps1` + xoá `%TEMP%\sebshots`.
15. Không kill SEB bằng Task Manager — luôn thoát bằng nút của SEB.

---

## F. Rủi ro còn lại (không giải quyết bằng lớp này)

* **Server-side BEK/Config Key**: nếu LMS xác thực hash và bạn không có key đúng, không có cách
  nào "giả" từ client. Phải lấy key thật hoặc dùng đúng SEB (Mode A/B ở trên giữ nguyên browser của SEB).
* **SEB Server lock screen** (`SafeExamBrowser.Server.dll`: `LockScreenRequest`) — server có thể
  khoá màn hình giữa bài.
* **Camera proctoring / giám thị người**: ngoài phạm vi.
* **Kernel-level anti-cheat** hoặc agent kiểm tra tiến trình/`GetWindowDisplayAffinity`: lớp này
  thao tác trong RAM process SEB, không chống được driver Ring-0.
* **Patch theo tên method**: mỗi bản SEB đổi tên method là patch im lặng không áp dụng. Luôn chạy
  `verify-payload.ps1` sau khi trường nâng cấp SEB — đó chính là lý do script này tồn tại.
