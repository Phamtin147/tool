#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Plan A 中文前端。

所有中文提示、别名询问、结果解释都在这里输出；.bat 只做三件事：
提权、调用本文件、pause。这样 .bat 可以保持纯 ASCII，不会出现
cmd 在 UTF-8 代码页下按块解码、把半句中文当成命令执行的问题。

用法：
  python plan_a_launcher.py --stage menu
  python plan_a_launcher.py --stage envcheck
  python plan_a_launcher.py --stage inspect | auto | initial | add-ultra | strip-base
  python plan_a_launcher.py --stage selftest
  python plan_a_launcher.py --stage cleanup
  python plan_a_launcher.py --stage docs
"""

import argparse
import os
import re
import subprocess
import sys
import zipfile
from pathlib import Path

BASE = Path(__file__).resolve().parent
REPORT = BASE / "multiline-ultra-report"
MAIN = BASE / "multiline_ultra.py"
MENU = BASE / "plan_a_menu.py"
ENVCHECK = BASE / "plan_a_envcheck.py"
MODULE_APK = BASE / "modules" / "module_910.apk"
GUIDE = BASE / "使用说明.md"

ALIAS_RULE = r"[A-Za-z0-9_-]+"
DEFAULT_ALIAS = "acc1"


def console():
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass


def rule(char="=", width=64):
    print(char * width)


def banner(title, lines=()):
    rule()
    print("  " + title)
    if lines:
        rule("-", 64)
        for line in lines:
            print("  " + line)
    rule()


def existing_states():
    if not REPORT.is_dir():
        return []
    return sorted(path.name for path in REPORT.glob("*.json"))


def run_py(args):
    # 子进程直接写自己的 stdout，先把本进程缓冲刷出去，保证输出顺序不乱
    try:
        sys.stdout.flush()
        sys.stderr.flush()
    except (AttributeError, ValueError):
        pass
    rc = subprocess.call([sys.executable] + [str(item) for item in args], cwd=str(BASE))
    try:
        sys.stdout.flush()
    except (AttributeError, ValueError):
        pass
    return rc


def ask_alias(require_existing=False):
    """别名 = 给账号起的短代号，只用于区分状态文件。"""
    print("  什么是别名：给这个 Google 账号起一个短代号，只用来区分状态文件。")
    print("    例子：acc1、acc2、work-01 —— 只能用字母、数字、下划线、短横线。")
    print("    同一个账号续跑要沿用同一个别名；换账号就换一个新别名。")
    print("    直接回车 = 用默认别名 %s。" % DEFAULT_ALIAS)
    names = existing_states()
    if names:
        print("  已有状态文件：%s" % "、".join(names))
    else:
        print("  目前还没有任何状态文件（说明这个目录还没跑过下单步骤）。")
    print()

    for _ in range(3):
        try:
            answer = input("请输入别名：").strip()
        except EOFError:
            answer = ""
        if not answer:
            answer = DEFAULT_ALIAS
            print("  (回车 -> 使用默认别名 %s)" % answer)
        if re.fullmatch(ALIAS_RULE, answer):
            state = REPORT / (answer + ".json")
            if require_existing and not state.is_file():
                print("  [X] 找不到 %s ，这个别名还没跑过上一步，或者别名打错了。" % state.name)
                print("      请先完成上一步，或换回上一步用过的别名。")
                return ""
            return answer
        print("  [!] 别名只能用字母、数字、下划线、短横线，且不能为空，请重新输入。")
    print("  [X] 连续输错，已退出。")
    return ""


# --------------------------------------------------------------------------- 各阶段

def stage_envcheck():
    banner("01 环境自检与修复", [
        "检查 Python / frida / adb / 设备 / ROOT / Play 商店 / Google One / Billing 模块",
        "能自动修的会直接修：frida 版本、ADB_PATH、frida-server 预下载、状态目录",
    ])
    rc = run_py([ENVCHECK, "--fix", "--prefetch-frida-server"])
    print()
    if rc == 0:
        print("  [OK] 环境就绪。建议下一步：跑 02 只读查询，确认能读到 Offer 与订阅。")
    else:
        print("  [!] 还有项目没通过，按上面每条 [X] 的提示处理，然后再跑一次本文件。")
    return rc


def stage_selftest():
    banner("07 离线自检（完全不碰手机）", [
        "单元测试 + 语法编译 + Billing 模块 APK 完整性",
        "换电脑、改过 py、怀疑压缩包下载不完整时先跑这个",
    ])
    print("[1/3] 单元测试")
    rc = run_py(["-m", "unittest", "discover", "-s", "tests", "-v"])
    if rc != 0:
        print("\n  [X] 单元测试没通过，说明代码文件被改动或损坏了。")
        return rc

    print("\n[2/3] 语法编译")
    rc = run_py(["-m", "py_compile", "multiline_ultra.py", "plan_a_device.py",
                 "plan_a_menu.py", "plan_a_envcheck.py", "plan_a_launcher.py"])
    if rc != 0:
        print("\n  [X] 语法编译失败，看上面的文件名和行号。")
        return rc
    print("      [OK] 五个 py 全部编译通过")

    print("\n[3/3] Billing 模块 APK 完整性")
    if not MODULE_APK.is_file():
        print("  [X] 缺少 %s" % MODULE_APK)
        return 1
    try:
        with zipfile.ZipFile(MODULE_APK) as archive:
            broken = archive.testzip()
    except Exception as exc:  # noqa: BLE001
        print("  [X] APK 无法解析：%s" % exc)
        return 1
    if broken:
        print("  [X] APK 内部条目损坏：%s" % broken)
        return 1
    print("      [OK] modules/module_910.apk 完好（%d 字节）" % MODULE_APK.stat().st_size)

    print()
    print("  [OK] 离线自检全部通过。设备侧问题请跑 01_环境自检与修复.bat。")
    return 0


def stage_cleanup():
    banner("99 清理与收尾", [
        "停掉设备端 frida 进程、删 /data/local/tmp 下的临时 library.db、清本机缓存",
        "不会删状态文件（multiline-ultra-report\\*.json 保留）",
        "什么时候用：上次脚本被强杀、报 frida-server 启动失败、想重新开一轮干净流程",
    ])
    import plan_a_envcheck as env

    adb = env.find_adb()
    if adb:
        env.ADB = adb
        env.SERIAL = None
        code, out, _err = env.run([adb, "devices"], timeout=30)
        serials = []
        if code == 0:
            for line in out.splitlines()[1:]:
                parts = line.split()
                if len(parts) >= 2 and parts[1] == "device":
                    serials.append(parts[0])
        if not serials:
            print("  [!] 没检测到在线设备，跳过设备侧清理。")
        for serial in serials:
            print("  设备 %s" % serial)
            env.run([adb, "-s", serial, "shell",
                     "ps -A | grep frida | awk '{print $2}' | xargs -r kill -9"], timeout=30)
            env.run([adb, "-s", serial, "shell",
                     "rm -f /data/local/tmp/plan_a_library_live.db"], timeout=30)
            print("      [OK] 已杀 frida 进程、删除临时 library.db")
    else:
        print("  [!] 没找到 adb，只清理本机缓存。")

    print()
    print("  本机缓存清理：")
    import shutil as _shutil
    for path in (BASE / "__pycache__", BASE / "tests" / "__pycache__"):
        _shutil.rmtree(path, ignore_errors=True)
    for name in ("library-live.db",):
        target = REPORT / name
        if target.exists():
            target.unlink()
    print("      [OK] __pycache__、本地 library-live.db 已清理（.runtime 缓存保留）")
    print()
    names = existing_states()
    print("  保留下来的状态文件：%s" % ("、".join(names) if names else "（无）"))
    print()
    print("  [OK] 清理完成。")
    return 0


def stage_docs():
    if not GUIDE.is_file():
        print("  [X] 找不到 使用说明.md，请确认整个文件夹是完整解压出来的。")
        return 1
    try:
        os.startfile(str(GUIDE))  # type: ignore[attr-defined]
    except Exception as exc:  # noqa: BLE001
        print("  [!] 自动打开失败（%s），手动打开这个文件即可：%s" % (exc, GUIDE))
        return 1
    print("  已用默认程序打开 使用说明.md")
    return 0


def stage_menu():
    banner("Plan A 主菜单", [
        "30GB + Gmail → 30GB + AI Ultra → AI Ultra",
        "只会拉起 Play 收银台，不会自动点订阅",
    ])
    return run_py([MENU])


def stage_inspect():
    banner("02 只读查询：Offer 列表 + 当前订阅", [
        "不下单、不拉起收银台，只是看一眼",
        "能列出 Offer，就说明设备、ROOT、frida、Billing 模块全通了",
    ])
    rc = run_py([MAIN, "--stage", "inspect", "--state", REPORT / "_inspect.json"])
    print()
    if rc == 0:
        print("  [OK] 查询完成。要开始下单：全新账号走 04 → 05 → 06，或直接用 03。")
    else:
        print("  [!] 查询失败。常见原因：")
        print("      - 模拟器没装 Google One，或没登录目标账号")
        print("      - MuMu 没开 ROOT / frida-server 被杀软拦了")
        print("      - Play 商店版本太旧，拿不到 Billing 9.1.0 的 Offer")
        print("      先跑 01_环境自检与修复.bat 看是哪一项没过。")
    return rc


STAGE_TEXT = {
    "initial": {
        "title": "04 第一步：下 30GB + Gmail Add On",
        "lines": [
            "收银台会带上：g1.30gb + g1.workspace_addon",
            "核对要点：30GB 与 Gmail Add On 各自的今日应付、优惠、后续总价",
            "确认并购买后回到窗口输入 y，脚本才回查订单并写状态",
            "只在「全新账号、还没有任何 Google One 订阅」时用这一步",
        ],
        "prompt": "请输入这个账号的别名（第一次给它起名，比如 acc1）：",
    },
    "add-ultra": {
        "title": "05 第二步：保留 30GB，把 Gmail 换成 AI Ultra",
        "lines": [
            "收银台会带上：保留 g1.30gb + 用 g1.ai.pro 替换 g1.workspace_addon",
            "替换模式 WITHOUT_PRORATION（Item 级替换，不按比例折算）",
            "核对要点：30GB 仍在、Gmail 被替换、Ultra 生效时间、今日合计、后续总价",
            "前提：同一个别名已经跑完 04，状态里有 30GB+Gmail 的 purchaseToken",
        ],
        "prompt": "请输入别名（必须和 04 用的完全相同）：",
    },
    "strip-base": {
        "title": "06 第三步：移除 30GB，最终只留 AI Ultra",
        "lines": [
            "收银台只带 g1.ai.pro（旧 30GB 按 WITHOUT_PRORATION 移除）",
            "核对要点：30GB 被移除、今日合计、后续价格、生效日期",
            "完成后到 Play 订阅页确认「下次付款金额只包含 Ultra」",
            "前提：同一个别名已经跑完 05，状态里是 30GB+Ultra",
        ],
        "prompt": "请输入别名（必须和 05 用的完全相同）：",
    },
    "auto": {
        "title": "03 完整三阶段：30GB+Gmail → 30GB+Ultra → 仅 Ultra",
        "lines": [
            "连续跑 initial → add-ultra → strip-base",
            "每一步都会拉起收银台，等你人工核对并购买后按 y 回查，三步之间会停两次",
            "脚本不会自己点订阅；前提是账号当前没有任何 Google One 订阅",
        ],
        "prompt": "请输入这个账号的别名（起步阶段，比如 acc1）：",
    },
}


def run_stage(stage):
    text = STAGE_TEXT[stage]
    banner(text["title"], text["lines"])
    print()
    print(text["prompt"])

    need_exist = stage in ("add-ultra", "strip-base")
    alias = ask_alias(require_existing=need_exist)
    if not alias:
        return 1
    state = REPORT / (alias + ".json")
    if stage == "initial" and state.is_file():
        print("  [!] 这个别名已有状态文件，重跑 initial 会覆盖最新 token：%s" % state.name)
    print("  状态文件：multiline-ultra-report\\%s.json" % alias)
    print()

    rc = run_py([MAIN, "--stage", stage, "--state", state])
    print()
    if rc == 0:
        if stage == "auto":
            print("  [OK] 三个阶段都回查并保存完成。")
            print("       最后去 Play 订阅页确认：下次付款金额只包含 Ultra。")
        elif stage == "initial":
            print("  [OK] 第一步完成。下一步：05_第二步_换成Ultra.bat，用同一个别名 %s。" % alias)
        elif stage == "add-ultra":
            print("  [OK] 第二步完成。下一步：06_第三步_去掉30GB只留Ultra.bat，用同一个别名 %s。" % alias)
        elif stage == "strip-base":
            print("  [OK] 第三步完成，这个账号的 Plan A 全流程结束。")
    elif rc == 2:
        print("  [!] 你在收银台没有输入 y，主动停止了。")
        print("      已经买完的部分已经记录，可以接着用 05 / 06 续跑，别名仍是 %s。" % alias)
    else:
        print("  [!] 退出码 %d，没有回查到符合本阶段的新订单，不会进入下一步。" % rc)
        if stage == "strip-base":
            print("      30GB 的移除有可能要到期才生效：先在 Play 订阅页截图留档，生效后再跑一次本文件。")
        else:
            print("      状态与阶段不匹配时，说明上一步没跑完或别名换了；回上一步用同一别名重跑。")
    return rc


STAGES = {
    "menu": stage_menu,
    "envcheck": stage_envcheck,
    "inspect": stage_inspect,
    "auto": lambda: run_stage("auto"),
    "initial": lambda: run_stage("initial"),
    "add-ultra": lambda: run_stage("add-ultra"),
    "strip-base": lambda: run_stage("strip-base"),
    "selftest": stage_selftest,
    "cleanup": stage_cleanup,
    "docs": stage_docs,
}


def main(argv=None):
    console()
    parser = argparse.ArgumentParser(description="Plan A 中文前端")
    parser.add_argument("--stage", required=True, choices=sorted(STAGES))
    args = parser.parse_args(argv)
    try:
        return STAGES[args.stage]()
    except KeyboardInterrupt:
        print("\n  已中断。")
        return 130


if __name__ == "__main__":
    sys.exit(main())
