#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Driver: chay multiline_ultra.py, tu bam 'Dang ky' tren checkout, roi tra loi y.

Dung:  python plan_a_drive.py initial
       python plan_a_drive.py add-ultra
       python plan_a_drive.py strip-base
"""
import os
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

ADB = os.environ.get("ADB_PATH") or r"C:\ProgramData\chocolatey\lib\adb\tools\platform-tools\adb.exe"
SERIAL = os.environ.get("ADB_SERIAL", "emulator-5554")
HERE = Path(__file__).resolve().parent
TAP_WORDS = ("Đăng ký", "订阅", "Subscribe", "Đăng kí")
CONFIRM_WORDS = ("Xác nhận", "确认", "Confirm", "Tiếp tục", "继续", "Continue")


def adb(*args, timeout=60):
    cmd = [ADB, "-s", SERIAL] + list(args)
    p = subprocess.run(cmd, capture_output=True, timeout=timeout)
    return p.stdout.decode("utf-8", "ignore")


def dump_ui():
    adb("shell", "rm -f /sdcard/uid.xml")
    adb("shell", "uiautomator dump /sdcard/uid.xml >/dev/null 2>&1")
    raw = adb("shell", "cat /sdcard/uid.xml")
    if "<hierarchy" not in raw:
        return []
    try:
        root = ET.fromstring(raw.encode("utf-8", "ignore"))
    except Exception:
        return []
    out = []
    for node in root.iter("node"):
        text = (node.get("text") or "").strip()
        desc = (node.get("content-desc") or "").strip()
        bounds = node.get("bounds") or ""
        m = re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", bounds)
        if not m:
            continue
        x1, y1, x2, y2 = (int(v) for v in m.groups())
        out.append({
            "text": text, "desc": desc,
            "cx": (x1 + x2) // 2, "cy": (y1 + y2) // 2,
            "w": x2 - x1, "h": y2 - y1,
        })
    return out


def tap(node):
    adb("shell", "input tap %d %d" % (node["cx"], node["cy"]))
    print("   [tap] %r @ (%d,%d)" % (node["text"] or node["desc"], node["cx"], node["cy"]), flush=True)


def find(nodes, words, exclude=()):
    for n in nodes:
        label = (n["text"] or n["desc"]).strip()
        if not label or label in exclude:
            continue
        for w in words:
            if w.lower() in label.lower() and n["w"] > 40 and n["h"] > 30:
                return n
    return None


def show(nodes, limit=25):
    for n in nodes:
        t = (n["text"] or n["desc"]).strip()
        if t:
            print("      UI | %s" % t[:110], flush=True)


def drive(stage):
    state = HERE / "multiline-ultra-report" / "acc1.json"
    state.parent.mkdir(parents=True, exist_ok=True)
    cmd = [sys.executable, str(HERE / "multiline_ultra.py"), "--stage", stage, "--state", str(state)]
    print(">> %s" % " ".join(cmd), flush=True)
    env = dict(os.environ)
    env["PYTHONIOENCODING"] = "utf-8"
    env["PYTHONUTF8"] = "1"
    proc = subprocess.Popen(
        cmd, cwd=str(HERE), stdin=subprocess.PIPE, stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace",
        bufsize=1, env=env,
    )

    prompted = False
    buf = ""
    while True:
        ch = proc.stdout.read(1)
        if not ch:
            break
        buf += ch
        if ch == "\n":
            print(buf.rstrip("\n"), flush=True)
            buf = ""
        if ("确认回查" in buf or "[y/N]" in buf) and not prompted:
            prompted = True
            print("   ... cho checkout hien ra", flush=True)
            time.sleep(6)
            nodes = dump_ui()
            show(nodes)
            blob = " ".join((n["text"] or n["desc"]) for n in nodes)
            shot = HERE / ("checkout-%s.png" % stage)
            try:
                adb("shell", "screencap -p /sdcard/co.png")
                adb("pull", "/sdcard/co.png", str(shot))
                print("   [shot] %s" % shot, flush=True)
            except Exception as exc:
                print("   !! screenshot loi: %s" % exc, flush=True)

            # Chan an toan: neu thay gia Ultra that thi KHONG bam
            if "5.500.000" in blob or "5500000" in blob:
                print("   !! PHAT HIEN GIA ULTRA THAT -> khong bam, dong sheet", flush=True)
                btn = find(nodes, ("Đóng", "Hủy", "关闭", "取消", "Close", "✕"))
                if btn:
                    tap(btn)
                try:
                    proc.stdin.write("n\n")
                    proc.stdin.flush()
                except Exception:
                    pass
                continue

            btn = find(nodes, TAP_WORDS)
            if os.environ.get("PLAN_A_NO_TAP") == "1":
                print("   >> CHE DO KHONG TU BAM: cho nguoi dung bam 'Dang ky'", flush=True)
                flag = Path(os.environ.get("PLAN_A_FLAG", r"C:\Users\Amtia\Documents\deepseek-harness\default-workspace\planA_go.flag"))
                for _ in range(150):
                    if flag.exists():
                        print("   >> nhan duoc co = da bam, gui y", flush=True)
                        try:
                            flag.unlink()
                        except Exception:
                            pass
                        break
                    time.sleep(2)
            elif btn is None:
                print("   !! khong thay nut Dang ky", flush=True)
            else:
                tap(btn)
                time.sleep(8)
                nodes = dump_ui()
                show(nodes)
                again = find(nodes, CONFIRM_WORDS)
                if again is not None and find(nodes, TAP_WORDS) is None:
                    tap(again)
                    time.sleep(6)
                    nodes = dump_ui()
                    show(nodes)
            print("   ... tra loi y", flush=True)
            try:
                proc.stdin.write("y\n")
                proc.stdin.flush()
            except Exception as exc:
                print("   !! khong ghi duoc stdin: %s" % exc, flush=True)
    code = proc.wait()
    print(">> exit %s" % code, flush=True)
    return code


if __name__ == "__main__":
    stage = sys.argv[1] if len(sys.argv) > 1 else "initial"
    sys.exit(drive(stage))
