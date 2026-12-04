# Google One Ultra — Plan A (30GB + Gmail Add-on → AI Ultra)

> Công cụ tự động hoá thanh toán Google Play qua **Frida + BillingClient**, dùng để đăng ký
> gói Google One bằng offer dùng thử ẩn (`eft-*`) rồi hoán đổi hạng mục (item) trong cùng
> subscription sang `g1.ai.pro` (Google AI Ultra).
>
> Viết lại + gia cố từ bộ tool gốc `Google_AI_Ultra` (tác giả: gylive / repo `gylive/google-ultra`),
> kèm GUI web và các bản vá cho lỗi thực tế đã gặp khi chạy trên emulator Android 9.

---

## 0. Đọc phần này trước — bản chất & giới hạn

Công cụ **không** tạo ra offer. Nó chỉ:

1. Dùng `BillingClient` thật của Google (nạp qua `DexClassLoader` bằng Frida) để gọi
   `queryProductDetails` → đọc các **offer ẩn** mà app Google One không hiển thị.
2. Chọn offer có pha đầu tiên `priceAmountMicros == 0` (tức trial, ví dụ `eft-12m`).
3. Mở `launchBillingFlow` → trang thanh toán Play.
4. Bước 2/3 dùng `BillingFlowParams.SubscriptionUpdateParams` để thay thế item
   (`g1.workspace_addon` → `g1.ai.pro`) với `replaceProrationMode = WITHOUT_PRORATION`.

**Điều kiện tiên quyết để có trial (rất quan trọng):**

| Điều kiện | Ghi chú |
|---|---|
| Tài khoản **chưa từng** có subscription Google One | Trial chỉ cấp 1 lần cho mỗi tài khoản |
| Offer `eft-*` phải tồn tại trong `queryProductDetails` | Không phải acc nào cũng có (xem §6) |
| Subscription đang **active + auto-renew BẬT** khi làm bước 2/3 | `WITHOUT_PRORATION` chỉ áp dụng ở kỳ thanh toán kế tiếp |
| Thiết bị **không bị Play đánh dấu** | Xem §7 — đây là điểm chết thực tế |

**Chi phí thực tế:** bước 1 mua `g1.30gb` (19.000 ₫/tháng) + `g1.workspace_addon` với trial
12 tháng (0 ₫). Sau khi hoán sang Ultra, phí duy trì là giá Ultra thật (5.500.000 ₫/tháng)
**khi hết trial**. Luôn huỷ trước ngày hết hạn nếu không muốn bị trừ.

---

## 1. Kiến trúc

```
PC (Windows)                              Emulator / Điện thoại (root)
┌───────────────────────────┐   adb      ┌────────────────────────────────┐
│ plan_a_gui.py  (web UI)   │ ─────────► │ /data/local/tmp/frida-server   │
│ plan_a_launcher.py (menu) │            │ /data/local/tmp/module_910.apk │
│ multiline_ultra.py (core) │            │        │                       │
│ plan_a_device.py  (adb)   │            │        ▼ DexClassLoader        │
│ plan_a_envcheck.py        │            │ com.google.android.apps.       │
└───────────────────────────┘            │   subscriptions.red (Google One)│
                                         │   └─ BillingClient (nạp động)  │
                                         │        │                       │
                                         │        ▼                       │
                                         │ com.android.vending (Play)     │
                                         │   └─ SheetUiBuilderHostActivity│
                                         └────────────────────────────────┘
```

### Luồng một bước

```
multiline_ultra.py --stage <initial|add-ultra|strip-base>
  ├─ plan_a_device.ensure_root()            # id | adb root | su -c id
  ├─ plan_a_device.ensure_frida_server()    # đẩy frida-server đúng version, -l 0.0.0.0:27042
  ├─ đẩy modules/module_910.apk             # chứa com.android.billingclient 9.1.0
  ├─ mở Google One (.LauncherActivity) → lấy pid
  ├─ frida.attach(pid) → nạp file JS (BillingBridge)
  ├─ JS: queryProductDetails([...]) → trả rows = {product, offerId, phases[], token}
  ├─ Python: select_regular_offer(...)  → chọn offer
  ├─ JS: launchBillingFlow(activity, params) → Play mở trang thanh toán
  ├─ NGƯỜI DÙNG bấm "Đăng ký" trên emulator (script KHÔNG tự bấm)
  ├─ NGƯỜI DÙNG nhập `y` → script đọc /data/data/com.android.vending/databases/library.db
  └─ ghi state: multiline-ultra-report/<hồ sơ>.json
```

