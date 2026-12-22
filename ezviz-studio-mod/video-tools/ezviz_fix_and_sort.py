#!/usr/bin/env python3
"""
EZVIZ / Hikvision Camera Video Audio Fixer & Chronological Sorter
- Fixes missing audio in MPC-HC / VLC / PotPlayer caused by stray pre-PSM 0xC0 packet
  before the first MPEG-PS Pack Header (00 00 01 BA).
- Sorts & renames clips chronologically using the embedded Hikvision PSM wall-clock
  timestamp and 90 kHz SCR duration (not download time).
- Updates Windows Date Created / Date Modified to match the real recording start time.
- 100% idempotent: safe to re-run whenever new videos are added to a folder.
"""

import ctypes
import datetime
import os
import re
import shutil
import sys


PREFIX_RE = re.compile(
    r"^\d{2,3}_\d{4}-\d{2}-\d{2}_\d{2}h\d{2}m\d{2}s-\d{2}h\d{2}m\d{2}s_(.+)$"
)


def parse_scr(b: bytes) -> int:
    b0, b1, b2, b3, b4, _ = b[0], b[1], b[2], b[3], b[4], b[5]
    return (
        (((b0 >> 3) & 0x07) << 30)
        | ((b0 & 0x03) << 28)
        | (b1 << 20)
        | (((b2 >> 3) & 0x1F) << 15)
        | ((b2 & 0x03) << 13)
        | (b3 << 5)
        | ((b4 >> 3) & 0x1F)
    )


def parse_hik_psm_time(buf: bytes):
    idx = buf.find(b"\x00\x00\x01\xbc")
    if idx == -1:
        return None
    hk = buf.find(b"\x48\x4b\x01\x00", idx, idx + 32)
    if hk == -1 or hk + 10 > len(buf):
        return None
    val = int.from_bytes(buf[hk + 4 : hk + 10], "big")
    yr = ((val >> 40) & 0xFF) + 2000
    mo = (val >> 36) & 0x0F
    dy = (val >> 31) & 0x1F
    hr = (val >> 26) & 0x1F
    mi = (val >> 20) & 0x3F
    sc = (val >> 14) & 0x3F
    ms = (val >> 4) & 0x3FF
    try:
        return datetime.datetime(yr, mo, dy, hr, mi, sc) + datetime.timedelta(
            milliseconds=ms
        )
    except ValueError:
        return None


def set_win_file_times(path: str, dt_local: datetime.datetime) -> None:
    if os.name != "nt":
        ts = dt_local.timestamp()
        os.utime(path, (ts, ts))
        return
    ts = dt_local.timestamp()
    ft_val = int((ts + 11644473600) * 10_000_000)

    class FILETIME(ctypes.Structure):
        _fields_ = [
            ("dwLowDateTime", ctypes.c_uint32),
            ("dwHighDateTime", ctypes.c_uint32),
        ]

    ft = FILETIME(ft_val & 0xFFFFFFFF, (ft_val >> 32) & 0xFFFFFFFF)
    k32 = ctypes.windll.kernel32
    h = k32.CreateFileW(path, 0x0100, 7, None, 3, 0, None)
    if h in (-1, 0):
        raise OSError(f"CreateFileW failed for {path}, err={ctypes.GetLastError()}")
    try:
        if not k32.SetFileTime(h, ctypes.byref(ft), None, ctypes.byref(ft)):
            raise OSError(f"SetFileTime failed for {path}, err={ctypes.GetLastError()}")
    finally:
        k32.CloseHandle(h)


def fix_pre_psm_audio(path: str) -> int:
    """Trim stray pre-header bytes before the first 00 00 01 BA pack header."""
    with open(path, "rb") as f:
        head = f.read(8192)
    iba = head.find(b"\x00\x00\x01\xba")
    ibc = head.find(b"\x00\x00\x01\xbc")
    ic0 = head.find(b"\x00\x00\x01\xc0")
    if iba > 0 and ibc > iba and ic0 != -1 and ic0 < ibc:
        st = os.stat(path)
        tmp = path + ".fixing.tmp"
        try:
            with open(path, "rb") as src, open(tmp, "wb") as dst:
                src.seek(iba)
                shutil.copyfileobj(src, dst, 4 * 1024 * 1024)
            os.replace(tmp, path)
            os.utime(path, (st.st_atime, st.st_mtime))
            return iba
        except Exception:
            if os.path.exists(tmp):
                os.unlink(tmp)
            raise
    return 0


def original_stem(filename: str) -> str:
    stem = os.path.splitext(filename)[0]
    m = PREFIX_RE.match(stem)
    return m.group(1) if m else stem


