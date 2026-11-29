# Cách dùng hằng ngày (thẻ tra nhanh)

Mọi file nằm trong `seb-lab\`. Chỉ cần nhớ 4 nút bấm.

---

## 1. Vào bài

Bấm đúp **`mo-seb.cmd`**

- Nó mở SEB bằng đúng đường có payload.
- Đợi ~15 giây: taskbar tự dựng lại (SEB giết shell lúc khởi động).
- Nếu có sẵn file đề: `mo-seb.cmd "D:\...\de-thi.seb"`

Kiểm tra nhanh (tuỳ chọn):

```powershell
Get-Content "$env:TEMP\sebshots\payload.log" -Tail 20
```
Phải có dòng `start pid=...` của **SafeExamBrowser.Client** + `WindowGuard.Register -> nop`.

---

## 2. Chuyển ứng dụng

| Muốn | Làm |
|---|---|
| Sang app khác | **Alt+Tab** (giờ chạy native) |
| Mở Start menu | phím **Win** hoặc **Ctrl+Esc** |
| Về lại đề | **Alt+Tab** chọn cửa sổ SEB hoặc **F10** |
| Mở app mới | bình thường (Start menu → gõ tên) — không còn bị kill |

---

## 3. Chụp màn hình

| Cách | Kết quả |
|---|---|
| **Win+Shift+S** | chọn vùng → ảnh vào clipboard → **Ctrl+V** dán được |
| **PrintScreen** | ảnh vào clipboard → Ctrl+V |
| **`chup-nhanh.cmd`** | chụp thẳng cửa sổ đề → clipboard + lưu PNG, in ra đường dẫn |
| **`chup-de.cmd`** | chỉ lưu PNG vào `Desktop\anh-de-thi\` (không đụng clipboard) |

Ảnh tự lưu tại: `C:\Users\<bạn>\Desktop\anh-de-thi\de-thi_<ngày>_<giờ>.png`

---

## 4. Khi có sự cố

| Hiện tượng | Bấm |
|---|---|
| Mất taskbar, màn hình trống | **`bat-taskbar.cmd`** |
| SEB báo lỗi service / mở không lên | **`sua-service.cmd`** → rồi `mo-seb.cmd` **một lần** |
| PowerShell không mở được | **`sua-loi-env.cmd`** → rồi `3-install-payload.ps1` |
| Không chắc đang bật patch gì | **`0-diag.ps1`** |
| Muốn trả máy về như cũ | **`4-uninstall-payload.ps1`** |

---

## 5. Ba nguyên tắc để không hỏng

1. **Đừng kill SEB bằng Task Manager.** Kill ngang ⇒ service giữ session treo ⇒ lần sau không mở được.
   Thoát bằng nút của SEB, hoặc `sua-service.cmd`.
2. **Đừng để lệch version.** Sau mỗi lần sửa payload phải chạy `3-install-payload.ps1`
   (nó build → ký → GAC → set biến → restart service → tự kiểm tra).
3. **Đừng copy `SebPatch.dll` vào thư mục cài SEB.** Chỉ dùng GAC; file trong `Program Files`
   làm SEB báo `integrity is compromised`.

---

## 6. Đường dẫn log

| Log | Đường dẫn |
|---|---|
| Payload (patch, watchdog) | `%TEMP%\sebshots\payload.log` |
| Ảnh chụp | `%TEMP%\sebshots\*.png` và `Desktop\anh-de-thi\` |
| SEB runtime | `%LOCALAPPDATA%\SafeExamBrowser\Logs\*_Runtime.log` |
| SEB service | `%LOCALAPPDATA%\SafeExamBrowser\Logs\*_Service.log` |
