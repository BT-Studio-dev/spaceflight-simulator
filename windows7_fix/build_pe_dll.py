#!/usr/bin/env python3
"""
build_pe_dll.py - Builds native Windows 7 SP1 x64 PE32+ DLLs (win7fix.dll & icu.dll).

Supports:
  1. x86_64-w64-mingw32-gcc directly (on Windows / MinGW / GitHub Actions), OR
  2. Linux x86_64 gcc (-mabi=ms) + GNU ld (--emit-relocs) -> clean PE32+ DLL packager
     with full .text, .rdata, .data, .idata, .edata, .reloc (DIR64 ASLR), and PE CheckSum.
"""

import os
import shutil
import struct
import subprocess
import sys
import tempfile

WIN7FIX_IMPORTS = {
    "KERNEL32.dll": [
        "AcquireSRWLockExclusive",
        "ReleaseSRWLockExclusive",
        "SleepConditionVariableSRW",
        "WakeConditionVariable",
        "GetTickCount64",
        "GetSystemTimeAsFileTime",
        "GetLastError",
        "SetLastError",
        "GetProcessHeap",
        "HeapAlloc",
        "HeapFree",
        "CompareStringOrdinal",
        "GetModuleHandleW",
        "LoadLibraryW",
        "GetProcAddress",
        "DisableThreadLibraryCalls",
    ],
    "USER32.dll": [
        "AdjustWindowRectEx",
        "GetDC",
        "ReleaseDC",
    ],
    "GDI32.dll": [
        "GetDeviceCaps",
    ],
    "ole32.dll": [
        "CoInitializeEx",
        "CoUninitialize",
    ],
}

WIN7FIX_EXPORTS = [
    "AdjustWindowRectExForDpi",
    "CreateDXGIFactory2",
    "D3D11On12CreateDevice",
    "GetAddrInfoExCancel",
    "GetSystemTimePreciseAsFileTime",
    "RoActivateInstance",
    "RoGetActivationFactory",
    "RoGetAgileReference",
    "RoInitialize",
    "RoUninitialize",
    "SetThreadDescription",
    "WaitOnAddress",
    "WakeByAddressAll",
    "WakeByAddressSingle",
    "WindowsCompareStringOrdinal",
    "WindowsCreateString",
    "WindowsCreateStringReference",
    "WindowsDeleteString",
    "WindowsDuplicateString",
    "WindowsGetStringRawBuffer",
]

ICU_IMPORTS = {
    "KERNEL32.dll": [
        "DisableThreadLibraryCalls",
    ],
}

ICU_EXPORTS = [
    "u_errorName",
    "ucal_getTimeZoneIDForWindowsID",
]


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


