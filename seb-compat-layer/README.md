# SEB Compatibility Layer (Windows)

Lớp tương thích cho **Safe Exam Browser 3.10.2 (x64)** trên Windows 10/11.

Khi SEB chạy ở chế độ kiosk, nhiều chức năng của máy bị khoá: Alt+Tab, taskbar, clipboard,
chụp màn hình, mở ứng dụng khác. Repo này khôi phục lại các chức năng đó bằng cách nạp một
assembly quản lý vào tiến trình SEB **qua GAC + AppDomainManager** và vá một số hàm .NET ngay
trong RAM — **không sửa bất kỳ file nào của SEB**, nên toàn vẹn/chữ ký trên đĩa giữ nguyên.

> Thuật ngữ dùng trong repo: *compatibility layer*, *kiosk restore*, *accessibility fix*,
> *capture support*.

---

## Nội dung

| File / thư mục | Việc |
|---|---|
| `3-install-payload.ps1` | Build có ký → cài GAC → set biến môi trường → restart service → tự kiểm tra + rollback |
| `4-uninstall-payload.ps1` | Gỡ sạch (GAC, biến, file sót) |
| `mo-seb.cmd` / `launch-seb.ps1` | Mở SEB đúng đường có payload, dựng lại taskbar sau 12s |
| `cai-dat.cmd` | Wrapper bấm-đúp cho bước cài |
| `sua-service.cmd` | Kill tiến trình SEB còn sót + `net stop/start` service (admin) |
| `bat-taskbar.cmd` | Dựng lại taskbar nếu shell bị giết |
| `sua-loi-env.cmd` | Gỡ biến môi trường khi app .NET không khởi động được |
| `chup-nhanh.cmd` | Chụp cửa sổ đề → clipboard + lưu PNG |
| `chup-de.cmd` | Chỉ lưu PNG |
| `0-diag.ps1` | Chẩn đoán: cửa sổ, display affinity, biến, log |
| `inject/` | Source payload (`Payload.cs`, `EnvBridge.cs`, `ProcHook.cs`) + nhánh injection dự phòng (C++/CLI + injector) |
| `lib/` | P/Invoke dùng chung (`SebLab.cs`, `SebLab.ps1`) |
| `tools/` | Script đo đạc/kiểm chứng (WDA, capture, hook, IL dump) |
| `proxy/` | Proxy MITM nội bộ (bắt/chèn header HTTPS) — chỉ dùng khi cần |
| `HUONG-DAN-SETUP.md` | Hướng dẫn cài đặt đầy đủ + checklist cho agent khác |
| `CACH-DUNG.md` | Thẻ tra nhanh cách dùng hằng ngày |

---

## Cài trong 1 lệnh

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

hoặc bấm đúp `cai-dat.cmd` (tự xin quyền admin).

Kết quả đúng:

```
assembly : SebPatch, Version=x.y.z, PublicKeyToken=c5147eb309f58f16
gac      : C:\Windows\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_x.y.z__c5147eb309f58f16
service restarted
cold-start test exit code: 0
```

Script **tự rollback** nếu sau khi cài một app .NET bất kỳ không khởi động được.

---

## Dùng

```powershell
.\mo-seb.cmd                 # mở SEB (dọn taskbar sau 12s)
.\mo-seb.cmd "D:\de-thi.seb" # mở kèm file cấu hình
```

Trong bài: `Alt+Tab` chuyển app · `Win` / `Ctrl+Esc` mở Start · `Win+Shift+S` chụp vùng →
`Ctrl+V` dán · `F10` quay lại SEB · `chup-nhanh.cmd` chụp thẳng vào clipboard.

Xác minh payload đã vào **cả Runtime và Client**:

```powershell
Get-Content "$env:TEMP\sebshots\payload.log" -Tail 25
```
Cần ≥ 2 dòng `start pid=...` + `envbridge: re-exported APPDOMAIN_MANAGER_ASM` +
`WindowGuard.Register -> nop` + `Clipboard.Timer_Elapsed -> nop`.

---

## Cập nhật về sau

```powershell
.\cap-nhat.cmd
```
Script tải bản mới nhất từ GitHub, chép đè phần source (giữ `build\` và log), build lại,
cài lại và in version trước/sau. Nếu cài lỗi, nó dừng và giữ nguyên bản đang chạy.

Cập nhật thủ công:

```powershell
git pull
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

Chi tiết kiến trúc, bảng patch và xử lý sự cố: xem [`HUONG-DAN-SETUP.md`](./HUONG-DAN-SETUP.md).