def process_folder(folder: str, sort_and_rename: bool = True) -> None:
    folder = os.path.abspath(folder)
    mp4s = sorted(
        f
        for f in os.listdir(folder)
        if f.lower().endswith(".mp4") and os.path.isfile(os.path.join(folder, f))
    )
    if not mp4s:
        print(f"[SKIP] Khong co file .mp4 nao trong: {folder}")
        return

    print(f"\n=== Xu ly thu muc: {folder} ({len(mp4s)} file) ===")

    # 1. Fix audio headers
    fixed_count = 0
    for fn in mp4s:
        p = os.path.join(folder, fn)
        trimmed = fix_pre_psm_audio(p)
        if trimmed:
            fixed_count += 1
            print(f"  [FIX AM THANH] Cat {trimmed} byte du dau file: {fn}")
    if fixed_count == 0:
        print("  [AM THANH] Tat ca file deu da chuan header, khong can cat.")
    else:
        print(f"  [AM THANH] Da sua xong {fixed_count}/{len(mp4s)} file bi mat tieng.")

    if not sort_and_rename:
        return

    # 2. Parse embedded recording timestamps
    items = []
    skipped = []
    for fn in mp4s:
        p = os.path.join(folder, fn)
        sz = os.path.getsize(p)
        with open(p, "rb") as f:
            head = f.read(65536)
            f.seek(max(0, sz - 262144))
            tail = f.read(262144)
        i1 = head.find(b"\x00\x00\x01\xba")
        dt_start = parse_hik_psm_time(head)
        if i1 == -1 or dt_start is None:
            skipped.append(fn)
            continue
        scr0 = parse_scr(head[i1 + 4 : i1 + 10])
        i2 = tail.rfind(b"\x00\x00\x01\xba")
        scr1 = parse_scr(tail[i2 + 4 : i2 + 10]) if i2 != -1 else scr0
        dur = max(0.0, (scr1 - scr0) / 90000.0)
        dt_end = dt_start + datetime.timedelta(seconds=dur)
        items.append(
            {
                "orig": fn,
                "path": p,
                "stem": original_stem(fn),
                "scr0": scr0,
                "dur": dur,
                "dt_start": dt_start,
                "dt_end": dt_end,
            }
        )

    if skipped:
        print(f"  [BO QUA] {len(skipped)} file khong phai dinh dang Hikvision/EZVIZ MPEG-PS: {skipped}")
    if not items:
        return

    # Sort by date + start timestamp + hardware SCR clock
    items.sort(key=lambda x: (x["dt_start"].date(), int(x["dt_start"].timestamp()), x["scr0"]))
    pad = max(2, len(str(len(items))))

    # Compute target names
    renames = []
    for idx, it in enumerate(items, 1):
        s_str = it["dt_start"].strftime("%Y-%m-%d_%Hh%Mm%Ss")
        e_str = it["dt_end"].strftime("%Hh%Mm%Ss")
        new_name = f"{idx:0{pad}d}_{s_str}-{e_str}_{it['stem']}.mp4"
        new_path = os.path.join(folder, new_name)
        it["new_name"] = new_name
        it["new_path"] = new_path
        if it["path"] != new_path:
            renames.append(it)

    # Safe 2-phase rename to avoid collisions when indices shift
    if renames:
        tmp_map = []
        for idx, it in enumerate(renames):
            tmp_path = os.path.join(folder, f"__ezviz_sort_tmp_{idx}_{os.getpid()}.mp4")
            os.rename(it["path"], tmp_path)
            tmp_map.append((tmp_path, it))
        for tmp_path, it in tmp_map:
            os.rename(tmp_path, it["new_path"])
        print(f"  [XEP THU TU] Da doi ten {len(renames)}/{len(items)} file theo gio quay thuc te.")
    else:
        print(f"  [XEP THU TU] {len(items)}/{len(items)} file da dung thu tu va ten chuan.")

    # Always ensure Windows Created/Modified timestamps match recording start time
    for idx, it in enumerate(items, 1):
        set_win_file_times(it["new_path"], it["dt_start"])
        m, s = divmod(int(round(it["dur"])), 60)
        print(
            f"    {idx:0{pad}d}. {it['dt_start'].strftime('%Y-%m-%d %H:%M:%S')} -> "
            f"{it['dt_end'].strftime('%H:%M:%S')} ({m:02d}m{s:02d}s) | {it['new_name']}"
        )


def main():
    args = [a for a in sys.argv[1:] if a.strip()]
    fix_only = "--fix-only" in args
    targets = [a for a in args if a != "--fix-only"]

    if not targets:
        print("Cach dung:")
        print("  1. Keo-tha THU MUC chua video .mp4 vao file FIX_VA_XEP_VIDEO.bat")
        print("  2. Hoac nhap duong dan thu muc ngay ben duoi roi bam Enter:")
        raw = input("\nNhap duong dan thu muc (vd: F:\\camera\\quay\\old): ").strip().strip('"')
        if not raw:
            print("Chua nhap thu muc. Thoat.")
            return
        targets = [raw]

    for t in targets:
        if os.path.isfile(t):
            trimmed = fix_pre_psm_audio(t)
            if trimmed:
                print(f"[FIX AM THANH] Da cat {trimmed} byte du dau file: {t}")
            else:
                print(f"[OK] File da chuan am thanh: {t}")
        elif os.path.isdir(t):
            process_folder(t, sort_and_rename=not fix_only)
        else:
            print(f"[LOI] Khong tim thay duong dan: {t}")


if __name__ == "__main__":
    main()