def parse_elf64_sections_and_relocs(elf_bytes: bytes):
    e_shoff = struct.unpack_from("<Q", elf_bytes, 40)[0]
    e_shentsize, e_shnum, e_shstrndx = struct.unpack_from("<HHH", elf_bytes, 58)

    shdrs = []
    for i in range(e_shnum):
        off = e_shoff + i * e_shentsize
        shdrs.append(struct.unpack_from("<IIQQQQIIQQ", elf_bytes, off))

    shstr_off = shdrs[e_shstrndx][4]
    shstr_sz = shdrs[e_shstrndx][5]
    shstr = elf_bytes[shstr_off : shstr_off + shstr_sz]

    def get_name(noff):
        end = shstr.find(b"\0", noff)
        return shstr[noff:end].decode("ascii", "replace")

    sections = {}
    symtab = []
    strtab = b""
    rela_sections = []

    for idx, sh in enumerate(shdrs):
        sh_name, sh_type, sh_flags, sh_addr, sh_offset, sh_size, sh_link, sh_info, sh_addralign, sh_entsize = sh
        name = get_name(sh_name)
        sections[name] = {
            "idx": idx,
            "type": sh_type,
            "flags": sh_flags,
            "addr": sh_addr,
            "offset": sh_offset,
            "size": sh_size,
            "data": b"" if sh_type == 8 else elf_bytes[sh_offset : sh_offset + sh_size],
        }
        if sh_type == 2:  # SHT_SYMTAB
            raw = elf_bytes[sh_offset : sh_offset + sh_size]
            str_sh = shdrs[sh_link]
            strtab = elf_bytes[str_sh[4] : str_sh[4] + str_sh[5]]
            for s_off in range(0, len(raw), 24):
                st_name, st_info, st_other, st_shndx, st_value, st_size = struct.unpack_from("<IBBHQQ", raw, s_off)
                end = strtab.find(b"\0", st_name)
                sname = strtab[st_name:end].decode("ascii", "replace")
                symtab.append((sname, st_value, st_size, st_shndx, st_info))
        elif sh_type == 4:  # SHT_RELA
            rela_sections.append((name, sh_info, elf_bytes[sh_offset : sh_offset + sh_size]))

    symbols = {name: val for (name, val, sz, shndx, info) in symtab if name and shndx != 0}
    text_idx = sections.get(".text", {}).get("idx", -1)
    func_symbols = sorted(
        [(name, val, sz) for (name, val, sz, shndx, info) in symtab if shndx == text_idx and (info & 0xF) == 2 and sz > 0],
        key=lambda x: x[1],
    )

    dir64_rvas = []
    R_X86_64_64 = 1
    for rname, target_sec_idx, raw in rela_sections:
        tname = get_name(shdrs[target_sec_idx][0])
        if tname not in (".text", ".rdata", ".data"):
            continue
        for r_off in range(0, len(raw), 24):
            r_offset, r_info, r_addend = struct.unpack_from("<QQq", raw, r_off)
            rtype = r_info & 0xFFFFFFFF
            if rtype == R_X86_64_64:
                dir64_rvas.append(r_offset)
            elif rtype not in (0, 2, 4):  # NONE, PC32, PLT32
                raise RuntimeError(f"Unexpected ELF relocation type {rtype} in {rname} at 0x{r_offset:x}")

    return sections, symbols, func_symbols, sorted(set(dir64_rvas))


def build_idata(idata_rva: int, imports_by_dll: dict):
    """Build PE32+ .idata section (Import Descriptors + ILT + IAT + Hint/Name + DLL strings)."""
    dll_list = list(imports_by_dll.items())
    num_dlls = len(dll_list)
    total_funcs = sum(len(fns) for _, fns in dll_list)

    # Layout inside .idata:
    #   [0] IAT arrays (each DLL terminated by 0 QWORD) -> placed at start so __imp_* symbols have exact deterministic offsets!
    #   [1] Import Descriptors ((num_dlls + 1) * 20 bytes)
    #   [2] ILT arrays (each DLL terminated by 0 QWORD)
    #   [3] Hint/Name entries + DLL name strings
    iat_offsets = {}
    cur = 0
    dll_iat_rva = {}
    for dll, fns in dll_list:
        dll_iat_rva[dll] = idata_rva + cur
        for fn in fns:
            iat_offsets[fn] = idata_rva + cur
            cur += 8
        cur += 8  # null terminator

    desc_offset = cur
    import_dir_rva = idata_rva + desc_offset
    import_dir_size = (num_dlls + 1) * 20
    cur += import_dir_size

    dll_ilt_rva = {}
    for dll, fns in dll_list:
        dll_ilt_rva[dll] = idata_rva + cur
        cur += (len(fns) + 1) * 8

    strings_buf = bytearray()
    fn_hint_rva = {}
    dll_name_rva = {}

    for dll, fns in dll_list:
        dll_name_rva[dll] = idata_rva + cur + len(strings_buf)
        strings_buf += dll.encode("ascii") + b"\x00"
        if len(strings_buf) % 2:
            strings_buf += b"\x00"
        for fn in fns:
            fn_hint_rva[fn] = idata_rva + cur + len(strings_buf)
            strings_buf += struct.pack("<H", 0) + fn.encode("ascii") + b"\x00"
            if len(strings_buf) % 2:
                strings_buf += b"\x00"

    buf = bytearray(cur + len(strings_buf))

    # Populate IAT & ILT identically with Hint/Name RVAs
    for dll, fns in dll_list:
        iat_pos = dll_iat_rva[dll] - idata_rva
        ilt_pos = dll_ilt_rva[dll] - idata_rva
        for i, fn in enumerate(fns):
            struct.pack_into("<Q", buf, iat_pos + i * 8, fn_hint_rva[fn])
            struct.pack_into("<Q", buf, ilt_pos + i * 8, fn_hint_rva[fn])

    # Populate Import Descriptors
    for idx, (dll, _) in enumerate(dll_list):
        struct.pack_into(
            "<IIIII",
            buf,
            desc_offset + idx * 20,
            dll_ilt_rva[dll],
            0,
            0,
            dll_name_rva[dll],
            dll_iat_rva[dll],
        )

    buf[cur : cur + len(strings_buf)] = strings_buf
    iat_total_size = desc_offset
    return bytes(buf), import_dir_rva, import_dir_size, idata_rva, iat_total_size, iat_offsets


