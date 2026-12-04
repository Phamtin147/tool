"""Plan A 中文多账号菜单，由 ASCII 批处理启动器调用。"""

import os
import re
import subprocess
import sys
from pathlib import Path

from multiline_ultra import configure_console

STAGES = {
    "1": "inspect",
    "2": "auto",
    "3": "initial",
    "4": "add-ultra",
    "5": "strip-base",
}


def main():
    configure_console()
    if os.name == "nt":
        os.system("title Plan A 多账号下单")
    base = Path(__file__).resolve().parent
    print("=" * 60)
    print("  30GB + Gmail → 30GB + AI Ultra → AI Ultra")
    print("  仅手动确认，脚本不会自动点击订阅")
    print("=" * 60)
    print("\n  1. 查看 Offer 和当前订阅（只读）")
    print("  2. 执行完整三阶段")
    print("  3. 从第 1 步继续")
    print("  4. 从第 2 步继续")
    print("  5. 从第 3 步继续")
    print("  0. 退出\n")
    try:
        alias = input("请输入当前账号别名（字母/数字/_/-）：").strip()
        if not re.fullmatch(r"[A-Za-z0-9_-]+", alias):
            print("别名无效，只能使用字母、数字、下划线和短横线，且不能为空。")
            return 1
        choice = input("请选择 [0-5]：").strip()
        if choice == "0":
            print("已取消。")
            return 0
        if choice not in STAGES:
            print("无效选择，请输入 0-5。")
            return 1
        state = Path("multiline-ultra-report") / (alias + ".json")
        print("状态文件：%s" % state)
        command = [
            sys.executable,
            str(base / "multiline_ultra.py"),
            "--stage", STAGES[choice],
            "--state", str(state),
        ]
        return subprocess.call(command, cwd=str(base))
    except (EOFError, KeyboardInterrupt):
        print("\n已取消。")
        return 130
    finally:
        if sys.stdin.isatty():
            try:
                input("\n按回车键退出…")
            except (EOFError, KeyboardInterrupt):
                pass


if __name__ == "__main__":
    sys.exit(main())