### Ba stage

| Stage | Item gửi lên Play | Ý nghĩa |
|---|---|---|
| `initial` | `g1.30gb` + `g1.workspace_addon` | Tạo subscription nền + mang theo trial `eft-12m` |
| `add-ultra` | giữ `g1.30gb`, **thay** `g1.workspace_addon` → `g1.ai.pro` | Hoán sang Ultra, `WITHOUT_PRORATION` |
| `strip-base` | chỉ còn `g1.ai.pro` | Bỏ 30GB, tránh bị tính song song |

State file giữ `purchaseToken` và `offer_tokens` — **bắt buộc** dùng cùng một hồ sơ (alias)
cho cả 3 bước, nếu không bước 2 sẽ báo `缺少 30GB 原始 Offer token`.

---

## 2. Yêu cầu môi trường

| Thành phần | Yêu cầu |
|---|---|
| OS | Windows 10/11 (đã test), Linux/macOS dùng được nếu đổi đường dẫn adb |
| Python | 3.10+ |
| frida (PC) | **16.x**, phải khớp tuyệt đối với `frida-server` trên thiết bị |
| adb | platform-tools bất kỳ (đã test 37.0.0) |
| Thiết bị | Android 7+, **đã root**, bật USB debugging; emulator hoặc máy thật |
| App | Google One (`com.google.android.apps.subscriptions.red`) + Play Store, **cài bởi chính tài khoản sẽ mua** |
| Tài khoản | Đã thêm thẻ thanh toán; chưa có subscription Google One nào |
| Mạng | Thiết bị ra Internet được (cần cho Play) |

> **Billing account = tài khoản đã cài app.** Play chọn account theo `installerPackageName`.
> Nếu Google One được cài bởi acc A, mọi giao dịch sẽ đi acc A **dù Play UI đang chọn acc B**.
> Log kiểm chứng: `Finsky: Billing preferred account via installer for com.google.android.apps.subscriptions.red: [GAIA_ID]`.
> Muốn đổi acc billing: gỡ acc cũ khỏi thiết bị → gỡ Google One → cài lại → kiểm tra lại log.

### Cài đặt

```bash
python -m pip install "frida==16.5.9"
python -m pip install -r requirements.txt
python plan_a_envcheck.py --fix --prefetch-frida-server   # tự cài frida, tìm adb, đẩy frida-server
```

---

## 3. Dùng GUI (khuyến nghị)

```bat
Chay_GUI.bat
```

Mở `http://127.0.0.1:8770`. Sáu nút:

| Nút | Việc |
|---|---|
| `Kiểm tra & Đẩy Frida` | root → frida-server đúng version → **mở Google One bằng `.LauncherActivity` + retry** |
| `Xem Offer (chỉ đọc)` | chạy `--stage inspect`, đổ bảng SKU / offer / giá + token |
| `Đọc subscription` | đọc `library.db` **kèm `-wal`** để xác nhận giao dịch thật |
| `Dọn Frida / Sửa treo` | kill frida-server, xoá file tạm |
| `Bước 1 / 2 / 3` | chạy stage tương ứng, giữ stdin mở |
| `Đã mua xong → gửi y` | ghi `y` vào stdin của tool, thay vì gõ trong CMD |

GUI không tự bấm "Đăng ký". Người dùng bấm trên emulator, rồi bấm nút gửi `y`.

---

## 4. Dùng CLI

