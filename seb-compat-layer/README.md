# SEB Compatibility Layer (Windows)

Lớp tương thích cho **Safe Exam Browser 3.10.x (x64)** trên Windows 10/11. Cài được trên **mọi
máy** — không hard-code đường dẫn, tên người dùng hay phiên bản.

Khi SEB chạy kiosk, nhiều chức năng bị khoá: Alt+Tab, taskbar, clipboard, chụp màn hình, mở ứng
dụng khác. Repo này khôi phục chúng bằng cách nạp một assembly .NET vào tiến trình SEB qua
**GAC + AppDomainManager** rồi vá một số hàm trong RAM — **không sửa file nào của SEB**, nên
chữ ký/toàn vẹn trên đĩa giữ nguyên.

> Thuật ngữ dùng trong repo: *compatibility layer*, *kiosk restore*, *accessibility fix*,
> *capture support*.

---

## Cài trong 1 lệnh

```powershell
.\cai-dat.cmd
```

Script tự: tìm thư mục SEB (registry service → Program Files → quét), build có ký, cài GAC, set
biến môi trường Machine/User, restart service, rồi **tự kiểm tra và rollback** nếu một app .NET
bất kỳ không khởi động được.

Cần: Windows 10 build ≥ 19041, .NET Framework 4.8, SEB 3.10.x đã cài, quyền admin một lần.

Nếu SEB nằm ở đường dẫn lạ: `.\3-install-payload.ps1 -SebDir "D:\...\SafeExamBrowser"`.

---

## Dùng

```powershell
.\mo-seb.cmd                 # mở SEB (tự dựng lại taskbar sau 12s)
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

Tải đúng **commit sha** mới nhất từ GitHub (tránh cache archive), copy source (giữ `build\` và
log), build lại, cài lại, xác minh GAC entry + biến môi trường, in version trước/sau.

Thủ công:

```powershell
git pull
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

---

## Nội dung

| File / thư mục | Việc |
|---|---|
| `3-install-payload.ps1` | Build có ký → GAC → biến môi trường → restart service → tự kiểm tra + rollback |
| `4-uninstall-payload.ps1` | Gỡ sạch (GAC, biến, file sót) |
| `mo-seb.cmd` / `launch-seb.ps1` | Mở SEB đúng đường có payload, dựng lại taskbar |
| `cai-dat.cmd` / `cap-nhat.cmd` | Bấm-đúp cho cài mới / cập nhật |
| `sua-service.cmd` | Kill tiến trình SEB còn sót + `net stop/start` service |
| `bat-taskbar.cmd` | Dựng lại taskbar nếu shell bị giết |
| `sua-loi-env.cmd` | Gỡ biến môi trường khi app .NET không khởi động được |
| `chup-nhanh.cmd` / `chup-de.cmd` | Chụp cửa sổ đề → clipboard / PNG |
| `0-diag.ps1` | Chẩn đoán: phiên bản, cửa sổ, display affinity, biến, log |
| `lib/` | `SebEnv.ps1` (tự tìm SEB) + `SebLab.cs/.ps1` (P/Invoke dùng chung) |
| `inject/` | Payload: `Payload.cs`, `EnvBridge.cs`, `ProcHook.cs` + nhánh injection dự phòng |
| `tools/` | Script đo đạc/kiểm chứng (WDA, capture, hook, IL dump) |
| `proxy/` | Proxy MITM nội bộ (bắt/chèn header HTTPS) — chỉ dùng khi cần |
| `HUONG-DAN-SETUP.md` | Hướng dẫn đầy đủ + checklist cho agent khác |
| `CACH-DUNG.md` | Thẻ tra nhanh hằng ngày |

Kiến trúc, bảng patch và xử lý sự cố: xem [`HUONG-DAN-SETUP.md`](./HUONG-DAN-SETUP.md).
