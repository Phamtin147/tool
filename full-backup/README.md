# Full backup — bộ tool Google One / Ultra (nguyên bản)

Sao lưu **toàn bộ** những gì đã tải về và dùng để nghiên cứu, để sau này không phải tìm lại.
Không sửa gì trong thư mục này — đây là bản gốc làm bằng chứng.

| Mục | Nội dung |
|---|---|
| `ggai.pro.5tb.2028/` | Bộ tool Pro 5TB: `ultra0.py` (2329 dòng), `setup_env.py`, `query_sku.py`, 6 file `.bat` tiếng Việt, `Huong_dan_su_dung.txt`, `README.md`, `ANNOUNCE.md`, `platform-tools/` (adb 37.0.0, fastboot, sqlite3), `MuMu_6.0.2_12QPUiUC.exe`, `ultra0-report/current.json` |
| `ggai.pro.5tb.2028.rar` | Nguyên gói tải về (12.2 MB) — trùng nội dung thư mục trên |
| `Google_AI_Ultra-3-buoc/` | Bộ tool Plan A gốc + các bản vá đã áp: `multiline_ultra.py`, `plan_a_device.py`, `plan_a_envcheck.py`, `plan_a_launcher.py`, `plan_a_menu.py`, `modules/module_910.apk`, `tests/`, `plan_a_gui.py`, `Chay_GUI.bat`, ảnh `checkout-initial.png` (bằng chứng chạy thật) |
| `Google_AI_Ultra_三步法.zip` | Nguyên gói tải về (0.2 MB) |
| `MuMu_6.0.2_12QPUiUC.exe` | Installer MuMu 6.0.2 đi kèm gói (chỉ là **downloader stub** 5.8 MB, Android 6 — quá cũ để cài Google One) |

## Liên hệ với thư mục `google-one-ultra/`

`google-one-ultra/` là bản **đã làm sạch + vá + có tài liệu** để dùng thật.
`full-backup/Google_AI_Ultra-3-buoc/` là bản **nguyên trạng** (kể cả file rác, ảnh chụp, state).

Nếu chỉ muốn dùng: đọc `../google-one-ultra/README.md`.
Nếu muốn đối chiếu xem đã sửa gì: xem `../google-one-ultra/CHANGELOG.md` (có diff từng chỗ).

## Những gì KHÔNG có trong backup

| Thứ | Lý do |
|---|---|
| `frida-server-16.5.9-android-*` (113 MB) | Quá lớn; tải lại bằng `plan_a_envcheck.py --prefetch-frida-server` |
| `MuMu-setup-nxmain` / `MuMuInstaller_gw` (263 MB + 5.5 MB) | Payload quá lớn; tải lại từ mirror chính thức |
| `library.db` của máy tác giả | Chứa dữ liệu Play cá nhân, không nên public |
| `__pycache__/`, `*.pyc` | Rác biên dịch |

## Dấu vết đã có trong backup (dùng làm bằng chứng khi cần)

- `Google_AI_Ultra-3-buoc/checkout-initial.png` — ảnh sheet thanh toán thật: *"Bạn đã đăng ký
  Gmail Professional Add On (Google One) và 30 GB (Google One)"*
- `ggai.pro.5tb.2028/ultra0-report/current.json` — log offer thật: `12months-eft`, `6months-eft`,
  `6months-eft-2`, `6months-eft-ss-2026` đều `micros=0`; `g1.ai.pro` = `5500000000000` (5.5tr)

## Cảnh báo

Đây là tool lợi dụng offer dùng thử của Google Play. Dùng trên tài khoản/thẻ của chính bạn.
Hậu quả thực tế đã gặp: đơn bị Play huỷ ("Đã Bãi Bỏ"), khoản tạm giữ treo trên thẻ 3–7 ngày,
tài khoản bị hạn chế. Chi tiết phân tích: `../google-one-ultra/README.md` §7.