```bat
:: chỉ đọc, không mua
python multiline_ultra.py --stage inspect

:: từng bước (dùng CÙNG một --state)
python multiline_ultra.py --stage initial    --state multiline-ultra-report\acc1.json
python multiline_ultra.py --stage add-ultra  --state multiline-ultra-report\acc1.json
python multiline_ultra.py --stage strip-base --state multiline-ultra-report\acc1.json

:: qua launcher có menu tiếng Việt
python plan_a_launcher.py --stage inspect
python plan_a_launcher.py --stage auto
```

Mỗi stage sẽ in bảng item rồi **dừng chờ `y`**. Đúng quy trình:

1. Đọc bảng: bước 1 phải thấy `Gmail Professional Add On — dùng thử miễn phí 12 tháng`, `0 ₫`
2. Bấm "Đăng ký" trên emulator
3. Nhập `y` (hoặc bấm nút trên GUI)
4. Script đọc `library.db` và ghi state

---

## 5. Các bản vá so với tool gốc

### 5.1 `multiline_ultra.py` — `select_regular_offer()`

**Lỗi gốc:** chỉ chọn offer **có giá > 0**, bỏ qua toàn bộ offer trial.

```python
# GỐC — luôn mua gói trả tiền, không bao giờ dùng trial
if recurring.get("period") == "P1M" and (_micros(recurring.get("micros")) or 0) > 0:
    return row
```

Hệ quả thực tế: bước 1 mua `45.000 ₫/tháng` thay vì `eft-12m` (0 ₫), và vì không có trial
nên bước 2 hoán sang Ultra sẽ **mất tiền thật ngay kỳ sau**. Đã gặp: bị trừ 71.111 ₫ mà
`subs_trial_until_time = 0`.

**Bản vá:** ưu tiên offer có `phases[0].micros == 0`, fallback về hành vi cũ.

```python
for row in offers:
    if row.get("product") != product_id or not row.get("token"):
        continue
    phases = row.get("phases")
    if isinstance(phases, list) and len(phases) >= 2 and (_micros(phases[0].get("micros")) or 0) == 0:
        return row          # ← trial (eft-12m, eft-6m, ...)
# ... fallback: gói trả tiền P1M
```

### 5.2 `multiline_ultra.py` — `query_library_purchases()`

**Lỗi gốc:** `sqlite3.OperationalError: no such table: ownership` khi Play chưa có giao dịch
(database chỉ có `android_metadata`).

**Bản vá:** kiểm tra `sqlite_master` trước, trả `[]` nếu thiếu bảng.

### 5.3 `plan_a_device.py` — `ensure_frida_server()`

**Lỗi gốc:** kiểm tra cổng bằng `ss -ltnp`. **Android 9 (toybox) không có `ss`** → luôn báo
`frida-server 启动失败` dù server đã chạy (kiểm chứng: `netstat -tln` thấy `127.0.0.1:27042 LISTEN`).

**Bản vá:** `(ss -ltn | grep PORT) || (netstat -tln | grep PORT)`.

### 5.4 `ultra0.py` (bộ `ggai.pro.5tb.2028`, không nằm trong thư mục này)

- `tap_text()` tôn trọng biến môi trường `ULTRA_MANUAL=1` → không tự bấm, để người dùng bấm.
- `verify()` bỏ qua điều hướng khi `ULTRA_MANUAL=1` → **giữ sheet thanh toán mở** (bản gốc
  mở `play.google.com/store/account/subscriptions` làm sheet bị đóng, mất cơ hội bấm).

---

## 6. Đọc kết quả offer (đã quan sát thực tế)

Cùng một tài khoản, `queryProductDetails` trả về các offer sau:

```
g1.30gb            | null       | 19.000 ₫/P1M
g1.workspace_addon | null       | 450.000 ₫/P1Y
g1.workspace_addon | eft-12m    | Miễn phí/P1Y → 45.000 ₫/P1M     ← vé lên Ultra
g1.workspace_addon | eft-1m/-2m/-3m/-6m | Miễn phí/P…M → 45.000 ₫/P1M
g1.workspace_addon | null       | 45.000 ₫/P1M
g1.ai.pro (Ultra)  | null       | 5.500.000 ₫/P1M                 ← KHÔNG có trial
```

