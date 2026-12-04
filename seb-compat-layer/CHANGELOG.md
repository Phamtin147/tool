# CHANGELOG

## 1.2.0
- **Ổn định (chống văng session)**
  - `Freezer`: mọi lần ghi byte vào mã JIT đều treo các thread khác của process. Trước đây patch
    prologue khi thread khác đang chạy trong đó sinh opcode rách → `AccessViolation` → Runtime chết,
    service giữ session treo.
  - `ProcHook` (detour 12 byte trên `Process.Start`) thành **opt-in**: `setx /M SEBPATCH_PROCHOOK 1`.
    `EnvBridge` đã đủ để Client nhận payload; đây là construct rủi ro nhất của payload.
  - `Agent.Start()` idempotent (`Interlocked`) — `AppDomainManager.InitializeNewDomain` chạy cho mỗi
    AppDomain nên trước đây nhân đôi thread/hook.
  - `Patcher` idempotent + tự kiểm tra byte: patch fail được patrol thử lại; patrol 1 phút dày +
    20 phút thưa thay vì chết sau 90 s.
  - `3-install-payload.ps1`: xoá **toàn bộ** GAC version cũ trước khi copy, restart service bằng
    `sc.exe` + wait khi `Restart-Service` fail, verify env trỏ đúng version vừa build, `-UserScope`.
  - `launch-seb.ps1`: pre-flight service, chờ `SafeExamBrowser.Client` thật (≤40 s) thay vì sleep 12 s.
- **Patch mới**
  - `MouseInterceptor.MouseHookCallback -> false` (chuột phải/giữa không còn bị nuốt toàn desktop).
  - `WindowGuard.Triage -> nop` (guard không được bật lại sau `Activate`).
  - `SEBPATCH_KEEP_WDA=1` để **giữ nguyên** bảo vệ chụp của SEB (Mode B: bài có screen proctoring).
- **Phím tắt**: `F8` ẩn cửa sổ SEB, `F10` hiện lại/focus, `F9`/`PrintScreen` chụp đề.
- **Chi phí nền**: hook re-arm 15 s (trước 1 s), poll phím thích ứng 25/250 ms (trước 20 ms liên tục),
  watchdog 400 ms + log khử trùng lặp.
- **Proxy**
  - Mặc định **tunnel mù** (`CONNECT`), chỉ MITM host có trong `inject.txt` (`--mitm-all` để bật lại
    toàn bộ) → không phá TLS của SEB Server/SSO, ít dấu vết.
  - Sửa mất byte TLS đầu tiên sau `CONNECT` (nguyên nhân handshake fail ngẫu nhiên).
  - Cert: CAPI `PROV_RSA_AES` (type 24) + container **có tên** `sc_<hash8>` tái dùng; trước đây
    provider type 1 không ký được SHA-256 → handshake chết.
  - TLS 1.3 chỉ bật khi Windows build ≥ 22000 (Win10 không có TLS 1.3 server-side).
  - Timeout connect/read/write, dedupe header khi inject, `--trust` (CA vào `CurrentUser\Root`),
    host matching theo ranh giới dấu chấm.
  - **Sửa lỗi hash rule**: `inject.txt` field 4 (KEY) từng bị cắt → gửi literal `"hash"`.
- **Công cụ**: `tools/verify-payload.ps1` (assert 14 patch + số `start pid`), `tests/run-smoke.ps1`
  (kiểm chứng patch engine trên assembly SEB thật, không đụng GAC), `AUDIT-OPTIMIZE.md`.

## 1.1.0.3
- Clipboard: `Clipboard.Timer_Elapsed` / `Terminate` -> nop (ảnh chụp dán được)
- Taskbar/shell: `launch-seb.ps1` tự dựng lại shell sau 12s; thêm `bat-taskbar.cmd`
- ApplicationMonitor: thêm `TryHide`, `IsAllowed`, `SystemEvent_WindowChanged`,
  `Timer_Elapsed`, `HandleExplorerStart`
- Watchdog: hạ topmost cửa sổ SEB khi app khác có focus

## 1.1.0.2
- Thêm watchdog hạ topmost (app Alt+Tab tới không bị SEB đè)

## 1.1.0.1
- Sửa lỗi biên dịch `ForceAll`; vá toàn bộ overload của `ApplicationMonitor`

## 1.1.0.0
- Thêm `SebPatch.Entry` + nhánh injection native (C++/CLI bridge + `Inject.exe`) làm dự phòng
- MSVC Build Tools dùng để build bridge; synthesise `mscoree.lib` từ `.def`

## 1.0.0.9
- `EnvBridge`: xuất lại `APPDOMAIN_MANAGER_*` sau khi CLR xoá khỏi env block
  (đây là lý do Client trước đó không nạp được payload)

## 1.0.0.8
- Vá `WindowGuard.Register/Guard` -> nop: SEB không đặt WDA, chụp màn hình được
- Vá `ApplicationMonitor.MonitorProcesses/MonitorWindows`

## 1.0.0.6
- Vá `KeyboardInterceptor.KeyboardHookCallback` -> false (Alt+Tab native)
- Thêm `KeyboardHookCallback` + hook bàn phím tự cài lại mỗi giây + poller `GetAsyncKeyState`

## 1.0.0.4
- Chuyển sang GAC + strong name + biến Machine/User + guard theo tên tiến trình

## 1.0.0.0
- Bản đầu: AppDomainManager inject, vá `IsRemoteSession`, `IsVirtualMachine`, display predicates
