#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Plan A GUI - giao dien web dieu khien tool Plan A (30GB + Add On -> AI Ultra).

Chay:  python plan_a_gui.py
Mo   :  http://127.0.0.1:8770

Khac ban goc o 4 diem da tung lam hong:
 1. Khoi dong Google One bang .LauncherActivity + retry + cho pid  (ban goc dung
    .main.MainActivity va khong retry -> "khong khoi dong duoc ung dung Google One")
 2. Kiem tra frida-server bang netstat (Android 9 khong co 'ss')
 3. KHONG force-stop Google One sau khi mua -> de Play acknowledge, tranh "Da Bai Bo"
 4. Sau moi buoc tu doc library.db (kem -wal) de xac nhan that, khong tin man hinh
"""
import http.server
import json
import os
import re
import socketserver
import subprocess
import sys
import threading
import time
import urllib.parse
from pathlib import Path

HERE = Path(__file__).resolve().parent
PORT = int(os.environ.get("PLAN_A_PORT", "8770"))
LOG = []
LOG_LOCK = threading.Lock()
PROC = None
PROC_LOCK = threading.Lock()
LOCK_TASK = threading.Lock()

ADB_CANDIDATES = [
    os.environ.get("ADB_PATH", ""),
    r"C:\ProgramData\chocolatey\lib\adb\tools\platform-tools\adb.exe",
    str(Path(os.environ.get("LOCALAPPDATA", "")) / "Android/Sdk/platform-tools/adb.exe"),
]
PKG = "com.google.android.apps.subscriptions.red"
REPORT = HERE / "multiline-ultra-report"


# ---------------- helpers ----------------
def adb_path():
    for c in ADB_CANDIDATES:
        if c and Path(c).exists():
            return c
    return "adb"


ADB = adb_path()
SERIAL = None


def log(msg, tag="info"):
    line = "%s %s" % (time.strftime("%H:%M:%S"), msg)
    with LOG_LOCK:
        LOG.append({"t": line, "tag": tag})
        if len(LOG) > 800:
            del LOG[:200]
    try:
        print(line, flush=True)
    except Exception:
        # console Windows (cp1252) khong in duoc tieng Viet -> bo qua
        try:
            print(line.encode("ascii", "replace").decode(), flush=True)
        except Exception:
            pass


def sh(*args, timeout=60):
    cmd = [ADB] + (["-s", SERIAL] if SERIAL else []) + list(args)
    try:
        p = subprocess.run(cmd, capture_output=True, timeout=timeout)
        out = p.stdout.decode("utf-8", "ignore")
        err = p.stderr.decode("utf-8", "ignore")
        return (out + err).strip()
    except Exception as exc:
        return "ERR:%s" % exc


def pick_serial():
    global SERIAL
    out = sh("devices")
    for line in out.splitlines()[1:]:
        if "\tdevice" in line:
            SERIAL = line.split("\t")[0].strip()
            log("[OK] thiet bi: %s" % SERIAL, "ok")
            return SERIAL
    for port in ("16384", "7555", "5555", "62001"):
        sh("connect", "127.0.0.1:%s" % port, timeout=10)
    out = sh("devices")
    for line in out.splitlines()[1:]:
        if "\tdevice" in line:
            SERIAL = line.split("\t")[0].strip()
            log("[OK] thiet bi: %s" % SERIAL, "ok")
            return SERIAL
    log("[X] khong co thiet bi", "err")
    return None


def ensure_root():
    out = sh("shell", "id")
    if "uid=0" in out:
        return True
    sh("root", timeout=20)
    time.sleep(2)
    if "uid=0" in sh("shell", "id"):
        return True
    if "uid=0" in sh("shell", "su -c id"):
        return True
    log("[X] thiet bi chua root", "err")
    return False


def ensure_frida(version_hint=None):
    """Day + khoi dong frida-server dung version voi may tinh."""
    try:
        import frida
        ver = frida.__version__
    except Exception:
        log("[X] may tinh chua cai frida (pip install frida==16.5.9)", "err")
        return False
    sh("shell", "su 0 pkill -f frida-server")
    remote = "/data/local/tmp/frida-server-%s" % ver
    if not sh("shell", "ls %s 2>/dev/null" % remote):
        abi = sh("shell", "getprop ro.product.cpu.abi") or "x86_64"
        arch = {"arm64-v8a": "arm64", "armeabi-v7a": "arm", "x86_64": "x86_64", "x86": "x86"}.get(abi, "arm64")
        url = "https://github.com/frida/frida/releases/download/%s/frida-server-%s-android-%s.xz" % (ver, ver, arch)
        log("tai %s" % url, "warn")
        import lzma
        import urllib.request
        packed = Path(os.environ.get("TEMP", ".")) / "gui-frida.xz"
        raw = Path(os.environ.get("TEMP", ".")) / "gui-frida"
        try:
            with urllib.request.urlopen(url, timeout=300) as r, open(packed, "wb") as f:
                f.write(r.read())
            with lzma.open(packed, "rb") as s, open(raw, "wb") as d:
                d.write(s.read())
            sh("push", str(raw), remote, timeout=300)
            sh("shell", "chmod 755 %s" % remote)
        except Exception as exc:
            log("[X] tai frida-server loi: %s" % exc, "err")
            return False
    subprocess.Popen([ADB] + (["-s", SERIAL] if SERIAL else []) +
                     ["shell", "%s -l 0.0.0.0:27042" % remote],
                     stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    for _ in range(30):
        # Android 9 khong co 'ss'
        listen = sh("shell", "(ss -ltn 2>/dev/null | grep 27042) || (netstat -tln 2>/dev/null | grep 27042)")
        if "27042" in listen:
            log("[OK] frida-server %s dang nghe 27042" % ver, "ok")
            return True
        time.sleep(0.5)
    log("[X] frida-server khong khoi dong", "err")
    return False


def app_pid():
    out = sh("shell", "pidof %s" % PKG)
    return out.split()[0] if out.strip().isdigit() else None


def ensure_app(retries=6):
    """Khoi dong Google One chac chan: .LauncherActivity + retry + cho pid."""
    pid = app_pid()
    if pid:
        log("[OK] Google One dang chay (pid %s)" % pid, "ok")
        return pid
    for i in range(retries):
        sh("shell", "input keyevent 224")          # wake
        sh("shell", "am start -n %s/.LauncherActivity" % PKG)
        time.sleep(2)
        sh("shell", "monkey -p %s -c android.intent.category.LAUNCHER 1" % PKG)
        for _ in range(8):
            time.sleep(1)
            pid = app_pid()
            if pid:
                log("[OK] Google One khoi dong (pid %s, lan %d)" % (pid, i + 1), "ok")
                return pid
        log("[!] lan %d chua len, thu lai" % (i + 1), "warn")
    log("[X] khong khoi dong duoc Google One", "err")
    return None


def read_subs():
    """Doc subscription that tu library.db (kem -wal)."""
    import sqlite3
    tmp = Path(os.environ.get("TEMP", ".")) / "gui-lib.db"
    sh("shell", "su 0 cp /data/data/com.android.vending/databases/library.db /sdcard/gui.db; "
                 "su 0 cp /data/data/com.android.vending/databases/library.db-wal /sdcard/gui.db-wal 2>/dev/null; "
                 "su 0 chmod 666 /sdcard/gui.db*")
    for name in ("gui.db", "gui.db-wal"):
        dst = Path(os.environ.get("TEMP", ".")) / ("gui-library.db" + ("-wal" if name.endswith("wal") else ""))
        sh("pull", "/sdcard/%s" % name, str(dst))
    db = Path(os.environ.get("TEMP", ".")) / "gui-library.db"
    if not db.exists():
        return []
    try:
        con = sqlite3.connect(str(db))
        tables = {r[0] for r in con.execute("select name from sqlite_master where type='table'")}
        if "ownership" not in tables:
            con.close()
            return []
        rows = con.execute(
            "select doc_id, account, subs_trial_until_time, subs_valid_until_time, subs_auto_renewing"
            " from ownership where doc_id like 'subs:%'"
        ).fetchall()
        con.close()
    except Exception as exc:
        log("[!] doc library.db loi: %s" % exc, "warn")
        return []
    out = []
    for doc, acc, trial, valid, auto in rows:
        out.append({
            "sku": doc.split(":")[-1], "account": acc, "auto": auto,
            "trial_until": time.strftime("%d/%m/%Y", time.localtime(trial / 1000)) if trial else "",
            "valid_until": time.strftime("%d/%m/%Y", time.localtime(valid / 1000)) if valid else "",
        })
    return out


def state_path(profile):
    REPORT.mkdir(parents=True, exist_ok=True)
    return REPORT / ("%s.json" % (profile or "acc1"))


def run_stage(stage, profile):
    """Chay 1 stage, giu stdin mo de gui 'y' khi nguoi dung xac nhan."""
    global PROC
    with PROC_LOCK:
        if PROC and PROC.poll() is None:
            log("[!] dang co tien trinh chay", "warn")
            return False
        st = state_path(profile)
        cmd = [sys.executable, str(HERE / "multiline_ultra.py"),
               "--stage", stage, "--state", str(st)]
        log(">> %s" % " ".join(cmd), "cmd")
        env = dict(os.environ, PYTHONIOENCODING="utf-8", PYTHONUTF8="1")
        PROC = subprocess.Popen(cmd, cwd=str(HERE), stdin=subprocess.PIPE,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                text=True, encoding="utf-8", errors="replace", bufsize=1, env=env)

    def pump():
        for line in PROC.stdout:
            line = line.rstrip()
            if line:
                log(line, "tool")
        code = PROC.wait()
        log("<< stage %s ket thuc (exit %s)" % (stage, code), "cmd")

    threading.Thread(target=pump, daemon=True).start()
    return True


def confirm_stage():
    global PROC
    with PROC_LOCK:
        if not PROC or PROC.poll() is not None:
            log("[!] khong co tien trinh dang cho xac nhan", "warn")
            return False
        try:
            PROC.stdin.write("y\n")
            PROC.stdin.flush()
            log(">> da gui 'y' (xac nhan mua xong)", "ok")
            return True
        except Exception as exc:
            log("[X] gui y loi: %s" % exc, "err")
            return False


def parse_offers(text):
    rows = []
    for line in text.splitlines():
        if "|" not in line or line.startswith("["):
            continue
        parts = [p.strip() for p in line.split("|")]
        if len(parts) < 3 or not parts[0].startswith("g1."):
            continue
        rows.append({"sku": parts[0], "offer": parts[1], "price": " → ".join(parts[2:]).strip()})
    return rows


def task_check():
    if not LOCK_TASK.acquire(blocking=False):
        log("[!] dang co tac vu chay", "warn")
        return
    try:
        pick_serial()
        ensure_root()
        ensure_frida()
        ensure_app()
        log("[OK] kiem tra xong", "ok")
    finally:
        LOCK_TASK.release()


def task_offers():
    if not LOCK_TASK.acquire(blocking=False):
        log("[!] dang co tac vu chay", "warn")
        return
    try:
        log("=== Xem offer (chi doc, khong mua) ===")
        env = dict(os.environ, PYTHONIOENCODING="utf-8", PYTHONUTF8="1")
        p = subprocess.run([sys.executable, str(HERE / "multiline_ultra.py"), "--stage", "inspect"],
                           cwd=str(HERE), capture_output=True, text=True, encoding="utf-8",
                           errors="replace", env=env, timeout=600)
        out = (p.stdout or "") + (p.stderr or "")
        offers = parse_offers(out)
        with LOG_LOCK:
            STATE["offers"] = offers
        for r in offers:
            log("%s | %s | %s" % (r["sku"], r["offer"], r["price"]), "tool")
        if not offers:
            log("[!] khong doc duoc offer", "warn")
        log("[OK] xong (%d offer)" % len(offers), "ok")
    finally:
        LOCK_TASK.release()


def task_cleanup():
    if not LOCK_TASK.acquire(blocking=False):
        return
    try:
        log("=== Don dep frida ===")
        sh("shell", "su 0 pkill -f frida-server")
        sh("shell", "rm -f /data/local/tmp/plan_a_library_live.db /sdcard/gui.db*")
        log("[OK] da don", "ok")
    finally:
        LOCK_TASK.release()


def task_verify():
    if not LOCK_TASK.acquire(blocking=False):
        return
    try:
        rows = read_subs()
        with LOG_LOCK:
            STATE["subs"] = rows
        if not rows:
            log("[!] chua co subscription nao trong library.db", "warn")
        for r in rows:
            log("%s | %s | trial %s | valid %s | auto %s" %
                (r["sku"], r["account"], r["trial_until"] or "-", r["valid_until"] or "-", r["auto"]), "tool")
    finally:
        LOCK_TASK.release()


STATE = {"offers": [], "subs": []}


def start_task(fn):
    threading.Thread(target=fn, daemon=True).start()


# ---------------- web ----------------
PAGE = """<!doctype html><html lang="vi"><head><meta charset="utf-8">
<title>Plan A - 30GB + Add On to AI Ultra</title>
<style>
:root{--bg:#0f1115;--card:#171a21;--line:#252a34;--fg:#e6e9ef;--mut:#8b93a3;--ok:#3fb950;--warn:#d29922;--err:#f85149;--pri:#2563eb}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.5 Segoe UI,system-ui,sans-serif}
.wrap{max-width:1180px;margin:0 auto;padding:18px}
h1{font-size:18px;margin:0 0 4px}.sub{color:var(--mut);font-size:12px;margin-bottom:16px}
.card{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:14px;margin-bottom:14px}
.row{display:flex;gap:10px;flex-wrap:wrap;align-items:center}
button{background:#1f2430;color:var(--fg);border:1px solid var(--line);border-radius:8px;padding:9px 14px;cursor:pointer;font-size:13px}
button:hover{border-color:#39414f}button.pri{background:var(--pri);border-color:var(--pri)}
button.ok{background:#1f6f3f;border-color:#1f6f3f}button:disabled{opacity:.45;cursor:not-allowed}
input{background:#0d1016;border:1px solid var(--line);color:var(--fg);border-radius:8px;padding:8px 10px}
table{width:100%;border-collapse:collapse;font-size:12.5px}
th,td{text-align:left;padding:7px 8px;border-bottom:1px solid var(--line)}
th{color:var(--mut);font-weight:600}
#log{height:300px;overflow:auto;background:#0b0e13;border:1px solid var(--line);border-radius:8px;padding:10px;
     font:12px/1.55 Consolas,monospace;white-space:pre-wrap}
.l-info{color:#9aa4b2}.l-ok{color:var(--ok)}.l-warn{color:var(--warn)}.l-err{color:var(--err)}
.l-tool{color:#c8d1e0}.l-cmd{color:#7aa2f7}
.hint{color:var(--mut);font-size:12px;margin-top:6px}
</style></head><body><div class="wrap">
<h1>Plan A — 30GB + Gmail Add On → Google AI Ultra</h1>
<div class="sub">Bản GUI ổn định: tự bật root/frida/app, không force-stop sau khi mua, tự đọc library.db để xác nhận.</div>

<div class="card">
  <div class="row">
    <span>Hồ sơ:</span><input id="profile" value="acc1" size="14">
    <button onclick="act('check')">Kiểm tra &amp; Đẩy Frida</button>
    <button onclick="act('offers')">Xem Offer (chỉ đọc)</button>
    <button onclick="act('verify')">Đọc subscription</button>
    <button onclick="act('cleanup')">Dọn Frida / Sửa treo</button>
  </div>
</div>

<div class="card">
  <div class="row">
    <button class="pri" onclick="act('stage:initial')">Bước 1: 30GB + Gmail</button>
    <button onclick="act('stage:add-ultra')">Bước 2: Đổi sang AI Ultra</button>
    <button onclick="act('stage:strip-base')">Bước 3: Gỡ 30GB, giữ Ultra</button>
    <button class="ok" onclick="act('confirm')">Đã mua xong → gửi y</button>
  </div>
  <div class="hint">Tool chỉ mở trang thanh toán, KHÔNG tự bấm. Bạn bấm “Đăng ký” trong emulator, rồi bấm “Đã mua xong → gửi y”. Sau khi mua, đừng tắt Google One 10 phút.</div>
</div>

<div class="card">
  <b>Offer &amp; gói đang có</b>
  <table id="offers"><thead><tr><th>SKU</th><th>Offer</th><th>Giá / chu kỳ</th></tr></thead><tbody></tbody></table>
  <div style="height:10px"></div>
  <b>Subscription trong library.db</b>
  <table id="subs"><thead><tr><th>SKU</th><th>Tài khoản</th><th>Trial đến</th><th>Hiệu lực đến</th><th>Auto</th></tr></thead><tbody></tbody></table>
</div>

<div class="card">
  <b>Nhật ký</b>
  <div id="log"></div>
</div>
</div>
<script>
function act(a){
  const p=document.getElementById('profile').value||'acc1';
  fetch('/api/act?a='+encodeURIComponent(a)+'&p='+encodeURIComponent(p)).catch(()=>{});
}
async function tick(){
  try{
    const r=await fetch('/api/state');const s=await r.json();
    document.getElementById('log').innerHTML=s.log.map(x=>'<div class="l-'+x.tag+'">'+x.t.replace(/</g,'&lt;')+'</div>').join('');
    const ob=document.querySelector('#offers tbody');
    ob.innerHTML=(s.offers||[]).map(o=>'<tr><td>'+o.sku+'</td><td>'+(o.offer||'')+'</td><td>'+(o.price||'')+'</td></tr>').join('');
    const sb=document.querySelector('#subs tbody');
    sb.innerHTML=(s.subs||[]).map(o=>'<tr><td>'+o.sku+'</td><td>'+(o.account||'')+'</td><td>'+(o.trial_until||'-')+'</td><td>'+(o.valid_until||'-')+'</td><td>'+(o.auto||'')+'</td></tr>').join('');
    const l=document.getElementById('log'); l.scrollTop=l.scrollHeight;
  }catch(e){}
}
setInterval(tick,1200); tick();
</script></body></html>"""


class Handler(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _send(self, code, body, ctype="application/json; charset=utf-8"):
        data = body.encode("utf-8") if isinstance(body, str) else body
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        u = urllib.parse.urlparse(self.path)
        if u.path == "/":
            return self._send(200, PAGE, "text/html; charset=utf-8")
        if u.path == "/api/state":
            with LOG_LOCK:
                payload = {"log": LOG[-300:], "offers": STATE["offers"], "subs": STATE["subs"]}
            return self._send(200, json.dumps(payload, ensure_ascii=False))
        if u.path == "/api/act":
            q = urllib.parse.parse_qs(u.query)
            a = (q.get("a") or [""])[0]
            p = (q.get("p") or ["acc1"])[0]
            log("» %s (hồ sơ %s)" % (a, p), "cmd")
            if a == "check":
                start_task(task_check)
            elif a == "offers":
                start_task(task_offers)
            elif a == "verify":
                start_task(task_verify)
            elif a == "cleanup":
                start_task(task_cleanup)
            elif a == "confirm":
                confirm_stage()
            elif a.startswith("stage:"):
                stage = a.split(":", 1)[1]
                start_task(lambda s=stage, pr=p: (pick_serial() or True) and run_stage(s, pr))
            return self._send(200, json.dumps({"ok": True}))
        return self._send(404, json.dumps({"ok": False}))


def main():
    global ADB
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass
    ADB = adb_path()
    log("ADB: %s" % ADB)
    log("Mo http://127.0.0.1:%d" % PORT)
    socketserver.TCPServer.allow_reuse_address = True
    with socketserver.ThreadingTCPServer(("127.0.0.1", PORT), Handler) as httpd:
        httpd.serve_forever()


if __name__ == "__main__":
    main()
