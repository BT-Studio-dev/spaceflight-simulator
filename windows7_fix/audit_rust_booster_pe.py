#!/usr/bin/env python3
"""
audit_rust_booster_pe.py
Verifies that SFS_Win7_FPS_Booster.exe is a valid 64-bit PE32+ Windows 7 SP1 (Subsystem 6.01)
executable importing ONLY stock Windows 7 SP1 system DLLs (no bcryptprimitives/ProcessPrng,
no api-ms-win-*, no VC++/UCRT runtime DLLs).
"""

import struct
import sys


def main() -> None:
    path = sys.argv[1] if len(sys.argv) > 1 else "SFS_Win7_FPS_Booster.exe"
    with open(path, "rb") as f:
        b = f.read()

    assert b[:2] == b"MZ", f"{path}: missing MZ header"
    pe = struct.unpack_from("<I", b, 0x3C)[0]
    assert b[pe : pe + 4] == b"PE\x00\x00", f"{path}: missing PE signature"

    mach, num_sec = struct.unpack_from("<HH", b, pe + 4)
    assert mach == 0x8664, f"{path}: expected AMD64 (0x8664), got 0x{mach:04x}"

    opt = pe + 24
    opt_sz = struct.unpack_from("<H", b, pe + 20)[0]
    magic = struct.unpack_from("<H", b, opt)[0]
    assert magic == 0x20B, f"{path}: expected PE32+ (0x20B), got 0x{magic:04x}"

    maj_os, min_os = struct.unpack_from("<HH", b, opt + 40)
    maj_sub, min_sub = struct.unpack_from("<HH", b, opt + 48)
    subsys = struct.unpack_from("<H", b, opt + 68)[0]
    print(
        f"[Audit] {path}: size={len(b):,} B, Subsystem={subsys}, "
        f"OSVersion={maj_os}.{min_os}, SubsystemVersion={maj_sub}.{min_sub}"
    )
    assert (maj_sub, min_sub) == (6, 1), f"Expected SubsystemVersion 6.1, got {maj_sub}.{min_sub}"

    secs = [
        struct.unpack_from("<IIII", b, opt + opt_sz + i * 40 + 8)
        for i in range(num_sec)
    ]
    for vsz, vrva, rsz, rptr in secs:
        assert rsz > 0 and rptr > 0, (
            f"{path}: section at RVA 0x{vrva:x} has SizeOfRawData=0 (Win7 0xC000007B hazard)"
        )

    def rva2off(rva: int) -> int:
        for vsz, vrva, rsz, rptr in secs:
            if vrva <= rva < vrva + max(vsz, rsz):
                return rptr + (rva - vrva)
        raise RuntimeError(f"{path}: unmapped RVA 0x{rva:x}")

    imp_rva, _ = struct.unpack_from("<II", b, opt + 112 + 8)
    allowed = {"kernel32.dll", "user32.dll", "gdi32.dll", "winmm.dll"}
    dlls = []
    if imp_rva:
        off = rva2off(imp_rva)
        while True:
            ilt, ts, fc, name_rva, iat = struct.unpack_from("<IIIII", b, off)
            if not ilt and not name_rva:
                break
            noff = rva2off(name_rva)
            dll = b[noff : b.find(b"\x00", noff)].decode("ascii")
            dlls.append(dll)
            assert dll.lower() in allowed, f"{path}: forbidden non-Win7 import DLL: {dll}"
            off += 20

    print(f"[Audit] Verified pure Windows 7 SP1 imports: {dlls}")


if __name__ == "__main__":
    main()
