#!/usr/bin/env python3
"""
patch_pe_win7.py - Patches Unity 6000.1.17f1 PE32+ binaries for Windows 7 SP1 x64 (Build 7601).

What this script fixes:
  1. UnityPlayer.dll (31.9 MB / 33,534,376 bytes):
     - Redirects the 3 Win8+ API-set DLL imports in-place to win7fix.dll
       (avoiding ntdll!ApiSetResolveToHost 0xc0000005 access violation on Windows 7):
         * api-ms-win-core-synch-l1-2-0.dll        -> win7fix.dll
         * api-ms-win-core-winrt-l1-1-0.dll        -> win7fix.dll
         * api-ms-win-core-winrt-string-l1-1-0.dll -> win7fix.dll
     - Redirects the 6 non-Win7 imports inside KnownDLLs/system DLLs to win7fix.dll
       via a clean appended .w7fix import section while keeping all existing IAT
       slots intact:
         * KERNEL32.dll!SetThreadDescription       -> win7fix.dll!SetThreadDescription
         * USER32.dll!AdjustWindowRectExForDpi     -> win7fix.dll!AdjustWindowRectExForDpi
         * ole32.dll!RoGetAgileReference           -> win7fix.dll!RoGetAgileReference
         * d3d11.dll!D3D11On12CreateDevice         -> win7fix.dll!D3D11On12CreateDevice
         * dxgi.dll!CreateDXGIFactory2             -> win7fix.dll!CreateDXGIFactory2
         * WS2_32.dll!GetAddrInfoExCancel          -> win7fix.dll!GetAddrInfoExCancel
     - Strips invalidated Authenticode Security table, sets OS/Subsystem version 6.1,
       and updates PE header CheckSum.

  2. UnityCrashHandler64.exe:
     - Redirects api-ms-win-core-synch-l1-2-0.dll -> win7fix.dll in-place,
       strips invalidated Authenticode Security table, and updates PE header CheckSum.
"""

import argparse
import os
import struct
import sys

SHIM_DLL = "win7fix.dll"

APISET_REDIRECTS = {
    "api-ms-win-core-synch-l1-2-0.dll",
    "api-ms-win-core-winrt-l1-1-0.dll",
    "api-ms-win-core-winrt-string-l1-1-0.dll",
}

# Mapping: (dll_lower, missing_win7_func) -> harmless_existing_win7_func_in_same_dll
MIXED_DLL_REDIRECTS = {
    ("kernel32.dll", "SetThreadDescription"):   "GetCurrentThreadId",
    ("user32.dll",   "AdjustWindowRectExForDpi"): "AdjustWindowRectEx",
    ("ole32.dll",    "RoGetAgileReference"):    "CoInitialize",
    ("d3d11.dll",    "D3D11On12CreateDevice"):  "D3D11CreateDevice",
    ("dxgi.dll",     "CreateDXGIFactory2"):     "CreateDXGIFactory",
    ("ws2_32.dll",   "GetAddrInfoExCancel"):    "freeaddrinfo",
}


def align_up(val: int, align: int) -> int:
    return (val + align - 1) & ~(align - 1)


def compute_pe_checksum(data: bytes, checksum_offset: int) -> int:
    buf = bytearray(data)
    struct.pack_into("<I", buf, checksum_offset, 0)
    if len(buf) % 2:
        buf.append(0)
    s = 0
    mv = memoryview(buf).cast("H")
    for w in mv:
        s += w
        s = (s & 0xFFFF) + (s >> 16)
    s = (s & 0xFFFF) + (s >> 16)
    return (s + len(data)) & 0xFFFFFFFF


