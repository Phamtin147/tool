# EZVIZ Studio V2.5.1 Mod — Full Standalone Package

Gói cài đặt độc lập (full offline) cho **EZVIZ Studio V2.5.1 (Windows)** kèm module mở rộng C++ 32-bit (`winmm.dll`) tích hợp trực tiếp vào ứng dụng, không chỉnh sửa bất kỳ byte nào của file `.exe`/`.dll` gốc.

---

## Tính năng chính của bản Mod

1. **Mở khóa kéo giãn (Resize) & Phóng to (Maximize) các cửa sổ Modal (Qt 4.8.5):**
   - Khắc phục triệt để tình trạng các cửa sổ `Remote Configuration`, `Download`, `CDeviceMgrFm` bị khóa cứng kích thước (`800×600`, `620×481`) và bị cắt mất chữ hàng loạt trên màn hình 2K/4K chạy Windows DPI Scaling (`125%` / `150%`), **mà vẫn giữ nguyên độ nét gốc cho luồng xem live camera** (không ép DPI blurry scaling).
   - Tự động mở rộng kích thước mặc định hợp lý ngay khi mở (`Remote Configuration ~1260×860`, `Download ~1120×660`), giãn thanh cây thư mục bên trái (`230–420px`) và tự chia lại độ rộng 6 cột bảng `Download` (`Index`, `File Name`, `Size`, `Start Time`, `End Time`, `Status`) cho phép kéo thả cột tự do.
   - Bật viền kéo 4 cạnh (`WS_THICKFRAME`), nút phóng to (`WS_MAXIMIZEBOX`) và góc kéo `QSizeGrip`.
   - Tinh chỉnh [ABRemConfig.qss](./mod/ABRemConfig.qss) (nới `ABConfig--CLabel` từ `150px` lên `280px`, tăng chiều cao item cây `20px -> 28px` và tiêu đề bảng `26px -> 32px`).

2. **Tự động sửa lỗi mất tiếng & xếp tên theo đúng giờ quay ngay khi tải xong trong app:**
   - Hook trực tiếp vào luồng tải của `ShowRemConfig.dll` (`NET_DVR_GetFileByName`, `NET_DVR_GetDownloadPos`, `NET_DVR_StopGetFile`).
   - **Fix lỗi mất tiếng kênh `ch02` (camera 2 ống kính như EZVIZ H9c):** Firmware camera cắt phân đoạn bị dư 1 gói âm thanh mồ côi `00 00 01 C0` (~268–324 byte) đứng trước header `MPEG-PS (00 00 01 BA)` và bảng `PSM (00 00 01 BC)`, khiến MPC-HC / VLC / PotPlayer nhận nhầm thành `mp2 (0 channels)` và tắt tiếng. Module tự động cắt bỏ đúng đoạn byte dư ở đầu file (lossless, không nén lại) để khôi phục hoàn toàn âm thanh `AAC-LC 16 kHz mono`.
   - **Tự động đổi tên & sắp xếp theo thời gian ghi hình thật:** Đọc trực tiếp mốc giờ nhúng trong header `Hikvision PSM (48 4B 01 00)` + thời lượng theo đồng hồ phần cứng `SCR 90 kHz` (không phụ thuộc thứ tự slot vòng lặp thẻ nhớ hay thời gian tải), tự đổi tên thành:
     `YYYY-MM-DD_HHhMMmSSs-HHhMMmSSs_<tên_gốc>.mp4`
     và cập nhật luôn `Date Created` / `Date Modified` về đúng giờ bắt đầu quay.

3. **Công cụ rời xử lý thư mục video đã tải trước đó (`video-tools/`):**
   - Kéo-thả bất kỳ thư mục (hoặc file `.mp4` lẻ) nào vào [`video-tools/FIX_VA_XEP_VIDEO.bat`](./video-tools/FIX_VA_XEP_VIDEO.bat) để sửa mất tiếng và đánh số `01_..NN_` hàng loạt cho các clip cũ.

---

## Cấu trúc thư mục

```text
ezviz-studio-mod/
├── INSTALL_EZVIZ_MOD.bat               # Chạy 1-click: tự cài EZVIZ V2.5.1 (nếu chưa có) + gắn mod
├── UNINSTALL_MOD.bat                   # Gỡ bản mod, khôi phục EZVIZ Studio về nguyên bản 100%
├── setup/
│   └── EzvizStudio_Setup_V2.5.1_Win.exe # Bộ cài gốc EZVIZ Studio V2.5.1 (offline)
├── mod/
│   ├── winmm.dll                       # Module mở rộng 32-bit đã build sẵn (proxy winmm + Qt4/HCNetSDK hook)
│   └── ABRemConfig.qss                 # Stylesheet đã nới giới hạn chiều rộng nhãn & chiều cao hàng
├── video-tools/
│   ├── FIX_VA_XEP_VIDEO.bat            # Kéo-thả thư mục video cũ để fix tiếng + xếp giờ quay
│   └── ezviz_fix_and_sort.py           # Script Python thuần (stdlib, không cần cài thêm thư viện)
└── src/
    ├── ezviz_enhancer.cpp              # Toàn bộ mã nguồn C++ 32-bit của bản mod
    ├── generate_winmm_proxy.py         # Script tự sinh bảng chuyển tiếp 193 hàm SysWOW64\winmm.dll
    ├── winmm.def                       # Bảng export DLL
    ├── winmm_proxy.inc                 # Stub chuyển tiếp winmm
    └── build.bat                       # Build lại bằng MSVC 2022 Build Tools (x86)
```

---

## Hướng dẫn cài đặt (máy mới hoặc máy đã có EZVIZ Studio)

1. Tải/clone repository về máy.
2. Nhấp đúp **[`INSTALL_EZVIZ_MOD.bat`](./INSTALL_EZVIZ_MOD.bat)** (tự xin quyền Administrator):
   - Nếu máy **chưa cài EZVIZ Studio**: script tự mở bộ cài gốc trong `setup/EzvizStudio_Setup_V2.5.1_Win.exe`, sau khi cài xong sẽ tự gắn bản mod.
   - Nếu máy **đã cài EZVIZ Studio**: script tự đóng app (nếu đang chạy), sao lưu `ABRemConfig.qss` thành `.bak`, và chép bản mod vào thư mục cài đặt.
3. Mở **EZVIZ Studio** như bình thường và sử dụng.
   - Log hoạt động được ghi tại `%TEMP%\ezviz_enhancer.log` (hoặc `F:\camera\ezviz-studio-enhancer\enhancer.log` nếu tồn tại).

## Gỡ bỏ bản Mod
Chạy **[`UNINSTALL_MOD.bat`](./UNINSTALL_MOD.bat)** để xóa `winmm.dll` và khôi phục `ABRemConfig.qss.bak` về nguyên bản 100%.

## Tự build lại từ mã nguồn (tùy chọn)
Yêu cầu **Visual Studio 2022 Build Tools (Desktop development with C++, x86)** và **Python 3**:
```bat
cd src
build.bat
```
File `winmm.dll` mới tạo ra sẽ nằm trong `src\winmm.dll` — chép đè vào `mod\winmm.dll` rồi chạy lại `INSTALL_EZVIZ_MOD.bat`.
