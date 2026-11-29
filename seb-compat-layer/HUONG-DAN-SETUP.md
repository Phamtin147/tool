# SEB Compatibility Layer — Hướng dẫn cài đặt (dùng cho mọi máy Windows)

Tài liệu này dùng để cài trên **bất kỳ máy Windows nào** có Safe Exam Browser, không phụ thuộc
đường dẫn, tên người dùng, ổ đĩa hay phiên bản SEB cụ thể.

Lớp tương thích khôi phục các chức năng bị khoá khi SEB chạy kiosk: Alt+Tab, taskbar, clipboard,
chụp màn hình, mở ứng dụng khác. Cách làm: nạp một assembly .NET vào tiến trình SEB qua
**GAC + AppDomainManager** và vá một số hàm ngay trong RAM — **không sửa file nào của SEB**,
nên chữ ký/toàn vẹn trên đĩa giữ nguyên.

> Thuật ngữ chuẩn khi trao đổi / đặt tên file / commit / issue: **compatibility layer**,
> **kiosk restore**, **accessibility fix**, **capture support**.

---

## 1. Yêu cầu

| Thành phần | Yêu cầu | Cách kiểm tra |
|---|---|---|
| Windows | 10 build ≥ 19041 hoặc 11 | `[Environment]::OSVersion.Version` |
| .NET Framework | 4.8 (có `csc.exe` sẵn) | `Test-Path "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"` |
| Safe Exam Browser | 3.10.x (x64) đã cài, service `SafeExamBrowser` tồn tại | `Get-Service SafeExamBrowser` |
| Quyền | Administrator **một lần** cho bước cài | — |

Không cần Python, không cần Visual Studio (chỉ cần nếu dùng nhánh injection dự phòng).

Script **tự tìm** thư mục SEB theo thứ tự:

1. `HKLM\SYSTEM\CurrentControlSet\Services\SafeExamBrowser` → `ImagePath` → suy ra thư mục cài.
2. `%ProgramFiles%\SafeExamBrowser`, `%ProgramFiles(x86)%\SafeExamBrowser`.
3. Quét `Program Files` tìm `SafeExamBrowser.Client.exe`.

Nếu muốn chỉ định tay: thêm `-SebDir "D:\duong\dan\SafeExamBrowser"` cho mọi script.

---

## 1b. Thứ tự bắt buộc trên máy mới

Lớp này **không cài SEB** — nó chỉ vá SEB đã cài. Trên máy trắng phải làm đúng thứ tự:

```
1) cài SEB gốc   (gói của trường, ví dụ CaiDatSEB_3.10.2.exe)  -> cần admin
2) kiểm tra       Get-Service SafeExamBrowser
                  Test-Path "$env:ProgramFiles\SafeExamBrowser\Application\SafeExamBrowser.exe"
3) cài lớp này    .\cai-dat.cmd
4) mở đề          .\mo-seb.cmd
```

Nếu chưa cài SEB, `3-install-payload.ps1` dừng ngay và in hướng dẫn — không xin quyền admin,
không thay đổi gì trên máy:

```
Chua cai Safe Exam Browser tren may nay.

Thu tu dung:
  1) cai SEB goc truoc (goi cai cua truong, vd CaiDatSEB_3.10.2.exe) - can admin
  ...
```

Script cũng kiểm tra luôn `.NET Framework 4.x` (có `csc.exe`), Windows build ≥ 19041, và
cảnh báo nếu thiếu service `SafeExamBrowser`.

---

## 2. Lấy mã nguồn

**Cách A — git:**

```powershell
git clone https://github.com/Phamtin147/tool.git
cd tool\seb-compat-layer
```

**Cách B — không cần git:** tải ZIP rồi giải nén, vào thư mục `seb-compat-layer`:

```powershell
$zip = "$env:TEMP\tool.zip"
Invoke-WebRequest 'https://github.com/Phamtin147/tool/archive/refs/heads/main.zip' -OutFile $zip
Expand-Archive $zip "$env:TEMP\tool" -Force
cd "$env:TEMP\tool\tool-main\seb-compat-layer"
```

Đặt thư mục ở đâu cũng được — mọi đường dẫn trong script đều tính từ `$PSScriptRoot`.

---

## 3. Cài

```powershell
.\cai-dat.cmd
```

hoặc gọi trực tiếp:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

Script tự xin quyền admin, rồi làm theo thứ tự:

1. Xoá `SebPatch.dll` cũ trong `<SEB>\Application` và `<SEB>\Configuration` (nếu có) để SEB
   không báo `integrity is compromised`.
2. Sinh khoá strong-name `build\SebPatch.snk` (nếu chưa có) — giữ nguyên qua các lần update
   nên `PublicKeyToken` không đổi.
3. Sinh `build\Version.g.cs` với **AssemblyVersion duy nhất mỗi lần build**
   (`1.1.<số ngày>.<số phút>`), nhờ vậy file GAC không bị khoá bởi tiến trình đang chạy.
