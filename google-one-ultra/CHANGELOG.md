# CHANGELOG — google-one-ultra

Ghi lại **chính xác** các thay đổi so với bộ tool gốc `Google_AI_Ultra` (gylive/google-ultra),
kèm lý do và bằng chứng. Mục đích: một AI/người khác đọc là hiểu ngay đã sửa gì và vì sao.

---

## v2 — 2026-12-04 (bản trong repo này)

### 1. `multiline_ultra.py` → `select_regular_offer()`

**Vấn đề:** hàm gốc chỉ chọn offer có giá > 0, nên **không bao giờ** dùng trial.

```diff
 def select_regular_offer(offers, product_id):
-    """选择单阶段普通付费月付 Offer。"""
+    """Chọn offer để mua.
+
+    Ưu tiên offer có giai đoạn 0 đồng (dùng thử miễn phí, vd. 'eft-12m').
+    Bản gốc chỉ chọn gói trả tiền P1M (bỏ qua trial) nên bước 1 bị trừ tiền
+    mà không có trial.
+    """
+    for row in offers:
+        if row.get("product") != product_id or not row.get("token"):
+            continue
+        phases = row.get("phases")
+        if not isinstance(phases, list) or len(phases) < 2:
+            continue
+        if (_micros(phases[0].get("micros")) or 0) == 0:
+            return row
     for row in offers:
         if row.get("product") != product_id or not row.get("token"):
             continue
```

**Bằng chứng thực tế:** lần chạy trên một tài khoản có `eft-12m` (0 ₫) nhưng tool vẫn mua
`45.000 ₫/tháng`; `library.db` sau đó có `subs_trial_until_time = 0` và thẻ bị trừ 71.111 ₫.

**Test:** xem `tests/test_multiline_ultra.py`, case "chọn offer trial khi có cả hai".
Kiểm tra tay:

```python
offers = [
  {"product":"g1.workspace_addon","token":"T_EFT","phases":[{"micros":0},{"micros":450000000000}]},
  {"product":"g1.workspace_addon","token":"T_PAID","phases":[{"micros":450000000000}]},
]
assert select_regular_offer(offers,"g1.workspace_addon")["token"] == "T_EFT"
```

### 2. `multiline_ultra.py` → `query_library_purchases()`

**Vấn đề:** crash `sqlite3.OperationalError: no such table: ownership` khi Play chưa có
giao dịch nào (DB chỉ có `android_metadata`).

```diff
     con = sqlite3.connect(str(local))
     try:
+        tables = {name for (name,) in con.execute(
+            "select name from sqlite_master where type='table'").fetchall()}
+        if "ownership" not in tables:
+            return []
         raw_rows = con.execute(
             "select inapp_purchase_data from ownership where doc_id like '%g1.%'").fetchall()
     finally:
         con.close()
```

### 3. `plan_a_device.py` → `ensure_frida_server()`

**Vấn đề:** kiểm tra cổng bằng `ss -ltnp | grep 27042`. **Android 9 (toybox) không có `ss`**
→ luôn báo `frida-server 启动失败` dù server đã LISTEN (xác nhận bằng `netstat -tln`).

```diff
-    for _ in range(30):
-        if ":%d" % port in sh("shell", "ss -ltnp | grep %d" % port):
+    for _ in range(30):
+        listen = sh("shell",
+            "(ss -ltn 2>/dev/null | grep %d) || (netstat -tln 2>/dev/null | grep %d)"
+            % (port, port))
+        if ":%d" % port in listen:
             ok("frida-server %s 已监听 %d" % (version, port))
             return
```

### 4. Mới: `plan_a_gui.py` + `Chay_GUI.bat`

GUI web (chỉ dùng `http.server` của stdlib, **không cần Flask**):

- `Kiểm tra & Đẩy Frida` — root, frida-server, **mở Google One bằng `.LauncherActivity` +
  retry 6 lần** (bản gốc gọi `.main.MainActivity` và không retry → lỗi
  `không khởi động được ứng dụng Google One`)
- `Xem Offer (chỉ đọc)` — parse output `--stage inspect` thành bảng
- `Đọc subscription` — đọc `library.db` **kèm `-wal`** (bản gốc đọc thiếu WAL nên hay ra rỗng)
- `Dọn Frida / Sửa treo`
- `Bước 1/2/3` — giữ `stdin` mở
- `Đã mua xong → gửi y` — ghi `y` vào stdin, khỏi phải gõ trong CMD

Sửa 2 lỗi khi tự test: console Windows cp1252 không in được tiếng Việt (crash thread xử lý
request) → `log()` bọc try/except + `stdout.reconfigure(encoding="utf-8")`.

### 5. Hành vi: KHÔNG tự bấm "Đăng ký"

Tool chỉ `launchBillingFlow` để Play mở sheet. Việc bấm là của người dùng. Lý do:

- Play 52.4.41 dùng Jetpack Compose cho billing sheet; `input tap` synthetic gây
  `E Finsky: ComposeVisualElement Error: veType=4153, CVE is already removed from parent`
  và sheet tự đóng, giao dịch bị huỷ.
- Giữ người dùng bấm cũng tránh việc tool tự mua ngoài ý muốn.

### 6. Ghi chú vận hành: KHÔNG force-stop sau khi mua

Sau khi đơn được tạo, **không** chạy `am force-stop com.google.android.apps.subscriptions.red`
và **không** mở trang `play.google.com/store/account/subscriptions` trong 10 phút đầu.
Đã quan sát: 3 lần đơn bị "Đã Bãi Bỏ" đều xảy ra trong vòng 1 phút sau khi force-stop app.

---

## v1 — bản gốc (không nằm trong repo)

- `multiline_ultra.py`, `plan_a_device.py`, `plan_a_envcheck.py`, `plan_a_launcher.py`,
  `plan_a_menu.py`, `modules/module_910.apk`, `tests/` — từ `gylive/google-ultra`.
- Đặc điểm: chọn offer trả tiền (không trial), dùng `ss` để check cổng, đọc `library.db`
  không kiểm tra bảng, không có GUI, có thể tự bấm "Đăng ký" ở một số nhánh.
