# SEB Compatibility Layer (Windows)

Khôi phục Alt+Tab, taskbar, clipboard, chụp màn hình và mở app khi **Safe Exam Browser 3.10.x**
chạy kiosk — bằng cách nạp một assembly .NET đã ký vào tiến trình SEB (GAC + `APPDOMAIN_MANAGER_*`)
và vá hàm **trong RAM**. **Không sửa file nào của SEB**, nên SEB không báo `integrity is compromised`.

---

## 1. Yêu cầu

| Cần | Kiểm tra |
|---|---|
| Windows 10 build ≥ 19041 / 11 | `[Environment]::OSVersion.Version` |
| .NET Framework 4.8 (có `csc.exe`) | `Test-Path "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"` |
| **SEB 3.10.x đã cài sẵn** + service `SafeExamBrowser` | `Get-Service SafeExamBrowser` |
| Admin **một lần** (bước cài) | — |

Lớp này **không cài SEB**. Máy trắng phải cài SEB gốc của trường trước (`CaiDatSEB_3.10.x.exe`),
rồi mới cài lớp này.

---

## 2. Cài — 3 bước

```powershell
cd "C:\đường\dẫn\tới\tool\seb-compat-layer"

.\cai-dat.cmd                        # 1) build + cài (UAC -> Yes)
.\mo-seb.cmd "D:\de-thi.seb"         # 2) mở đề (bỏ tham số nếu không có file .seb)
.\kiem-tra.cmd                       # 3) xác minh -> phải in RESULT: OK
```

- `cai-dat.cmd` và `mo-seb.cmd` **đã tự `-ExecutionPolicy Bypass`** → chạy được cả khi PowerShell
  đang chặn script. Gõ `.ps1` trực tiếp thì phải thêm:
  `powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1`
- Script cài tự: dọn GAC cũ → build có ký → GAC → set biến → restart service → **tự kiểm tra và
  rollback** nếu một app .NET bất kỳ không khởi động được.
- SEB ở đường dẫn lạ: `.\3-install-payload.ps1 -SebDir "D:\...\SafeExamBrowser"`
- Không muốn đụng HKLM: `.\3-install-payload.ps1 -UserScope`

**Output đúng** phải có `assembly : SebPatch, Version=1.2.<ngày>.<phút>`, `gac : ...`,
`cold-start test exit code: 0`, `verified : env -> 1.2...`.

---

## 3. Dùng hằng ngày

| Việc | Làm |
|---|---|
| Sang app khác | `Alt+Tab` |
| Start menu | `Win` hoặc `Ctrl+Esc` |
| Ẩn cửa sổ đề | `F8` |
| Về lại đề | `F10` |
| Chụp đề | `F9` / `PrintScreen` · hoặc `chup-nhanh.cmd` (vào clipboard), `chup-de.cmd` (chỉ PNG) |
| Mất taskbar | `bat-taskbar.cmd` |
| SEB báo lỗi service | `sua-service.cmd` → mở lại **một lần** |
| Gỡ sạch | `4-uninstall-payload.ps1` |

Đừng kill SEB bằng Task Manager: service giữ session treo → lần sau
`no connection could be established`.

---

## 4. Cấu hình (biến môi trường)

| Biến | Mặc định | Ý nghĩa |
|---|---|---|
| `SEBPATCH_PROCHOOK` | tắt | `1` = bật detour `Process.Start` (chỉ khi Client không nhận payload) |
| `SEBPATCH_KEEP_WDA` | tắt | `1` = **giữ** bảo vệ chụp của SEB (bài có screen proctoring) |
| `SEBPATCH_DIR` | `%TEMP%\sebshots` | nơi ghi log + ảnh |
| `SEBPATCH_KBHOOK` | bật | `0` = không cài keyboard hook |
| `SEBPATCH_NO_FREEZE` | tắt | `1` = tắt thread-freezer (chẩn đoán) |

```powershell
setx /M SEBPATCH_KEEP_WDA 1     # đổi xong phải mở lại SEB
```

