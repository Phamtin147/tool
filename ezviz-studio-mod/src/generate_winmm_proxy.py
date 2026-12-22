#!/usr/bin/env python3
"""Generate winmm_proxy.inc and winmm.def from C:\\Windows\\SysWOW64\\winmm.dll."""

import os
import struct

WINMM_PATH = r"C:\Windows\SysWOW64\winmm.dll"
OUT_DIR = os.path.dirname(os.path.abspath(__file__))


def parse_exports(path):
    d = open(path, "rb").read()
    pe_off = struct.unpack_from("<I", d, 0x3C)[0]
    num_sec = struct.unpack_from("<H", d, pe_off + 6)[0]
    opt_size = struct.unpack_from("<H", d, pe_off + 20)[0]
    opt_off = pe_off + 24
    exp_rva, _ = struct.unpack_from("<II", d, opt_off + 96)
    sec_off = opt_off + opt_size
    secs = []
    for i in range(num_sec):
        s = sec_off + i * 40
        vsz, va, rsz, ra = struct.unpack_from("<IIII", d, s + 8)
        secs.append((va, max(vsz, rsz), ra))

    def rva2off(rva):
        for va, sz, ra in secs:
            if va <= rva < va + sz:
                return ra + (rva - va)
        return None

    def read_cstr(off):
        return d[off : d.find(b"\x00", off)].decode("ascii", "ignore")

    eoff = rva2off(exp_rva)
    ord_base, n_funcs, n_names, funcs_rva, names_rva, ords_rva = struct.unpack_from(
        "<IIIIII", d, eoff + 16
    )
    foff, noff, ooff = rva2off(funcs_rva), rva2off(names_rva), rva2off(ords_rva)
    ord_to_name = {}
    for i in range(n_names):
        nm = read_cstr(rva2off(struct.unpack_from("<I", d, noff + i * 4)[0]))
        oi = struct.unpack_from("<H", d, ooff + i * 2)[0]
        ord_to_name[oi] = nm
    res = []
    for i in range(n_funcs):
        frva = struct.unpack_from("<I", d, foff + i * 4)[0]
        if frva == 0:
            continue
        res.append((ord_base + i, ord_to_name.get(i, None)))
    return res


def main():
    exps = parse_exports(WINMM_PATH)
    def_lines = ["LIBRARY winmm", "EXPORTS"]
    inc_lines = [
        "// Auto-generated from C:\\Windows\\SysWOW64\\winmm.dll",
        f"static FARPROC g_realWinmm[{len(exps)}] = {{ 0 }};",
        "static HMODULE g_hRealWinmm = NULL;",
        "",
        "static void InitRealWinmm(void) {",
        "    if (g_hRealWinmm) return;",
        "    wchar_t sysDir[MAX_PATH] = { 0 };",
        "    GetSystemDirectoryW(sysDir, MAX_PATH);",
        "    wchar_t path[MAX_PATH] = { 0 };",
        '    lstrcpynW(path, sysDir, MAX_PATH);',
        '    lstrcatW(path, L"\\\\winmm.dll");',
        "    g_hRealWinmm = LoadLibraryW(path);",
        "    if (!g_hRealWinmm) return;",
    ]

    for idx, (ordinal, name) in enumerate(exps):
        if name:
            inc_lines.append(
                f'    g_realWinmm[{idx}] = GetProcAddress(g_hRealWinmm, "{name}");'
            )
            def_lines.append(f"    {name}=proxy_{idx} @{ordinal}")
        else:
            inc_lines.append(
                f"    g_realWinmm[{idx}] = GetProcAddress(g_hRealWinmm, MAKEINTRESOURCEA({ordinal}));"
            )
            def_lines.append(f"    ord_{ordinal}=proxy_{idx} @{ordinal} NONAME")

    # Export our test helper at a high ordinal not conflicting with winmm.dll
    def_lines.append("    EzvizTestPostProcessFileW @500")
    inc_lines.append("}")
    inc_lines.append("")
    inc_lines.append('extern "C" {')
    for idx, (ordinal, name) in enumerate(exps):
        inc_lines.append(
            f"__declspec(naked) void __cdecl proxy_{idx}(void) {{ __asm {{ jmp dword ptr [g_realWinmm + {idx * 4}] }} }}"
        )
    inc_lines.append("}")
    inc_lines.append("")

    with open(os.path.join(OUT_DIR, "winmm.def"), "w", encoding="ascii") as f:
        f.write("\n".join(def_lines) + "\n")
    with open(os.path.join(OUT_DIR, "winmm_proxy.inc"), "w", encoding="ascii") as f:
        f.write("\n".join(inc_lines) + "\n")
    print(f"Generated winmm.def and winmm_proxy.inc with {len(exps)} exports.")


if __name__ == "__main__":
    main()