def build_edata(edata_rva: int, dll_name: str, export_rvas: dict):
    """Build PE32+ .edata section (sorted by ASCII name for binary search)."""
    sorted_names = sorted(export_rvas.keys())
    n = len(sorted_names)

    # Layout:
    #   [0..40)   IMAGE_EXPORT_DIRECTORY
    #   [40..40+4n)    AddressOfFunctions
    #   [..+4n)        AddressOfNames
    #   [..+2n)        AddressOfNameOrdinals
    #   [..]           DLL name + export name strings
    eat_off = 40
    names_off = eat_off + 4 * n
    ords_off = names_off + 4 * n
    str_off = ords_off + 2 * n

    str_buf = bytearray()
    dll_name_rva = edata_rva + str_off
    str_buf += dll_name.encode("ascii") + b"\x00"

    name_rvas = []
    for name in sorted_names:
        name_rvas.append(edata_rva + str_off + len(str_buf))
        str_buf += name.encode("ascii") + b"\x00"

    buf = bytearray(str_off + len(str_buf))
    struct.pack_into(
        "<IIHHIIIIIII",
        buf,
        0,
        0,                  # Characteristics
        0,                  # TimeDateStamp
        0,                  # MajorVersion
        0,                  # MinorVersion
        dll_name_rva,       # Name
        1,                  # Base ordinal
        n,                  # NumberOfFunctions
        n,                  # NumberOfNames
        edata_rva + eat_off,
        edata_rva + names_off,
        edata_rva + ords_off,
    )

    for i, name in enumerate(sorted_names):
        struct.pack_into("<I", buf, eat_off + i * 4, export_rvas[name])
        struct.pack_into("<I", buf, names_off + i * 4, name_rvas[i])
        struct.pack_into("<H", buf, ords_off + i * 2, i)

    buf[str_off : str_off + len(str_buf)] = str_buf
    return bytes(buf)


