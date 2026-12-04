#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Plan A 环境自检与自动修复。

由 01_环境自检与修复.bat 调用。检查项：
  Python 版本、frida 16.x、adb、模拟器/真机连接、root、Play 商店、Google One、
  本地 Billing 9.1.0 模块、frida-server（可选预下载）、工作目录写权限。

能自动修的会直接修：frida 版本不对就装 16.x（含清华镜像回退）、
adb 找不到就按常见安装路径注册 ADB_PATH、设备没连上就自动 adb connect、
frida-server 缺失就按设备 ABI 预下载并推送。

用法：
  python plan_a_envcheck.py            只检查
  python plan_a_envcheck.py --fix      检查并自动修复
  python plan_a_envcheck.py --fix --prefetch-frida-server
"""

import argparse
import lzma
import os
import shutil
import subprocess
import sys
import tempfile
import time
import urllib.request
import zipfile
from pathlib import Path

BASE = Path(__file__).resolve().parent
REPORT_DIR = BASE / "multiline-ultra-report"
RUNTIME_DIR = BASE / ".runtime"
ENV_LOCAL = BASE / "_env.local.bat"
MODULE_APK = BASE / "modules" / "module_910.apk"

PKG_ONE = "com.google.android.apps.subscriptions.red"
PKG_PLAY = "com.android.vending"
FRIDA_SPEC = "frida>=16,<17"
FRIDA_MAJOR = 16

EMULATOR_PORTS = ("16384", "7555", "16416", "62001", "21503", "5555")

ADB_CANDIDATES = [
    os.environ.get("ADB_PATH", ""),
    os.path.expandvars(r"%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe"),
    r"E:\MuMu\MuMuPlayer\nx_main\adb.exe",
    r"E:\MuMu\MuMuPlayer\nx_device\12.0\shell\adb.exe",
    r"E:\MuMu\MuMuPlayer\nx_device\15.0\shell\adb.exe",
    r"C:\Program Files\Netease\MuMuPlayer-12.0\shell\adb.exe",
    r"C:\Program Files\Netease\MuMuPlayerGlobal-12.0\shell\adb.exe",
    r"C:\Program Files\Netease\MuMu\emulator\nemu\vmonitor\bin\adb_server.exe",
    r"C:\Program Files\Netease\MuMu\nx_main\adb.exe",
    r"C:\Program Files (x86)\Netease\MuMuPlayer-12.0\shell\adb.exe",
    r"C:\LDPlayer\LDPlayer9\adb.exe",
    r"C:\LDPlayer\LDPlayer4.0\adb.exe",
    r"C:\Program Files\Nox\bin\adb.exe",
    r"C:\Program Files (x86)\Nox\bin\adb.exe",
]

ADB = None
SERIAL = None
FAILS = []
WARNS = []


# --------------------------------------------------------------------------- 输出

def ok(msg):
    print("   [OK] %s" % msg, flush=True)


def warn(msg):
    print("   [!]  %s" % msg, flush=True)
    WARNS.append(msg)


def bad(msg):
    print("   [X]  %s" % msg, flush=True)
    FAILS.append(msg)


def note(msg):
    print("   ... %s" % msg, flush=True)


def head(msg):
    print("\n== %s ==" % msg, flush=True)


# --------------------------------------------------------------------------- 工具

def run(cmd, timeout=120):
    try:
        proc = subprocess.run(cmd, capture_output=True, timeout=timeout)
        return (
            proc.returncode,
            proc.stdout.decode("utf-8", "ignore").strip(),
            proc.stderr.decode("utf-8", "ignore").strip(),
        )
    except FileNotFoundError:
        return 127, "", "命令不存在：%s" % cmd[0]
    except subprocess.TimeoutExpired:
        return 124, "", "命令超时：%s" % " ".join(cmd)
    except Exception as exc:  # noqa: BLE001
        return 1, "", str(exc)


def sh(*args, timeout=60):
    if not ADB:
        return ""
    cmd = [ADB] + (["-s", SERIAL] if SERIAL else []) + list(args)
    code, out, _err = run(cmd, timeout=timeout)
    return out if code == 0 else ""


# --------------------------------------------------------------------------- 各项检查

def check_python():
    head("Python")
    version = "%d.%d.%d" % sys.version_info[:3]
    if sys.version_info < (3, 9):
        bad("Python %s 过低（需要 3.9+）：%s" % (version, sys.executable))
        return False
    ok("Python %s（%s）" % (version, sys.executable))
    if "WindowsApps" in sys.executable:
        warn("当前用的是应用商店占位 Python，建议换成本机安装版；若 frida 装不上可改 PATH 顺序")
    return True


def frida_version():
    code, out, _err = run([sys.executable, "-c", "import frida;print(frida.__version__)"], timeout=120)
    if code != 0 or not out:
        return ""
    return out.splitlines()[-1].strip()


def install_frida():
    spec = FRIDA_SPEC
    variants = [
        ([], "默认源"),
        (["-i", "https://pypi.tuna.tsinghua.edu.cn/simple"], "清华镜像"),
        (["-i", "https://mirrors.aliyun.com/pypi/simple/"], "阿里云镜像"),
    ]
    for extra, label in variants:
        note("pip install %s（%s）" % (spec, label))
        code, out, err = run(
            [sys.executable, "-m", "pip", "install", "--disable-pip-version-check"] + extra + [spec],
            timeout=1800,
        )
        if code == 0:
            ok("frida 安装完成（%s）" % label)
            return True
        tail = (err or out).splitlines()[-3:]
        warn("安装失败（%s）：%s" % (label, " / ".join(tail)))
    return False


def check_frida(fix):
    head("frida（电脑端）")
    version = frida_version()
    if version and version.split(".")[0] == str(FRIDA_MAJOR):
        ok("frida %s，符合 requirements（16.x）" % version)
        return version
    if version:
        bad("当前 frida %s 不匹配（脚本要求 16.x，frida-server 版本必须与电脑端完全一致）" % version)

        if fix:
            if install_frida():
                version = frida_version()
                if version and version.split(".")[0] == str(FRIDA_MAJOR):
                    ok("已修复为 frida %s" % version)
                    return version
        return ""
    bad("没有安装 frida（pip 里找不到）")
    if fix:
        if install_frida():
            version = frida_version()
            if version and version.split(".")[0] == str(FRIDA_MAJOR):
                ok("已安装 frida %s" % version)
                return version
            bad("装上了但不是 16.x：%s" % (version or "未知"))
            return ""
    return ""


def find_adb():
    global ADB
    head("adb")
    found = ""
    which = shutil.which("adb")
    if which and Path(which).is_file():
        code, _out, _err = run([which, "version"], timeout=20)
        if code == 0:
            found = which
    if not found:
        for candidate in ADB_CANDIDATES:
            if not candidate:
                continue
            path = Path(candidate)
            if not path.is_file():
                continue
            code, _out, _err = run([str(path), "version"], timeout=20)
            if code == 0:
                found = str(path)
                break
    if not found:
        bad("找不到可用的 adb.exe；请安装 Android platform-tools 或 MuMu 自带 adb")
        return ""
    ADB = found
    ok("adb：%s" % found)
    if "MuMu" in found:
        warn("当前用的是 MuMu 自带 adb，个别机器会与自带服务端口冲突；有 platform-tools 时优先用它")
    run([ADB, "start-server"], timeout=60)
    return found


def pick_device(fix):
    global SERIAL
    head("设备连接")
    out = sh("devices", timeout=30)
    lines = [line for line in out.splitlines()[1:] if "\tdevice" in line]
    if not lines and fix:
        for port in EMULATOR_PORTS:
            note("尝试 adb connect 127.0.0.1:%s" % port)
            run([ADB, "connect", "127.0.0.1:%s" % port], timeout=15)
        out = sh("devices", timeout=30)
        lines = [line for line in out.splitlines()[1:] if "\tdevice" in line]
    if not lines:
        bad("没有检测到设备：先启动 MuMu，并在设置里开启「ADB 调试」与「ROOT 权限」")
        return False
    serials = [line.split("\t")[0] for line in lines]
    SERIAL = serials[0]
    ok("设备：%s（共 %d 个：%s）" % (SERIAL, len(serials), ", ".join(serials)))
    if len(serials) > 1:
        warn("检测到多个设备，脚本会用第一个 %s；只留一个能避免选错机器" % SERIAL)
    return True


def check_root():
    head("ROOT 权限")
    uid = sh("shell", "id", timeout=20)
    if "uid=0" not in uid:
        sh("root", timeout=25)
        time.sleep(2)
        uid = sh("shell", "id", timeout=20)
    if "uid=0" not in uid:
        uid = sh("shell", "su -c id", timeout=20)
    if "uid=0" in uid:
        ok("已获得 root：%s" % uid.split(" ")[0])
        return True
    bad("设备没有 root：MuMu 设置 → 其他设置 → 开启 ROOT，然后重启模拟器")
    return False


def check_packages():
    head("Play 商店 / Google One")
    have = sh("shell", "pm list packages", timeout=60)
    if PKG_PLAY in have:
        ok("Play 商店 %s 已安装" % PKG_PLAY)
    else:
        bad("缺少 Play 商店 %s：需要带 GMS 的镜像，普通镜像无法登录 Google 账号" % PKG_PLAY)
    if PKG_ONE in have:
        ok("Google One %s 已安装" % PKG_ONE)
    else:
        bad(
            "缺少 Google One %s —— 脚本拉起的就是它，没装会直接失败；"
            "先在设备 Play 商店里安装「Google One」再跑" % PKG_ONE
        )
        return False
    if sh("shell", "pidof %s" % PKG_PLAY, timeout=20):
        ok("Play 商店进程在跑")
    else:
        warn("Play 商店当前没在运行；脚本会自动拉起，若失败请手动打开一次")
    return True


def check_module():
    head("Billing 9.1.0 模块")
    if not MODULE_APK.is_file():
        bad("本地模块缺失：%s" % MODULE_APK)
        return False
    size = MODULE_APK.stat().st_size
    try:
        with zipfile.ZipFile(MODULE_APK) as archive:
            broken = archive.testzip()
        if broken:
            bad("模块 APK 内部损坏：%s" % broken)
            return False
    except Exception as exc:  # noqa: BLE001
        bad("模块 APK 无法解析：%s" % exc)
        return False
    ok("modules/module_910.apk 完好（%d 字节）" % size)
    return True


def device_abi():
    abi = sh("shell", "getprop ro.product.cpu.abi", timeout=20).strip()
    return abi or "arm64-v8a"


def prefetch_frida_server(version):
    head("frida-server（设备端，可选预下载）")
    if not version or not ADB or not SERIAL:
        warn("跳过：需要 frida 版本与设备连接都正常")
        return False
    remote = "/data/local/tmp/frida-server-%s" % version
    if sh("shell", "ls %s 2>/dev/null" % remote, timeout=20):
        ok("设备已有 %s，无需下载" % remote)
        return True
    abi = device_abi()
    arch = {
        "arm64-v8a": "arm64",
        "armeabi-v7a": "arm",
        "armeabi": "arm",
        "x86_64": "x86_64",
        "x86": "x86",
    }.get(abi, "arm64")
    url = (
        "https://github.com/frida/frida/releases/download/%s/"
        "frida-server-%s-android-%s.xz" % (version, version, arch)
    )
    RUNTIME_DIR.mkdir(parents=True, exist_ok=True)
    packed = RUNTIME_DIR / ("frida-server-%s.xz" % version)
    raw = RUNTIME_DIR / ("frida-server-%s" % version)
    if not raw.is_file():
        note("下载 %s" % url)
        try:
            with urllib.request.urlopen(url, timeout=180) as response, open(packed, "wb") as target:
                target.write(response.read())
            with lzma.open(packed, "rb") as source, open(raw, "wb") as target:
                target.write(source.read())
            packed.unlink(missing_ok=True)
            ok("已下载并解压（%d 字节）" % raw.stat().st_size)
        except Exception as exc:  # noqa: BLE001
            bad("下载失败：%s（可挂代理后重试，或手动把 frida-server 放到 %s）" % (exc, remote))
            return False
    code, out, err = run([ADB, "-s", SERIAL, "push", str(raw), remote], timeout=180)
    if code != 0:
        bad("推送到设备失败：%s" % (err or out))
        return False
    sh("shell", "chmod 755 %s" % remote, timeout=30)
    ok("已推送 %s（%s / %s）" % (remote, abi, arch))
    return True


def check_dirs():
    head("工作目录")
    try:
        REPORT_DIR.mkdir(parents=True, exist_ok=True)
        probe = REPORT_DIR / ".write-probe"
        probe.write_text("ok", encoding="utf-8")
        probe.unlink()
        ok("状态目录可写：%s" % REPORT_DIR)
    except Exception as exc:  # noqa: BLE001
        bad("工作目录不可写（%s）：请把整个文件夹移到桌面或 D 盘再运行" % exc)
        return False
    ok("程序目录：%s" % BASE)
    return True


def write_env_local(adb_path):
    if not adb_path:
        return
    try:
        content = (
            "@echo off\n"
            "rem generated by plan_a_envcheck.py - do not edit (ASCII only on purpose)\n"
            'set "ADB_PATH=%s"\n' % adb_path
        )
        # newline="\r\n" 让 cmd 拿到标准 CRLF，同时避免文本模式把 \n 翻倍
        with open(ENV_LOCAL, "w", encoding="utf-8", newline="\r\n") as handle:
            handle.write(content)
        ok("已写入 %s（其他 bat 会复用这个 adb 路径）" % ENV_LOCAL.name)
    except Exception as exc:  # noqa: BLE001
        warn("写 _env.local.bat 失败：%s" % exc)


def check_pip_health():
    head("pip 可用性")
    code, out, _err = run([sys.executable, "-m", "pip", "--version"], timeout=120)
    if code == 0:
        ok(out.splitlines()[0])
        return True
    warn("pip 不可用；frida 装不上时可先修复 pip：%s -m ensurepip --upgrade" % sys.executable)
    return False


# --------------------------------------------------------------------------- 主流程

def main(argv=None):
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass

    parser = argparse.ArgumentParser(description="Plan A 环境自检与修复")
    parser.add_argument("--fix", action="store_true", help="自动修复能修的项目")
    parser.add_argument("--prefetch-frida-server", action="store_true", help="预下载并推送 frida-server")
    parser.add_argument("--skip-device", action="store_true", help="只检查电脑端，不连接设备")
    args = parser.parse_args(argv)

    print("=" * 64)
    print("  Plan A 环境自检%s" % ("（自动修复模式）" if args.fix else "（只检查）"))
    print("=" * 64)

    check_python()
    check_pip_health()
    version = check_frida(args.fix)
    adb_path = find_adb()
    check_dirs()
    check_module()
    write_env_local(adb_path)

    if args.skip_device:
        warn("已跳过设备检查（--skip-device）")
    elif adb_path and pick_device(args.fix):
        check_root()
        check_packages()
        if args.prefetch_frida_server:
            prefetch_frida_server(version)
        else:
            if version and not sh("shell", "ls /data/local/tmp/frida-server-%s 2>/dev/null" % version, timeout=20):
                note("设备还没有 frida-server（首次运行脚本时会自动下载，约十几 MB）")

    print("\n" + "=" * 64)
    if FAILS:
        print("  未通过 %d 项：" % len(FAILS))
        for item in FAILS:
            print("   - %s" % item)
        print("\n  修完上面几项后再跑一次本自检；全部 [OK] 再开始下单。")
        return 1
    if WARNS:
        print("  通过，但有以下提醒 %d 项：" % len(WARNS))
        for item in WARNS:
            print("   - %s" % item)
    print("  环境就绪。下一步：先跑 02 只读查询，确认能读到自己账号的 Offer 和订阅。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