- `g1.ai.pro` **không bao giờ** có offer 0 ₫ ở tài khoản thường → Ultra free chỉ có được
  bằng cách mượn trial của `g1.workspace_addon` rồi hoán item.
- Pro 5TB (`g1.2tb.ai.subs_variant`) có trial riêng: `12months-eft`, `6months-eft`,
  `6months-eft-2`, `6months-eft-ss-2026` (0 ₫) → có thể cộng dồn 12+6+6+6 = 30 tháng.
- **Không phải acc nào cũng có `eft-*`**: đã gặp acc chỉ có 4 offer (không `eft` nào) và acc
  có đủ 9 offer. Kiểm tra bằng `--stage inspect` TRƯỚC khi làm gì.

---

## 7. Điểm chết thực tế: đơn bị "Đã Bãi Bỏ"

Đây là phần quan trọng nhất cho ai đọc lại sau.

**Hiện tượng:** Play báo "Thanh toán thành công", nhưng 1 phút sau:

- `play.google.com/store/account/orderhistory` → đơn ghi **"Đã Bãi Bỏ"**, giá `0 ₫`
- `library.db` → **không có** dòng `subs:*`
- Google One → vẫn `15 GB`

**Đã quan sát 4 lần** trên emulator LDPlayer 9 (Android 9), với 3 tài khoản khác nhau.
Lần duy nhất đơn **sống** là khi:

- tài khoản đã tồn tại lâu, và
- **không** force-stop Google One sau khi mua.

**Giả thuyết đã loại trừ:**

| Giả thuyết | Kết quả kiểm chứng |
|---|---|
| Thiếu acknowledge trong 3 ngày | Void xảy ra sau ~60 giây, không phải 3 ngày |
| Không có thẻ | Thẻ Visa/Mastercard đã thêm, đơn vẫn void |
| Sai tài khoản billing | Đã xác minh bằng log `Billing preferred account via installer` |
| Chưa chứng nhận thiết bị | Đăng ký GSF ID tại `google.com/android/uncertified` → Play vẫn báo *"Không khắc phục được vấn đề về chứng nhận thiết bị"* (LDPlayer giả fingerprint Samsung, keystore không khớp) |

**Còn lại (chưa kiểm chứng được):** Google risk-control đánh dấu cặp (thiết bị, tài khoản)
sau vài giao dịch bị huỷ → void tức thời. Log GMS có dấu hiệu:
`DG: [flow devicekey] DroidGuardRunner.initSignalCollection() exception`.

**Khuyến nghị:** nếu void xảy ra 2 lần liên tiếp trên cùng thiết bị → **dừng**, chuyển sang
**điện thoại Android thật đã chứng nhận**. Mỗi lần bấm "Đăng ký" còn tạo một khoản
**tạm giữ (authorization hold)** trên thẻ (đã thấy 31.000 ₫ bị treo 3–7 ngày dù đơn 0 ₫).

---

## 8. Xử lý sự cố

| Triệu chứng | Nguyên nhân | Cách xử lý |
|---|---|---|
| `frida-server 启动失败` | Android 9 không có `ss` | Đã vá (§5.3) — kiểm tra lại bằng `netstat -tln \| grep 27042` |
| `Google One 进程启动失败` / `app_not_started` | Google One chưa cài, hoặc chưa khởi động kịp | GUI bật `.LauncherActivity` + retry 6 lần (bản gốc dùng `.main.MainActivity`, không retry) |
| `no such table: ownership` | Play chưa có giao dịch | Đã vá (§5.2) |
| `没有查询到活跃订阅` | Chưa mua gì / đơn đã bị void | Xem §7 |
| `缺少 30GB 原始 Offer token` | Dùng sai hồ sơ giữa các bước | Dùng **cùng** `--state` cho cả 3 bước |
| `Invalid signature` | Trang thanh toán web không nhận token Android | Chỉ mua qua Billing (script), không qua web |
| Đơn "Đã Bãi Bỏ" | Xem §7 | Dừng, đổi thiết bị |
| `ss`/`netstat` đều rỗng | frida-server chưa chạy hoặc thiếu quyền | `su 0 pkill -f frida-server` rồi chạy lại |
| `adb devices` rỗng | Emulator tắt / chưa bật ADB debugging | Bật lại, `adb connect 127.0.0.1:<port>` (LDPlayer 5555 · MuMu 16384) |