def build_pdata_and_xdata(text_data: bytes, text_rva: int, xdata_base_rva: int, func_symbols: list, image_base: int):
    """
    Build Windows x64 .pdata (RUNTIME_FUNCTION[]) and .xdata (UNWIND_INFO[] in .rdata)
    from canonical GCC (-mabi=ms -fno-shrink-wrap -fno-optimize-sibling-calls) prologues.
    Verifies MS x64 ABI stack 16-byte alignment and nonvolatile GPR unwind codes.
    """
    NONVOL_REGS = {3, 5, 6, 7, 12, 13, 14, 15}  # RBX, RBP, RSI, RDI, R12..R15
    UWOP_PUSH_NONVOL = 0
    UWOP_ALLOC_LARGE = 1
    UWOP_ALLOC_SMALL = 2

    unique_funcs = []
    seen_starts = set()
    for fname, fva, fsz in func_symbols:
        if fva in seen_starts:
            continue
        seen_starts.add(fva)
        unique_funcs.append((fname, fva, fsz))

    pdata_entries = []
    xdata_blobs = []
    xdata_cache = {}

    for fname, fva, fsz in unique_funcs:
        begin_rva = fva - image_base
        end_rva = begin_rva + fsz
        off0 = begin_rva - text_rva
        fbytes = text_data[off0 : off0 + fsz]
        if len(fbytes) != fsz:
            raise RuntimeError(f"Function {fname} out of .text bounds")

        pos = 0
        ops = []
        num_pushes = 0
        stack_alloc = 0

        while pos < len(fbytes):
            b0 = fbytes[pos]
            if 0x50 <= b0 <= 0x57 and (b0 - 0x50) in NONVOL_REGS:
                reg = b0 - 0x50
                pos += 1
                ops.append((pos, UWOP_PUSH_NONVOL, reg, []))
                num_pushes += 1
                continue
            if b0 == 0x41 and pos + 1 < len(fbytes) and 0x50 <= fbytes[pos + 1] <= 0x57:
                reg = 8 + (fbytes[pos + 1] - 0x50)
                if reg in NONVOL_REGS:
                    pos += 2
                    ops.append((pos, UWOP_PUSH_NONVOL, reg, []))
                    num_pushes += 1
                    continue
            if pos + 4 <= len(fbytes) and fbytes[pos : pos + 3] == b"\x48\x83\xec":
                imm8 = fbytes[pos + 3]
                if imm8 == 0 or (imm8 % 8) != 0:
                    raise RuntimeError(f"{fname}: invalid sub rsp, 0x{imm8:x}")
                pos += 4
                ops.append((pos, UWOP_ALLOC_SMALL, (imm8 // 8) - 1, []))
                stack_alloc += imm8
                break
            if pos + 7 <= len(fbytes) and fbytes[pos : pos + 3] == b"\x48\x81\xec":
                imm32 = struct.unpack_from("<I", fbytes, pos + 3)[0]
                if imm32 == 0 or (imm32 % 8) != 0:
                    raise RuntimeError(f"{fname}: invalid sub rsp, 0x{imm32:x}")
                pos += 7
                if imm32 <= (512 * 1024 - 8):
                    ops.append((pos, UWOP_ALLOC_LARGE, 0, [imm32 // 8]))
                else:
                    ops.append((pos, UWOP_ALLOC_LARGE, 1, [imm32 & 0xFFFF, (imm32 >> 16) & 0xFFFF]))
                stack_alloc += imm32
                break
            break

        prolog_size = pos
        if prolog_size > 255:
            raise RuntimeError(f"{fname}: prolog_size {prolog_size} > 255")

        if ops:
            total_frame = num_pushes * 8 + stack_alloc
            if (total_frame % 16) != 8:
                raise RuntimeError(
                    f"{fname}: MS x64 stack misalignment! pushes={num_pushes}*8 + sub=0x{stack_alloc:x} -> {total_frame} (mod 16 != 8)"
                )

        u16_codes = []
        for code_off, op_code, op_info, extra_u16 in reversed(ops):
            u16_codes.append((code_off & 0xFF) | ((op_code & 0xF) << 8) | ((op_info & 0xF) << 12))
            u16_codes.extend(extra_u16)

        count_of_codes = len(u16_codes)
        if count_of_codes % 2 == 1:
            u16_codes.append(0)

        uinfo = bytearray(4 + 2 * len(u16_codes))
        struct.pack_into("<BBBB", uinfo, 0, 0x01, prolog_size, count_of_codes, 0x00)
        for i, w in enumerate(u16_codes):
            struct.pack_into("<H", uinfo, 4 + 2 * i, w)
        uinfo_bytes = bytes(uinfo)

        if uinfo_bytes not in xdata_cache:
            xdata_cache[uinfo_bytes] = sum(len(b) for b in xdata_blobs)
            xdata_blobs.append(uinfo_bytes)

        pdata_entries.append((begin_rva, end_rva, xdata_cache[uinfo_bytes]))

    pdata_buf = bytearray(12 * len(pdata_entries))
    for i, (b_rva, e_rva, x_off) in enumerate(pdata_entries):
        struct.pack_into("<III", pdata_buf, i * 12, b_rva, e_rva, xdata_base_rva + x_off)

    xdata_buf = b"".join(xdata_blobs)
    return bytes(pdata_buf), xdata_buf


def build_reloc(dir64_addrs: list, image_base: int):
    """Build PE32+ .reloc section from list of absolute 64-bit VAs."""
    by_page = {}
    for va in sorted(dir64_addrs):
        rva = va - image_base
        page = rva & ~0xFFF
        off = rva & 0xFFF
        by_page.setdefault(page, []).append(off)

    if not by_page:
        # Emit a minimal valid dummy page relocation block (IMAGE_REL_BASED_ABSOLUTE)
        # so Windows ASLR loader sees a non-empty .reloc directory.
        return struct.pack("<IIHH", 0x1000, 12, 0, 0)

    out = bytearray()
    for page in sorted(by_page.keys()):
        offs = by_page[page]
        entries = [(10 << 12) | o for o in offs]  # 10 = IMAGE_REL_BASED_DIR64
        if len(entries) % 2:
            entries.append(0)  # IMAGE_REL_BASED_ABSOLUTE padding
        block_size = 8 + 2 * len(entries)
        out += struct.pack("<II", page, block_size)
        for e in entries:
            out += struct.pack("<H", e)
    return bytes(out)


def build_dll_via_gcc_ld(c_source: str, out_dll: str, dll_name: str, image_base: int, imports_map: dict, export_names: list):
    mingw = shutil.which("x86_64-w64-mingw32-gcc") if sys.platform == "win32" else None
    if mingw:
        libs = [f"-l{dll[:-4].lower()}" for dll in imports_map.keys()]
        cmd = [
            mingw, "-shared", "-O2", "-mgeneral-regs-only", "-ffreestanding", "-fno-ident", "-nostdlib",
            "-Wl,--subsystem,windows:6.1",
            f"-Wl,--image-base,0x{image_base:x}",
            "-e", "DllMain",
            c_source, "-o", out_dll,
        ] + libs + ["-lgcc"]
        subprocess.check_call(cmd)
        return

    with tempfile.TemporaryDirectory() as tmp:
        obj_path = os.path.join(tmp, "mod.o")
        subprocess.check_call([
            "gcc", "-O2", "-mabi=ms", "-mgeneral-regs-only", "-fshort-wchar", "-mno-red-zone",
            "-fPIC", "-fno-plt", "-fno-stack-protector",
            "-fno-shrink-wrap", "-fno-optimize-sibling-calls",
            "-fno-schedule-insns", "-fno-schedule-insns2",
            "-fno-asynchronous-unwind-tables", "-fno-unwind-tables",
            "-ffreestanding", "-nostdlib", "-fno-ident",
            "-Wall", "-Wextra", "-Werror",
            "-c", c_source, "-o", obj_path,
        ])

        # Two-pass layout: pass 1 measures .text/.rdata/.data/.bss sizes, pass 2 links at exact final VAs!
        def run_link(text_rva, rdata_rva, data_rva, idata_rva):
            idata_bytes, imp_dir_rva, imp_dir_sz, iat_rva, iat_sz, iat_sym_rvas = build_idata(idata_rva, imports_map)
            sym_defs = "\n".join(
                f"__imp_{fn} = 0x{image_base + rva:x};"
                for fn, rva in iat_sym_rvas.items()
            )
            lds = f"""
OUTPUT_FORMAT("elf64-x86-64")
ENTRY(DllMain)
{sym_defs}
SECTIONS {{
    . = 0x{image_base + text_rva:x};
    .text : ALIGN(16) {{ *(.text .text.*) }}
    . = 0x{image_base + rdata_rva:x};
    .rdata : ALIGN(16) {{ *(.rodata .rodata.* .data.rel.ro .data.rel.ro.*) }}
    . = 0x{image_base + data_rva:x};
    .data : ALIGN(16) {{ *(.data .data.*) }}
    .bss : ALIGN(64) {{ *(.bss .bss.* COMMON) }}
    /DISCARD/ : {{ *(.comment) *(.note*) *(.eh_frame*) }}
}}
"""
            lds_path = os.path.join(tmp, "link.lds")
            elf_path = os.path.join(tmp, "mod.elf")
            with open(lds_path, "w") as f:
                f.write(lds)
            subprocess.check_call([
                "ld", "-m", "elf_x86_64", "--emit-relocs", "-T", lds_path, obj_path, "-o", elf_path
            ])
            with open(elf_path, "rb") as f:
                elf_bytes = f.read()
            secs, syms, func_syms, dir64 = parse_elf64_sections_and_relocs(elf_bytes)
            return secs, syms, func_syms, dir64, idata_bytes, imp_dir_rva, imp_dir_sz, iat_rva, iat_sz

        # Pass 1 with generous spacing to measure exact section sizes
        secs1, _, _, _, _, _, _, _, _ = run_link(0x1000, 0x10000, 0x20000, 0x40000)
        text_sz = max(1, secs1.get(".text", {}).get("size", 0))
        rdata_sz = max(1, secs1.get(".rdata", {}).get("size", 0)) + 0x400  # reserve space for .xdata UNWIND_INFO
        data_raw_sz = secs1.get(".data", {}).get("size", 0)
        bss_sz = secs1.get(".bss", {}).get("size", 0)

        sec_align = 0x1000
        file_align = 0x200

        text_rva = 0x1000
        rdata_rva = align_up(text_rva + text_sz, sec_align)
        data_rva = align_up(rdata_rva + rdata_sz, sec_align)
        data_vsize = max(16, align_up(data_raw_sz, 64) + bss_sz if bss_sz else max(16, data_raw_sz))
        idata_rva = align_up(data_rva + data_vsize, sec_align)

        # Pass 2 with exact final section RVAs
        secs, syms, func_syms, dir64_vas, idata_bytes, imp_dir_rva, imp_dir_sz, iat_rva, iat_sz = run_link(
            text_rva, rdata_rva, data_rva, idata_rva
        )

        text_data = secs.get(".text", {}).get("data", b"")
        rdata_data = secs.get(".rdata", {}).get("data", b"\x00")
        if not rdata_data:
            rdata_data = b"\x00"
        if len(rdata_data) % 4:
            rdata_data = rdata_data + b"\x00" * (4 - (len(rdata_data) % 4))
        xdata_base_rva = rdata_rva + len(rdata_data)
        pdata_sec_bytes, xdata_bytes = build_pdata_and_xdata(text_data, text_rva, xdata_base_rva, func_syms, image_base)
        rdata_data = rdata_data + xdata_bytes
        if align_up(rdata_rva + len(rdata_data), sec_align) > data_rva:
            raise RuntimeError("rdata + xdata exceeded reserved section bound")
        pdata_dir_size = len(pdata_sec_bytes)

        data_data = secs.get(".data", {}).get("data", b"")
        bss_sec = secs.get(".bss", None)
        if bss_sec and bss_sec["size"] > 0:
            data_virt_size = (bss_sec["addr"] - (image_base + data_rva)) + bss_sec["size"]
        else:
            data_virt_size = max(16, len(data_data))
        if len(data_data) < data_virt_size:
            data_data = data_data + b"\x00" * (data_virt_size - len(data_data))

        edata_rva = align_up(idata_rva + len(idata_bytes), sec_align)
        export_rvas = {}
        for exp in export_names:
            if exp not in syms:
                raise RuntimeError(f"Missing exported symbol {exp} in {c_source}")
            export_rvas[exp] = syms[exp] - image_base
        edata_bytes = build_edata(edata_rva, dll_name, export_rvas)

        pdata_rva = align_up(edata_rva + len(edata_bytes), sec_align)

        reloc_rva = align_up(pdata_rva + len(pdata_sec_bytes), sec_align)
        reloc_bytes = build_reloc(dir64_vas, image_base)

        entry_rva = syms["DllMain"] - image_base

        # Assemble PE32+ file
        IMG_SCN_CNT_CODE = 0x00000020
        IMG_SCN_CNT_INIT = 0x00000040
        IMG_SCN_MEM_DISCARDABLE = 0x02000000
        IMG_SCN_MEM_EXECUTE = 0x20000000
        IMG_SCN_MEM_READ = 0x40000000
        IMG_SCN_MEM_WRITE = 0x80000000

        pe_sections = [
            (b".text\x00\x00\x00",  len(text_data),       text_rva,  text_data,       IMG_SCN_CNT_CODE | IMG_SCN_MEM_EXECUTE | IMG_SCN_MEM_READ),
            (b".rdata\x00\x00",     len(rdata_data),      rdata_rva, rdata_data,      IMG_SCN_CNT_INIT | IMG_SCN_MEM_READ),
            (b".data\x00\x00\x00",  data_virt_size,       data_rva,  data_data,       IMG_SCN_CNT_INIT | IMG_SCN_MEM_READ | IMG_SCN_MEM_WRITE),
            (b".idata\x00\x00",     len(idata_bytes),     idata_rva, idata_bytes,     IMG_SCN_CNT_INIT | IMG_SCN_MEM_READ | IMG_SCN_MEM_WRITE),
            (b".edata\x00\x00",     len(edata_bytes),     edata_rva, edata_bytes,     IMG_SCN_CNT_INIT | IMG_SCN_MEM_READ),
            (b".pdata\x00\x00",     len(pdata_sec_bytes), pdata_rva, pdata_sec_bytes, IMG_SCN_CNT_INIT | IMG_SCN_MEM_READ),
            (b".reloc\x00\x00",     len(reloc_bytes),     reloc_rva, reloc_bytes,     IMG_SCN_CNT_INIT | IMG_SCN_MEM_READ | IMG_SCN_MEM_DISCARDABLE),
        ]

        dos_hdr = bytearray(0x80)
        dos_hdr[0:2] = b"MZ"
        struct.pack_into("<I", dos_hdr, 0x3C, 0x80)

        num_sections = len(pe_sections)
        opt_hdr_size = 240
        headers_raw_end = 0x80 + 24 + opt_hdr_size + num_sections * 40
        size_of_headers = align_up(headers_raw_end, file_align)
        size_of_image = align_up(reloc_rva + len(reloc_bytes), sec_align)

        file_buf = bytearray(size_of_headers)
        file_buf[0:0x80] = dos_hdr

        # PE Signature + COFF File Header
        # Characteristics: EXECUTABLE_IMAGE (0x0002) | LARGE_ADDRESS_AWARE (0x0020) | DLL (0x2000) = 0x2022
        struct.pack_into(
            "<4sHHIIIHH",
            file_buf,
            0x80,
            b"PE\x00\x00",
            0x8664,
            num_sections,
            0,
            0,
            0,
            opt_hdr_size,
            0x2022,
        )

        # Optional Header PE32+ (0x20B)
        opt_off = 0x80 + 24
        size_of_code = align_up(len(text_data), file_align)
        size_of_init_data = sum(align_up(len(raw), file_align) for _, _, _, raw, _ in pe_sections[1:])

        struct.pack_into(
            "<HBBIIIIIQIIHHHHHHIIIIHHQQQQII",
            file_buf,
            opt_off,
            0x020B,             # Magic (PE32+)
            14, 0,              # LinkerVersion
            size_of_code,
            size_of_init_data,
            0,                  # SizeOfUninitializedData
            entry_rva,          # AddressOfEntryPoint
            text_rva,           # BaseOfCode
            image_base,         # ImageBase
            sec_align,          # SectionAlignment
            file_align,         # FileAlignment
            6, 1,               # Major/MinorOperatingSystemVersion (Windows 7 = 6.1)
            6, 1,               # Major/MinorImageVersion
            6, 1,               # Major/MinorSubsystemVersion (Windows 7 = 6.1)
            0,                  # Win32VersionValue
            size_of_image,      # SizeOfImage
            size_of_headers,    # SizeOfHeaders
            0,                  # CheckSum (filled at end)
            2,                  # Subsystem (WINDOWS_GUI)
            0x0160,             # DllCharacteristics: HIGH_ENTROPY_VA | DYNAMIC_BASE | NX_COMPAT
            0x100000,           # SizeOfStackReserve
            0x1000,             # SizeOfStackCommit
            0x100000,           # SizeOfHeapReserve
            0x1000,             # SizeOfHeapCommit
            0,                  # LoaderFlags
            16,                 # NumberOfRvaAndSizes
        )

        # Data Directories
        dd_off = opt_off + 112
        data_dirs = [
            (edata_rva, len(edata_bytes)),   # 0: Export
            (imp_dir_rva, imp_dir_sz),       # 1: Import
            (0, 0),                          # 2: Resource
            (pdata_rva, pdata_dir_size),     # 3: Exception (.pdata)
            (0, 0),                          # 4: Security
            (reloc_rva, len(reloc_bytes)),   # 5: BaseReloc
            (0, 0),                          # 6: Debug
            (0, 0),                          # 7: Architecture
            (0, 0),                          # 8: GlobalPtr
            (0, 0),                          # 9: TLS
            (0, 0),                          # 10: LoadConfig
            (0, 0),                          # 11: BoundImport
            (iat_rva, iat_sz),               # 12: IAT
            (0, 0),                          # 13: DelayImport
            (0, 0),                          # 14: CLR
            (0, 0),                          # 15: Reserved
        ]
        for i, (rva, sz) in enumerate(data_dirs):
            struct.pack_into("<II", file_buf, dd_off + i * 8, rva, sz)

        # Section Headers + Section Raw Data
        sec_tbl_off = opt_off + opt_hdr_size
        cur_raw_ptr = size_of_headers
        for idx, (sname, vsize, rva, raw, chars) in enumerate(pe_sections):
            raw_sz = align_up(len(raw), file_align) if len(raw) > 0 else 0
            raw_ptr = cur_raw_ptr if raw_sz > 0 else 0
            struct.pack_into(
                "<8sIIIIIIHHI",
                file_buf,
                sec_tbl_off + idx * 40,
                sname,
                vsize,
                rva,
                raw_sz,
                raw_ptr,
                0,
                0,
                0,
                0,
                chars,
            )
            if raw_sz > 0:
                padded = raw + b"\x00" * (raw_sz - len(raw))
                file_buf.extend(padded)
                cur_raw_ptr += raw_sz

        checksum_off = opt_off + 64
        chk = compute_pe_checksum(bytes(file_buf), checksum_off)
        struct.pack_into("<I", file_buf, checksum_off, chk)

        os.makedirs(os.path.dirname(os.path.abspath(out_dll)), exist_ok=True)
        with open(out_dll, "wb") as f:
            f.write(file_buf)

        if shutil.which("objdump"):
            dis = subprocess.check_output(["objdump", "-d", out_dll], text=True)
            for forbidden in ("%xmm", "%ymm", "%zmm", "%mm", "movaps", "movups", "movdqa", "movdqu", "addr32", "(bad)"):
                if forbidden in dis:
                    raise RuntimeError(f"Forbidden instruction/register {forbidden!r} found in {out_dll}!")

        print(f"Built {out_dll}: {len(file_buf):,} bytes, CheckSum=0x{chk:08x}, DIR64 relocs={len(dir64_vas)}")


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    repo_root = os.path.dirname(here)

    win7fix_out = os.path.join(repo_root, "win7fix.dll")
    icu_root_out = os.path.join(repo_root, "icu.dll")
    icu_plugin_out = os.path.join(repo_root, "Spaceflight Simulator_Data", "Plugins", "x86_64", "icu.dll")

    build_dll_via_gcc_ld(
        c_source=os.path.join(here, "src", "win7fix.c"),
        out_dll=win7fix_out,
        dll_name="win7fix.dll",
        image_base=0x290000000,
        imports_map=WIN7FIX_IMPORTS,
        export_names=WIN7FIX_EXPORTS,
    )

    build_dll_via_gcc_ld(
        c_source=os.path.join(here, "src", "icu_win7.c"),
        out_dll=icu_root_out,
        dll_name="icu.dll",
        image_base=0x291000000,
        imports_map=ICU_IMPORTS,
        export_names=ICU_EXPORTS,
    )

    if os.path.isdir(os.path.dirname(icu_plugin_out)):
        shutil.copy2(icu_root_out, icu_plugin_out)
        print(f"Copied {icu_plugin_out}")


if __name__ == "__main__":
    main()