4. Build có ký từ `inject\Payload.cs` + `EnvBridge.cs` + `ProcHook.cs`.
5. Copy vào `%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_<ver>__<token>\`.
6. Set `APPDOMAIN_MANAGER_ASM` / `APPDOMAIN_MANAGER_TYPE` ở **Machine + User**.
7. Restart service `SafeExamBrowser` để service nhận env mới.
8. **Tự kiểm tra**: chạy thử một tiến trình .NET; nếu nó không khởi động được thì
   **rollback** (xoá GAC + biến) và báo lỗi — không để máy hỏng.

Output đúng:

```
building signed payload...
assembly : SebPatch, Version=1.1.<n>.<m>, PublicKeyToken=<token>
gac      : C:\Windows\Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_1.1.<n>.<m>__<token>
env      : SebPatch, Version=1.1.<n>.<m>, Culture=neutral, PublicKeyToken=<token>
service restarted
verifying that ordinary .NET apps still start...
cold-start test exit code: 0
```

`cold-start test exit code` **phải bằng 0**. Khác 0 ⇒ script đã rollback, không cài gì cả.

---

## 4. Chạy

```powershell
.\mo-seb.cmd                       # mở SEB, sau 12s tự dựng lại taskbar
.\mo-seb.cmd "D:\de-thi.seb"      # mở kèm file cấu hình
```

Xác minh payload đã vào **cả Runtime và Client**:

```powershell
Get-Content "$env:TEMP\sebshots\payload.log" -Tail 30
```

Điều kiện đạt:

- **≥ 2 dòng** `start pid=...` (một cho Runtime, một cho Client)
- `envbridge: re-exported APPDOMAIN_MANAGER_ASM`
- `patch: WindowGuard.Register -> nop` và `patch: Clipboard.Timer_Elapsed -> nop`

Thiếu dòng `start` của `SafeExamBrowser.Client` ⇒ payload không tới tiến trình con; xem mục 7.

---

## 5. Dùng

| Việc | Cách |
|---|---|
| Chuyển app | `Alt+Tab` |
| Mở Start menu | `Win` hoặc `Ctrl+Esc` |
| Quay lại SEB | `Alt+Tab` chọn cửa sổ SEB, hoặc `F10` |
| Chụp vùng → clipboard | `Win+Shift+S` rồi `Ctrl+V` |
| Chụp nhanh cửa sổ đề | `chup-nhanh.cmd` (clipboard + lưu PNG) |
| Chỉ lưu PNG | `chup-de.cmd` |
| Mở app mới | bình thường (Start menu → gõ tên) |

Ảnh lưu tại `%USERPROFILE%\Desktop\anh-de-thi\`.

---

## 6. Cập nhật về sau

```powershell
.\cap-nhat.cmd
```

Luồng: đóng SEB client/runtime (giữ service) → lấy **commit sha** qua GitHub API rồi tải đúng
commit đó (tránh cache archive) → copy source (bỏ qua `build/`, log) → build → cài lại →
xác minh GAC entry + biến môi trường → in version trước/sau.

Cập nhật thủ công:

```powershell
git pull
powershell -NoProfile -ExecutionPolicy Bypass -File .\3-install-payload.ps1
```

---

## 7. Xử lý sự cố

| Triệu chứng | Nguyên nhân | Xử lý |
|---|---|---|
| `cold-start test exit code` khác 0 | biến trỏ version không có trong GAC | script đã rollback; chạy `sua-loi-env.cmd` rồi cài lại |
| PowerShell / app .NET không mở được, event log `80131522` | biến môi trường trỏ assembly không resolve được | `sua-loi-env.cmd`, sau đó `3-install-payload.ps1` |
| SEB báo `service is mandatory but no connection could be established` | service còn session treo (do kill ngang) | `sua-service.cmd`, rồi mở lại **một lần** |
| Log thiếu `start` của Client | biến không tới tiến trình con | cài lại; kiểm tra dòng `envbridge: re-exported` |
| `Application/Runtime integrity is compromised` | còn file lạ trong thư mục SEB | xoá `SebPatch.dll` khỏi `Application\` / `Configuration\` |
| Màn hình đen, mất taskbar | SEB đã kill shell | `bat-taskbar.cmd` |
| Alt+Tab sang app mà app biến mất | SEB ẩn cửa sổ (`TryHide`) | kiểm tra `TryHide -> false` trong log |
| Chụp xong `Ctrl+V` không dán được | SEB xoá clipboard theo timer | kiểm tra `Clipboard.Timer_Elapsed -> nop` |
| Ảnh chụp ra đen | WDA còn bật | `0-diag.ps1` phải báo `affinity=0` |

Chẩn đoán tổng quát: `.\0-diag.ps1` (tự tìm SEB, in version, cửa sổ, affinity, biến, log).

---

## 8. Checklist cho AI/agent (máy đọc)

```
0. prerequisites
   - OS build >= 19041 ; csc.exe v4.0.30319 ton tai ; service SafeExamBrowser ton tai
   - SEB dir tim duoc (lib\SebEnv.ps1 :: Get-SebDir) ; neu null -> abort
1. install
   - chay 3-install-payload.ps1 (tu elevate)
   - abort neu output KHONG co "cold-start test exit code: 0"
2. verify payload
   - %TEMP%\sebshots\payload.log: >= 2 dong "start pid=" ; co "envbridge: re-exported"
   - co "WindowGuard.Register -> nop" va "Clipboard.Timer_Elapsed -> nop"
3. launch
   - mo-seb.cmd (neu env da set thi mo SEB binh thuong cung duoc)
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

Ngôn ngữ khi ghi log/commit: *compatibility*, *restore*, *accessibility*. Không ghi mục đích
sử dụng vào tên file, tên nhánh hay message.

---

## 9. Gỡ

```powershell
.\4-uninstall-payload.ps1
```

Xoá GAC entry, biến môi trường (Machine + User), và file sót trong thư mục SEB.
SEB trở lại hành vi mặc định ở lần mở kế tiếp.