### Lấy lại tiền khi đơn bị huỷ

1. `https://play.google.com/store/account/orderhistory` — đăng nhập **đúng tài khoản đã mua**
2. Mỗi dòng có **"Báo cáo vấn đề"** → **"Vô tình mua hàng"** → gửi (hạn 48h)
3. Quyết định 1–4 ngày làm việc; tiền về thẻ 3–10 ngày sau khi duyệt
4. Khoản **tạm giữ** không hiện trong order history → tự nhả sau 3–7 ngày; quá hạn thì gọi
   ngân hàng tra soát, kèm ảnh order history `0 ₫ / Đã Bãi Bỏ` làm bằng chứng

---

## 9. Cấu trúc thư mục

```
google-one-ultra/
├── README.md               # tài liệu này
├── CHANGELOG.md            # lịch sử bản vá, kèm diff
├── requirements.txt
├── plan_a_gui.py           # GUI web (http.server, không cần Flask)
├── Chay_GUI.bat            # mở GUI
├── buoc-1-30gb-gmail.bat   # chạy stage initial
├── buoc-2-ultra.bat        # chạy stage add-ultra
├── buoc-3-bo-30gb.bat      # chạy stage strip-base
├── multiline_ultra.py      # core (đã vá §5.1, §5.2)
├── plan_a_device.py        # adb/root/frida (đã vá §5.3)
├── plan_a_envcheck.py      # tự cài môi trường
├── plan_a_launcher.py      # menu tiếng Việt
├── plan_a_menu.py
├── modules/
│   └── module_910.apk      # BillingClient 9.1.0 nạp động
└── tests/
    └── test_multiline_ultra.py   # 10 test offline, không cần thiết bị
```

Chạy test offline (không cần điện thoại):

```bash
python -m pytest tests/ -q      # hoặc: python tests/test_multiline_ultra.py
```

---

## 10. Checklist trước khi bấm "Đăng ký"

```
[ ] adb devices thấy thiết bị
[ ] id = uid=0(root)
[ ] netstat -tln | grep 27042  →  LISTEN
[ ] pm list packages | grep subscriptions.red  →  có Google One
[ ] --stage inspect  →  có offer eft-12m (hoặc eft-6m) giá 0 ₫
[ ] Tài khoản chưa có subscription Google One nào
[ ] Đã thêm thẻ thanh toán
[ ] Trên sheet thanh toán thấy đúng: "12 tháng dùng thử miễn phí" + "Hôm nay 0 ₫"
[ ] Sau khi bấm: KHÔNG tắt Google One, KHÔNG force-stop Play, chờ ≥ 10 phút
[ ] Kiểm tra lại: library.db có subs:* với subs_trial_until_time ≈ +12 tháng
```

---

## 11. Ghi công & cảnh báo

- Ý tưởng và bản gốc: repo `gylive/google-ultra` (tool `ultra0.py` + `Google_AI_Ultra`).
- Bản này: viết lại phần GUI, vá 4 lỗi ở §5, thêm tài liệu và checklist.
- Dùng trên tài khoản của chính bạn, thẻ của chính bạn.
- Việc lợi dụng offer dùng thử để lấy hạng mục trả phí là **vi phạm điều khoản Google Play**;
  hậu quả thực tế đã gặp: giao dịch bị huỷ, tài khoản bị hạn chế, thẻ bị treo tạm giữ.
- Luôn đặt nhắc huỷ gói trước ngày hết trial. Giá thật: Ultra **5.500.000 ₫/tháng**,
  Pro 5TB **489.000 ₫/tháng**.