class PE64:
    def __init__(self, raw: bytes):
        self.buf = bytearray(raw)
        self.pe_off = struct.unpack_from("<I", self.buf, 0x3C)[0]
        sig, machine, self.num_sec = struct.unpack_from("<4sHH", self.buf, self.pe_off)
        if sig != b"PE\x00\x00" or machine != 0x8664:
            raise ValueError("Not a PE32+ x86_64 binary")
        self.opt_sz = struct.unpack_from("<H", self.buf, self.pe_off + 20)[0]
        self.opt_off = self.pe_off + 24
        magic = struct.unpack_from("<H", self.buf, self.opt_off)[0]
        if magic != 0x020B:
            raise ValueError("Expected PE32+ optional header (0x20B)")
        self.image_base = struct.unpack_from("<Q", self.buf, self.opt_off + 24)[0]
        self.sec_align, self.file_align = struct.unpack_from("<II", self.buf, self.opt_off + 32)
        self.size_of_image, self.size_of_headers = struct.unpack_from("<II", self.buf, self.opt_off + 56)
        self.dd_off = self.opt_off + 112
        self.sec_tbl_off = self.opt_off + self.opt_sz
        self._load_sections()

    def _load_sections(self):
        self.sections = []
        for i in range(self.num_sec):
            off = self.sec_tbl_off + i * 40
            nm, vsz, vrva, rsz, rptr, p_rel, p_ln, n_rel, n_ln, ch = struct.unpack_from("<8sIIIIIIHHI", self.buf, off)
            self.sections.append({
                "name": nm.rstrip(b"\0").decode("ascii", "replace"),
                "vsize": vsz,
                "rva": vrva,
                "rsize": rsz,
                "rptr": rptr,
                "chars": ch,
            })

    def rva_to_off(self, rva: int) -> int:
        for s in self.sections:
            span = max(s["vsize"], s["rsize"])
            if s["rva"] <= rva < s["rva"] + span:
                off = s["rptr"] + (rva - s["rva"])
                if off < s["rptr"] + s["rsize"]:
                    return off
        raise ValueError(f"Unmapped RVA 0x{rva:x}")

    def read_cstr(self, rva: int) -> str:
        off = self.rva_to_off(rva)
        end = self.buf.find(b"\0", off)
        return self.buf[off:end].decode("ascii")

    def strip_authenticode(self):
        sec_file_off, sec_sz = struct.unpack_from("<II", self.buf, self.dd_off + 4 * 8)
        if sec_file_off and sec_sz:
            if sec_file_off + sec_sz == len(self.buf):
                del self.buf[sec_file_off:]
            struct.pack_into("<II", self.buf, self.dd_off + 4 * 8, 0, 0)

    def ensure_win7_os_version(self):
        maj_os, min_os = struct.unpack_from("<HH", self.buf, self.opt_off + 40)
        maj_sub, min_sub = struct.unpack_from("<HH", self.buf, self.opt_off + 48)
        if (maj_os, min_os) > (6, 1):
            struct.pack_into("<HH", self.buf, self.opt_off + 40, 6, 1)
        if (maj_sub, min_sub) > (6, 1):
            struct.pack_into("<HH", self.buf, self.opt_off + 48, 6, 1)

    def update_checksum(self):
        chk_off = self.opt_off + 64
        chk = compute_pe_checksum(bytes(self.buf), chk_off)
        struct.pack_into("<I", self.buf, chk_off, chk)
        return chk


def patch_crash_handler(in_path: str, out_path: str):
    with open(in_path, "rb") as f:
        pe = PE64(f.read())

    imp_rva, imp_sz = struct.unpack_from("<II", pe.buf, pe.dd_off + 1 * 8)
    off = pe.rva_to_off(imp_rva)
    patched = 0
    while True:
        ilt, ts, fc, name_rva, iat = struct.unpack_from("<IIIII", pe.buf, off)
        if not ilt and not name_rva:
            break
        dll_name = pe.read_cstr(name_rva)
        if dll_name.lower() in APISET_REDIRECTS:
            noff = pe.rva_to_off(name_rva)
            old_bytes = dll_name.encode("ascii")
            new_bytes = SHIM_DLL.encode("ascii") + b"\x00" * (len(old_bytes) - len(SHIM_DLL) + 1)
            pe.buf[noff : noff + len(new_bytes)] = new_bytes
            patched += 1
        off += 20

    pe.strip_authenticode()
    pe.ensure_win7_os_version()
    chk = pe.update_checksum()
    with open(out_path, "wb") as f:
        f.write(pe.buf)
    print(f"Patched {out_path}: redirected {patched} API-set descriptor(s), size={len(pe.buf):,} B, CheckSum=0x{chk:08x}")


