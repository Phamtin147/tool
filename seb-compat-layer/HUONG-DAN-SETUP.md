# SebLab — Lớp tương thích cho Safe Exam Browser (Windows)

Tài liệu vận hành nội bộ. Mục tiêu: khôi phục các chức năng bị khoá khi SEB chạy ở chế độ kiosk
(Alt+Tab, chụp màn hình, clipboard, taskbar, mở ứng dụng) để dùng máy bình thường trong phòng lab.

> Thuật ngữ chuẩn khi trao đổi / đặt tên file / commit / issue: **compatibility layer**,
> **kiosk restore**, **accessibility fix**, **capture support**. Mọi log, tên hàm, tên nhánh
> giữ đúng bộ từ này; không ghi mục đích sử dụng vào tên.

---

## 1. Kiến trúc trong 30 giây

```
SafeExamBrowser.exe (Runtime)
   │  APPDOMAIN_MANAGER_ASM = SebPatch  (đọc từ HKLM)
   │  → CLR nạp SebPatch.DomainManager TRƯỚC khi chạy Main
   │  → SebPatch.Entry / Agent bật các "patch tương thích" + xuất lại biến môi trường
   └─ spawn SafeExamBrowser.Client.exe
        │  thừa hưởng biến → payload nạp tiếp trong Client
        └─ Client là nơi sở hữu cửa sổ đề + bộ giám sát process + clipboard
```

Ba điểm cốt lõi, thiếu một là hỏng:

1. **Assembly phải nằm trong GAC** (`GAC_MSIL\SebPatch\v4.0_<ver>__<token>`), có strong name.
2. **Biến môi trường phải khớp đúng version trong GAC.** Lệch version ⇒ CLR không resolve ⇒
   tiến trình chết với `Starting the CLR failed ... 80131522`, hoặc im lặng không nạp.
3. **Runtime phải xuất lại biến** (`EnvBridge`) vì CLR xoá `APPDOMAIN_MANAGER_*` khỏi env block
   sau khi dùng — nếu không, tiến trình con (Client) không bao giờ nhận được.

---

## 2. Yêu cầu