> **Bài có screen proctoring** (SEB tự chụp màn hình gửi giám thị): đặt `SEBPATCH_KEEP_WDA=1`,
> giữ cửa sổ đề luôn hiện, đừng Alt+Tab — dùng overlay riêng `WDA_EXCLUDEFROMCAPTURE` và gõ phím
> thay vì `Ctrl+V`. Chi tiết: [`AUDIT-OPTIMIZE.md`](./AUDIT-OPTIMIZE.md) §B4.

---

## 5. Proxy (chỉ khi cần chèn header / Browser Exam Key)

```powershell
cd proxy
powershell -NoProfile -Command "Add-Type -OutputAssembly .\Proxy.exe -TypeDefinition (Get-Content .\Proxy.cs -Raw) -ReferencedAssemblies System.Net,System.Security"
.\Proxy.exe --trust                 # cài CA vào CurrentUser\Root (một lần)
.\Proxy.exe --port=8877             # mặc định: tunnel; chỉ MITM host có rule
```

`inject.txt`:

```
msqn.fpt.edu.vn|X-SafeExamBrowser-RequestHash|hash|<BROWSER_EXAM_KEY>
```

Host không có rule đi **tunnel nguyên bản** → không phá TLS của SEB Server/SSO.
Cờ khác: `--mitm-all`, `--log=`, `--port=`. Client dùng SChannel (curl/PowerShell) cần
`--ssl-no-revoke`; Chrome/Edge/Brave không cần.

---

## 6. Sự cố nhanh

| Hiện tượng | Xử lý |
|---|---|
| `running scripts is disabled` | dùng file `.cmd`, hoặc thêm `-ExecutionPolicy Bypass` |
| `cold-start test exit code` ≠ 0 | script đã rollback → chạy `sua-loi-env.cmd` rồi cài lại |
| Thiếu `start pid=` của Client | `setx /M SEBPATCH_PROCHOOK 1` → cài lại |
| SEB báo `integrity is compromised` | có file lạ trong thư mục SEB → chỉ dùng GAC, không copy `.dll` vào `Program Files` |
| Ảnh chụp ra đen | `0-diag.ps1` phải báo `affinity=0`; kiểm tra `SEBPATCH_KEEP_WDA` |
| `Ctrl+V` không dán được | log phải có `Clipboard.Timer_Elapsed -> nop` |
| Alt+Tab sang app mà app không hiện | log phải có `TryHide -> false`; thử `F10` rồi `Alt+Tab` lại |

Chẩn đoán tổng: `.\0-diag.ps1` (in version, cửa sổ, affinity, biến, log + kết quả `verify-payload`).

---

## 7. Trong repo

| File | Việc |
|---|---|
| `3-install-payload.ps1` / `4-uninstall-payload.ps1` | cài / gỡ |
| `cai-dat.cmd` · `mo-seb.cmd` · `kiem-tra.cmd` | bấm-đúp: cài · mở đề · kiểm tra |
| `launch-seb.ps1` | pre-flight service + chờ Client + dựng lại taskbar |
| `sua-service.cmd` · `bat-taskbar.cmd` · `sua-loi-env.cmd` | sửa service · dựng taskbar · gỡ biến hỏng |
| `0-diag.ps1` | chẩn đoán |
| `inject/` | `Payload.cs` (patch), `EnvBridge.cs`, `ProcHook.cs` (opt-in) |
| `proxy/` | tunnel + MITM chèn header |
| `tools/verify-payload.ps1` | assert đủ 14 patch + số `start pid` |
| `tests/run-smoke.ps1` | kiểm chứng patch engine trên assembly SEB thật (**không** đụng GAC) |
| [`CACH-DUNG.md`](./CACH-DUNG.md) | thẻ tra nhanh |
| [`HUONG-DAN-SETUP.md`](./HUONG-DAN-SETUP.md) | hướng dẫn đầy đủ + checklist cho agent |
| [`AUDIT-OPTIMIZE.md`](./AUDIT-OPTIMIZE.md) | audit 1.2: nguyên nhân văng session, patch mới, Mode A/B, bề mặt bị phát hiện |
| [`CHANGELOG.md`](./CHANGELOG.md) | lịch sử thay đổi |

Cập nhật về sau: `.\cap-nhat.cmd` (tải đúng commit sha → build → cài → verify).
