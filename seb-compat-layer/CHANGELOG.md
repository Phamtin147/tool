# CHANGELOG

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