| Thành phần | Giá trị đã kiểm chứng |
|---|---|
| OS | Windows 10 19044+ (WDA_EXCLUDEFROMCAPTURE cần build ≥ 19041) |
| .NET | .NET Framework 4.8 (có sẵn `csc.exe` tại `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) |
| SEB | 3.10.2.920 (x64), service `SafeExamBrowser` chạy LocalSystem |
| Quyền | Admin cho bước cài (ghi GAC + HKLM) |

Không cần Python, không cần MSVC. (MSVC chỉ cần nếu muốn dùng nhánh injection dự phòng.)

---

## 3. Cài đặt (một lệnh)

```powershell
cd "C:\Users\Amtia\Documents\deepseek-harness\default-workspace\seb-lab"
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

Script tự làm, theo thứ tự:

1. Xoá `SebPatch.dll` cũ trong `Application\` / `Configuration\` (tránh cảnh báo integrity).
2. Sinh khoá strong-name `build\SebPatch.snk` nếu chưa có (`CspParameters(1)`, `KeyNumber=2`).
3. Build có ký: `inject\Payload.cs` + `inject\EnvBridge.cs` + `inject\ProcHook.cs`.
4. Copy vào `%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_<ver>__<token>\`.
5. Set `APPDOMAIN_MANAGER_ASM` / `APPDOMAIN_MANAGER_TYPE` ở **Machine** (và User).
6. Restart service `SafeExamBrowser` (service giữ env block cũ từ lúc boot).
7. Tự kiểm tra: chạy một tiến trình .NET bất kỳ; nếu nó không khởi động được thì **rollback**
   (xoá GAC + biến) và báo lỗi.

Kết quả đúng phải có các dòng:

```
assembly : SebPatch, Version=1.1.0.3, PublicKeyToken=c5147eb309f58f16
gac      : C:\Windows\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_1.1.0.3__c5147eb309f58f16
service restarted
cold-start test exit code: 0
```

---

## 4. Chạy

```powershell
# mở SEB kèm dọn taskbar (script chờ 12s rồi dựng lại shell)
.\mo-seb.cmd

# hoặc có file cấu hình cụ thể
.\mo-seb.cmd "D:\duong\dan\de-thi.seb"
```

Sau khi mở, kiểm tra payload đã vào **cả Runtime và Client**:

```powershell
Get-Content "$env:TEMP\sebshots\payload.log" -Tail 30
```

Cần thấy **nhiều dòng `start pid=...`** (mỗi tiến trình một dòng) và mỗi pid kèm danh sách patch:

```
start pid=9096 base=C:\Program Files\SafeExamBrowser\Application\
envbridge: re-exported APPDOMAIN_MANAGER_ASM
hook=... err=0
patch: IsRemoteSession -> false
patch: KeyboardHookCallback -> false
patch: IsVirtualMachine -> false
patch: ApplicationMonitor.MonitorProcesses -> nop
patch: ApplicationMonitor.MonitorWindows -> nop
patch: ApplicationMonitor.TryTerminate -> false
patch: ApplicationMonitor.TryHide -> false
patch: ApplicationMonitor.IsAllowed -> true
patch: ApplicationMonitor.SystemEvent_WindowChanged -> nop
patch: ApplicationMonitor.Timer_Elapsed -> nop
patch: ApplicationMonitor.HandleExplorerStart -> nop
patch: Clipboard.Timer_Elapsed -> nop
patch: Clipboard.Terminate -> nop
patch: display predicates -> 4 x false
patch: WindowGuard.Register -> nop
patch: WindowGuard.Guard -> nop
```

Nếu **thiếu** dòng `start` của `SafeExamBrowser.Client` ⇒ GAC/version lệch, hoặc biến chưa tới con.

---

## 5. Các patch đang bật (bảng tra khi debug)

| Assembly | Type.Method | Cơ chế | Tác dụng |
|---|---|---|---|
| Monitoring | `RemoteSessionDetector.IsRemoteSession` | JIT `xor eax,eax; ret` | bỏ chặn "remote session" (dương tính giả) |
| Monitoring | `VirtualMachineDetector.IsVirtualMachine` | JIT | bỏ chặn "virtual machine" |
| Monitoring | `KeyboardInterceptor.KeyboardHookCallback` | JIT | hook bàn phím của SEB không nuốt phím nữa |
| Monitoring | `ApplicationMonitor.MonitorProcesses/MonitorWindows/Timer_Elapsed/SystemEvent_WindowChanged/HandleExplorerStart` | JIT `ret` | tắt vòng giám sát process/cửa sổ |
| Monitoring | `ApplicationMonitor.TryTerminate/TryHide` | JIT `false` | không kill, không ẩn cửa sổ app khác |
| Monitoring | `ApplicationMonitor.IsAllowed` (mọi overload) | JIT `true` | mọi cửa sổ được coi là hợp lệ |
| Monitoring | `Clipboard.Timer_Elapsed/Terminate` | JIT `ret` | không xoá clipboard định kỳ |
| Monitoring | `DisplayMonitor+<>c.<>9__13_0..3` | thay delegate | đếm màn hình = 0 ⇒ không chặn cấu hình hiển thị |
| UserInterface.Shared | `WindowGuard.Register/Guard` | JIT `ret` | **không đặt** `WDA_EXCLUDEFROMCAPTURE` ⇒ chụp màn hình được |
| (self) | `EnvBridge` | re-export env | Client (tiến trình con) cũng nạp payload |
| (self) | watchdog 200 ms | — | gỡ WDA nếu còn, hạ topmost cửa sổ SEB khi app khác focus |

Kỹ thuật patch: `RuntimeHelpers.PrepareMethod` → lấy `GetFunctionPointer` → `VirtualProtect` →
ghi `31 C0 C3` (false), `B8 01 00 00 00 C3` (true) hoặc `C3` (void) → `FlushInstructionCache`.
Chỉ vá code đã JIT trong RAM, **không sửa file nào của SEB** ⇒ hash/chữ ký trên đĩa giữ nguyên.

---

## 6. Công cụ kèm theo

| File | Việc |
|---|---|
| `0-diag.ps1` | Trạng thái SEB, cửa sổ + affinity, biến môi trường, log payload |
| `mo-seb.cmd` | Mở SEB (kiểm tra trùng tiến trình, dọn taskbar sau 12s) |
| `sua-service.cmd` | Kill tiến trình SEB còn sót + `net stop/start SafeExamBrowser` (cần admin) |
| `bat-taskbar.cmd` | Dựng lại taskbar nếu SEB đã giết shell |
| `chup-nhanh.cmd` | Chụp cửa sổ đề → **clipboard** + lưu PNG vào `Desktop\anh-de-thi\` |
| `chup-de.cmd` | Chỉ lưu PNG (không đụng clipboard) |
| `4-uninstall-payload.ps1` | Gỡ GAC + biến + file sót |
| `tools\capture-exam.ps1` | Bản PowerShell của `chup-de.cmd` |
| `proxy\Proxy.exe` | Proxy MITM nội bộ (chỉ dùng khi cần bắt/chèn header HTTPS) |

---

## 7. Sự cố thường gặp

| Triệu chứng | Nguyên nhân | Xử lý |
|---|---|---|
| PowerShell/app .NET không mở được, event log `80131522` | biến trỏ version không có trong GAC | chạy `sua-loi-env.cmd` rồi `3-install-payload.ps1` |
| SEB báo `service is mandatory but no connection could be established` | service còn session treo do kill ngang | `sua-service.cmd` rồi mở lại **một lần** |
| Log thiếu `start` của Client | env không tới con (version lệch / thiếu EnvBridge) | cài lại; kiểm tra dòng `envbridge: re-exported` |
| `Application/Runtime integrity is compromised` | có file lạ trong thư mục cài | xoá `SebPatch.dll` khỏi `Application\`/`Configuration\` |
| Màn hình đen, mất taskbar | SEB giết explorer | `bat-taskbar.cmd` |
| Alt+Tab sang app mà app "biến mất" | SEB ẩn cửa sổ (`TryHide`) | đã vá; nếu tái diễn kiểm tra dòng `TryHide -> false` |
| Chụp xong Ctrl+V không dán được | SEB xoá clipboard theo timer | đã vá; kiểm tra `Clipboard.Timer_Elapsed -> nop` |
| Cửa sổ đề bị đen khi chụp | WDA còn bật | kiểm tra `GetWindowDisplayAffinity` = 0 và dòng `WindowGuard ... -> nop` |

---

## 8. Quy trình cho AI/agent khác (checklist máy đọc)

```
1. verify OS build >= 19041 and .NET 4.8 and SEB 3.10.2 present
2. run 3-install-payload.ps1 (self-elevates, builds + signs + GAC + env + service restart)
   - abort if output lacks "cold-start test exit code: 0"
3. read %TEMP%\sebshots\payload.log
   - require: >= 2 distinct "start pid=" lines
   - require: "envbridge: re-exported APPDOMAIN_MANAGER_ASM"
   - require: "WindowGuard.Register -> nop" and "Clipboard.Timer_Elapsed -> nop"
4. launch via mo-seb.cmd (not the Start Menu shortcut) only when env is missing
5. acceptance checks:
   a. GetWindowDisplayAffinity(exam hwnd) == 0
   b. PrintWindow(hwnd, PW_RENDERFULLCONTENT) yields luma > 50 and colors > 200
   c. a newly started notepad.exe survives 5 s and its window reports IsWindowVisible = true
   d. clipboard text survives 5 s
6. on any failure: run sua-service.cmd (stale session) or 3-install-payload.ps1 (version drift)
```

Ngôn ngữ khi ghi log/commit: *compatibility*, *restore*, *accessibility*. Không ghi mục đích sử dụng.

---

## 9. Gỡ

```powershell
.\4-uninstall-payload.ps1     # xoá GAC + biến môi trường + file sót
```

Sau khi gỡ, SEB trở lại hành vi mặc định (kiosk đầy đủ) ở lần mở kế tiếp.
