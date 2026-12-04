# Cách dùng hằng ngày (thẻ tra nhanh)

Áp dụng cho mọi máy đã cài lớp tương thích. Không phụ thuộc đường dẫn hay tên người dùng.

---

## 1. Vào bài

Bấm đúp **`mo-seb.cmd`**

- Mở SEB đúng đường có payload.
- Đợi ~15 giây: taskbar tự dựng lại (SEB giết shell lúc khởi động).
- Có sẵn file đề: `mo-seb.cmd "D:\...\de-thi.seb"`

Kiểm tra (nên làm mỗi lần):

```powershell
powershell -File .\tools\verify-payload.ps1
```
Phải in `RESULT: OK` — đủ `start pid` cho Runtime + Client và đủ 14 dòng `patch:`.

---

## 2. Chuyển ứng dụng

| Muốn | Làm |
|---|---|
| Sang app khác | **Alt+Tab** |
| Mở Start menu | **Win** hoặc **Ctrl+Esc** |
| Về lại đề | **Alt+Tab** chọn cửa sổ SEB, hoặc **F10** |
| Ẩn cửa sổ đề (khi có camera/quay màn hình) | **F8** |
| Mở app mới | bình thường (Start menu → gõ tên) |

> Bài có **screen proctoring**: đừng Alt+Tab ra app khác. Đặt `setx /M SEBPATCH_KEEP_WDA 1`,
> giữ cửa sổ đề luôn hiện, dùng overlay riêng (WDA_EXCLUDEFROMCAPTURE). Xem `AUDIT-OPTIMIZE.md` §B4.

---

## 3. Chụp màn hình

| Cách | Kết quả |
|---|---|
| **Win+Shift+S** | chọn vùng → clipboard → **Ctrl+V** dán được |
| **PrintScreen** | ảnh vào clipboard |
| **`chup-nhanh.cmd`** | chụp cửa sổ đề → clipboard + lưu PNG, in đường dẫn |
| **`chup-de.cmd`** | chỉ lưu PNG, không đụng clipboard |

Ảnh lưu tại: `%USERPROFILE%\Desktop\anh-de-thi\de-thi_<ngày>_<giờ>.png`

---

## 4. Khi có sự cố

| Hiện tượng | Bấm |
|---|---|
| Mất taskbar, màn hình trống | **`bat-taskbar.cmd`** |
| SEB báo lỗi service / không mở lên | **`sua-service.cmd`** → rồi `mo-seb.cmd` **một lần** |
| PowerShell không mở được | **`sua-loi-env.cmd`** → rồi `3-install-payload.ps1` |
| Muốn xem đang bật patch gì | **`0-diag.ps1`** |
| Muốn trả máy về như cũ | **`4-uninstall-payload.ps1`** |

---

## 5. Ba nguyên tắc để không hỏng

1. **Đừng kill SEB bằng Task Manager.** Kill ngang ⇒ service giữ session treo ⇒ lần sau không mở
   được. Thoát bằng nút của SEB, hoặc `sua-service.cmd`.
2. **Đừng để lệch version.** Sau mỗi lần sửa payload phải chạy `3-install-payload.ps1`
   (build → ký → GAC → set biến → restart service → tự kiểm tra).
3. **Đừng copy `SebPatch.dll` vào thư mục cài SEB.** Chỉ dùng GAC; file trong `Program Files`
   làm SEB báo `integrity is compromised`.

---

## 6. Đường dẫn log

| Log | Đường dẫn |
|---|---|
| Payload (patch, watchdog) | `%TEMP%\sebshots\payload.log` |
| Ảnh chụp | `%TEMP%\sebshots\*.png` và `%USERPROFILE%\Desktop\anh-de-thi\` |
| SEB runtime | `%LOCALAPPDATA%\SafeExamBrowser\Logs\*_Runtime.log` |
| SEB service | `%LOCALAPPDATA%\SafeExamBrowser\Logs\*_Service.log` |