def patch_unity_player(in_path: str, out_path: str):
    with open(in_path, "rb") as f:
        pe = PE64(f.read())

    # Check if already patched (.w7fix section present)
    if any(s["name"] == ".w7fix" for s in pe.sections):
        print(f"{in_path} already contains .w7fix section; writing clean copy to {out_path}.")
        with open(out_path, "wb") as f:
            f.write(pe.buf)
        return

    pe.strip_authenticode()

    imp_rva, imp_sz = struct.unpack_from("<II", pe.buf, pe.dd_off + 1 * 8)
    off = pe.rva_to_off(imp_rva)

    orig_descriptors = []
    old_iat_to_func = {}
    neutralized = []
    apiset_count = 0

    while True:
        desc = struct.unpack_from("<IIIII", pe.buf, off)
        ilt, ts, fc, name_rva, iat = desc
        if not ilt and not name_rva:
            break
        orig_descriptors.append(desc)
        dll_name = pe.read_cstr(name_rva)
        dll_low = dll_name.lower()

        if dll_low in APISET_REDIRECTS:
            noff = pe.rva_to_off(name_rva)
            old_b = dll_name.encode("ascii")
            new_b = SHIM_DLL.encode("ascii") + b"\x00" * (len(old_b) - len(SHIM_DLL) + 1)
            pe.buf[noff : noff + len(new_b)] = new_b
            apiset_count += 1

        # Scan thunks for mixed DLL redirects
        ilt_off = pe.rva_to_off(ilt)
        iat_off = pe.rva_to_off(iat)
        fn_to_hn_rva = {}
        entries = []
        idx = 0
        while True:
            val = struct.unpack_from("<Q", pe.buf, ilt_off + idx * 8)[0]
            if val == 0:
                break
            if not (val & (1 << 63)):
                hn_rva = val & 0x7FFFFFFF
                fname = pe.read_cstr(hn_rva + 2)
                fn_to_hn_rva[fname] = hn_rva
                entries.append((idx, fname, hn_rva))
            idx += 1

        for idx, fname, hn_rva in entries:
            key = (dll_low, fname)
            if key in MIXED_DLL_REDIRECTS:
                preferred = MIXED_DLL_REDIRECTS[key]
                if preferred in fn_to_hn_rva and (dll_low, preferred) not in MIXED_DLL_REDIRECTS:
                    rep_hn_rva = fn_to_hn_rva[preferred]
                else:
                    rep_hn_rva = next(
                        h for fn_cand, h in fn_to_hn_rva.items()
                        if (dll_low, fn_cand) not in MIXED_DLL_REDIRECTS
                    )
                # Replace thunk in both ILT and IAT so Windows 7 loader resolves cleanly
                struct.pack_into("<Q", pe.buf, ilt_off + idx * 8, rep_hn_rva)
                struct.pack_into("<Q", pe.buf, iat_off + idx * 8, rep_hn_rva)
                slot_va = pe.image_base + iat + idx * 8
                old_iat_to_func[slot_va] = fname
                neutralized.append(fname)

        off += 20

    if len(old_iat_to_func) != len(MIXED_DLL_REDIRECTS):
        raise RuntimeError(f"Expected {len(MIXED_DLL_REDIRECTS)} mixed redirects, found {len(old_iat_to_func)}: {neutralized}")

    # Build .w7fix section at the end of the image
    w7_rva = align_up(pe.size_of_image, pe.sec_align)
    w7_raw_ptr = align_up(len(pe.buf), pe.file_align)
    if len(pe.buf) < w7_raw_ptr:
        pe.buf.extend(b"\x00" * (w7_raw_ptr - len(pe.buf)))

    redirect_funcs = sorted(set(old_iat_to_func.values()))
    num_redirs = len(redirect_funcs)

    # Layout inside .w7fix:
    #   [0] New IAT for redirected functions ((num_redirs + 1) * 8 bytes)
    #   [1] New ILT for redirected functions ((num_redirs + 1) * 8 bytes)
    #   [2] Expanded IMAGE_IMPORT_DESCRIPTOR table ((len(orig_descriptors) + 2) * 20 bytes)
    #   [3] DLL name ("win7fix.dll\0") + Hint/Name strings
    cur = 0
    new_iat_rva = w7_rva + cur
    func_to_new_iat_va = {}
    for fn in redirect_funcs:
        func_to_new_iat_va[fn] = pe.image_base + w7_rva + cur
        cur += 8
    cur += 8  # null terminator

    new_ilt_rva = w7_rva + cur
    cur += (num_redirs + 1) * 8

    new_imp_dir_rva = w7_rva + cur
    new_imp_dir_sz = (len(orig_descriptors) + 2) * 20
    cur += new_imp_dir_sz

    str_buf = bytearray()
    dll_name_rva = w7_rva + cur
    str_buf += SHIM_DLL.encode("ascii") + b"\x00"
    if len(str_buf) % 2:
        str_buf += b"\x00"

    fn_hn_rva = {}
    for fn in redirect_funcs:
        fn_hn_rva[fn] = w7_rva + cur + len(str_buf)
        str_buf += struct.pack("<H", 0) + fn.encode("ascii") + b"\x00"
        if len(str_buf) % 2:
            str_buf += b"\x00"

    sec_buf = bytearray(cur + len(str_buf))
    for i, fn in enumerate(redirect_funcs):
        struct.pack_into("<Q", sec_buf, (new_iat_rva - w7_rva) + i * 8, fn_hn_rva[fn])
        struct.pack_into("<Q", sec_buf, (new_ilt_rva - w7_rva) + i * 8, fn_hn_rva[fn])

    desc_base = new_imp_dir_rva - w7_rva
    for i, d in enumerate(orig_descriptors):
        struct.pack_into("<IIIII", sec_buf, desc_base + i * 20, *d)
    struct.pack_into(
        "<IIIII",
        sec_buf,
        desc_base + len(orig_descriptors) * 20,
        new_ilt_rva,
        0,
        0,
        dll_name_rva,
        new_iat_rva,
    )
    sec_buf[cur : cur + len(str_buf)] = str_buf

    # Patch RIP-relative references in .text to point to the new .w7fix IAT slots
    text_sec = next(s for s in pe.sections if s["name"] == ".text")
    t_ptr = text_sec["rptr"]
    t_rva = text_sec["rva"]
    t_len = min(text_sec["vsize"], text_sec["rsize"])
    patched_refs = 0

    for i in range(t_len - 4):
        disp = struct.unpack_from("<i", pe.buf, t_ptr + i)[0]
        target_va = pe.image_base + t_rva + i + 4 + disp
        if target_va in old_iat_to_func:
            # Verify instruction prefix is a genuine RIP-relative call/jmp/cmp/mov/lea
            b2 = bytes(pe.buf[t_ptr + i - 2 : t_ptr + i]) if i >= 2 else b""
            b3 = bytes(pe.buf[t_ptr + i - 3 : t_ptr + i]) if i >= 3 else b""
            is_rip_call_jmp = b2 in (b"\xff\x15", b"\xff\x25")
            is_rip_rex_op = len(b3) == 3 and (b3[0] in (0x48, 0x4C)) and (b3[1] in (0x8B, 0x8D, 0x39, 0x3B)) and ((b3[2] & 0xC7) == 0x05)
            if not (is_rip_call_jmp or is_rip_rex_op):
                continue
            fname = old_iat_to_func[target_va]
            new_va = func_to_new_iat_va[fname]
            new_disp = new_va - (pe.image_base + t_rva + i + 4)
            struct.pack_into("<i", pe.buf, t_ptr + i, new_disp)
            patched_refs += 1

    # Write new section header + raw bytes
    new_hdr_off = pe.sec_tbl_off + pe.num_sec * 40
    if new_hdr_off + 40 > pe.size_of_headers:
        raise RuntimeError("No room in PE section header table for .w7fix")
    if any(pe.buf[new_hdr_off : new_hdr_off + 40]):
        raise RuntimeError("Target section header slot is non-zero")

    w7_vsize = len(sec_buf)
    w7_rsize = align_up(w7_vsize, pe.file_align)
    sec_buf.extend(b"\x00" * (w7_rsize - w7_vsize))

    # Characteristics: CNT_INITIALIZED_DATA | MEM_READ | MEM_WRITE = 0xC0000040
    struct.pack_into(
        "<8sIIIIIIHHI",
        pe.buf,
        new_hdr_off,
        b".w7fix\x00\x00",
        w7_vsize,
        w7_rva,
        w7_rsize,
        w7_raw_ptr,
        0,
        0,
        0,
        0,
        0xC0000040,
    )
    pe.buf.extend(sec_buf)

    # Update NumberOfSections, SizeOfImage, SizeOfInitializedData, DD[1] Import
    struct.pack_into("<H", pe.buf, pe.pe_off + 6, pe.num_sec + 1)
    new_size_of_image = align_up(w7_rva + w7_vsize, pe.sec_align)
    struct.pack_into("<I", pe.buf, pe.opt_off + 56, new_size_of_image)
    old_init_sz = struct.unpack_from("<I", pe.buf, pe.opt_off + 8)[0]
    struct.pack_into("<I", pe.buf, pe.opt_off + 8, old_init_sz + w7_rsize)
    struct.pack_into("<II", pe.buf, pe.dd_off + 1 * 8, new_imp_dir_rva, new_imp_dir_sz)

    pe.ensure_win7_os_version()
    chk = pe.update_checksum()

    with open(out_path, "wb") as f:
        f.write(pe.buf)

    print(
        f"Patched {out_path}: redirected {apiset_count} API-set DLLs + {num_redirs} mixed imports "
        f"({patched_refs} .text RIP refs), size={len(pe.buf):,} B ({len(pe.buf)/1048576:.2f} MiB), CheckSum=0x{chk:08x}"
    )


def main():
    parser = argparse.ArgumentParser(description="Patch Unity 6000.1.17f1 binaries for Windows 7 SP1 x64")
    parser.add_argument("--unity-in", required=True, help="Input UnityPlayer.dll path")
    parser.add_argument("--unity-out", required=True, help="Output patched UnityPlayer.dll path")
    parser.add_argument("--crash-in", help="Input UnityCrashHandler64.exe path")
    parser.add_argument("--crash-out", help="Output patched UnityCrashHandler64.exe path")
    args = parser.parse_args()

    patch_unity_player(args.unity_in, args.unity_out)
    if args.crash_in and args.crash_out:
        patch_crash_handler(args.crash_in, args.crash_out)


if __name__ == "__main__":
    main()
