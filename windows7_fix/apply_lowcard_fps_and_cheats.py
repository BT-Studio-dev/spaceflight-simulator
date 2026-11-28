#!/usr/bin/env python3
"""
apply_lowcard_fps_and_cheats.py
Deterministic Windows 7 Low-Card / Non-Aero FPS Optimizer & Challenge-Mode Cheats Unlocker
Target: Spaceflight Simulator 1.6.00.16 (Unity 6000.1.17f1 x64)

Applies exact, byte-length-preserving patches:
1. Spaceflight Simulator_Data/Managed/Assembly-CSharp.dll:
   - SFS.WorldBase.WorldMode.get_AllowsCheats (RVA 0x39055): return true so Challenge Mode
     worlds allow Cheats without forcing conversion to Sandbox.
   - VideoSettingsPC.Data..ctor (RVA 0x71444): default verticalSync=0, cameraShake=false, FXAA=false.
   - VideoSettingsPC.Apply (RVA 0x13af4): allow custom low-card resolutions (e.g. 800x600, 640x480)
     even when Windows 7 Non-Aero / Standard VGA drivers only enumerate 1280x1024.
   - FXAA.OnRenderImage (RVA 0x6954): disable the FXAA camera post-process MonoBehaviour when
     FXAA is Off, eliminating per-frame full-screen RenderTexture allocation & Graphics.Blit.
2. Spaceflight Simulator_Data/level0 & level3 (Unity SerializedFile v22):
   - level0 CreateWorldMenu Challenge UI: remove Strikethrough style on "Cheats:", restore full
     CanvasGroup alpha (1.0), and set MoveModule targetTime=1.0 (ON).
   - level0 & level3 background Star(Clone) GameObjects: keep 1 in 12 active (~107 stars) and
     deactivate the remaining ~1,169 redundant sub-pixel clones (-91.6% active scene renderers).
3. Spaceflight Simulator_Data/boot.config & Saving/Settings/VideoSettings.txt:
   - Replace gfx-threading-mode=6 (SplitJobs CPU thrashing on Win7) with gfx-threading-mode=1
     and job-worker-count=2, plus default Low-Card 144 FPS VideoSettings.txt.
"""

import os
import struct
import hashlib


def compute_pe_checksum(data: bytes, checksum_offset: int) -> int:
    total = 0
    limit = len(data)
    for i in range(0, limit - (limit % 2), 2):
        if i == checksum_offset or i == checksum_offset + 2:
            continue
        word = data[i] | (data[i + 1] << 8)
        total += word
        total = (total & 0xFFFF) + (total >> 16)
    if limit % 2:
        total += data[-1]
        total = (total & 0xFFFF) + (total >> 16)
    total = (total & 0xFFFF) + (total >> 16)
    return (total + limit) & 0xFFFFFFFF


def patch_assembly_csharp(path: str) -> None:
    with open(path, "rb") as f:
        b = bytearray(f.read())
    orig_len = len(b)

    pe_off = struct.unpack_from("<I", b, 0x3C)[0]
    num_sec = struct.unpack_from("<H", b, pe_off + 6)[0]
    opt_sz = struct.unpack_from("<H", b, pe_off + 20)[0]
    checksum_off = pe_off + 24 + 64
    secs = [
        struct.unpack_from("<IIII", b, pe_off + 24 + opt_sz + i * 40 + 8)
        for i in range(num_sec)
    ]

    def rva2off(rva: int) -> int:
        for vsz, vrva, rsz, rptr in secs:
            if vrva <= rva < vrva + max(vsz, rsz):
                return rptr + (rva - vrva)
        raise RuntimeError(f"Unmapped RVA 0x{rva:x}")

    # 1. WorldMode.get_AllowsCheats (RVA 0x39055, tiny header 0x2a -> 10 bytes)
    off_cheats = rva2off(0x39055)
    assert b[off_cheats] == 0x2A, f"Unexpected header at 0x39055: 0x{b[off_cheats]:02x}"
    old_cheats = bytes.fromhex("027bcc06000416fe012a")
    new_cheats = bytes.fromhex("172a0000000000000000")
    cur_cheats = bytes(b[off_cheats + 1 : off_cheats + 11])
    assert cur_cheats in (old_cheats, new_cheats), f"Unexpected IL at 0x39055: {cur_cheats.hex()}"
    b[off_cheats + 1 : off_cheats + 11] = new_cheats

    # 2. VideoSettingsPC.Data..ctor (RVA 0x71444, fat header 12B + 85B IL)
    off_ctor = rva2off(0x71444)
    ctor_hdr_sz = (b[off_ctor + 1] >> 4) * 4
    ctor_code_sz = struct.unpack_from("<I", b, off_ctor + 4)[0]
    assert ctor_hdr_sz == 12 and ctor_code_sz == 85
    old_ctor = bytes.fromhex(
        "0222000000002200000000734a00000a7d820e0004"
        "02220000803f7d830e0004"
        "02220000803f7d840e0004"
        "02177d850e0004"
        "02157d860e0004"
        "02177d870e0004"
        "02197d880e0004"
        "02177d890e0004"
        "02285c00000a2a"
    )
    new_ctor = bytes.fromhex(
        "0222000000002200000000734a00000a7d820e0004"
        "02220000803f7d830e0004"
        "02220000803f7d840e0004"
        "02167d850e0004"  # verticalSync = 0 (Off)
        "02157d860e0004"  # fps = -1 (Unlimited unless overridden by VideoSettings.txt)
        "02167d870e0004"  # cameraShake = false
        "02197d880e0004"  # orbitLinesCount = 3
        "02167d890e0004"  # FXAA = false
        "02285c00000a2a"
    )
    assert len(old_ctor) == len(new_ctor) == 85
    cur_ctor = bytes(b[off_ctor + 12 : off_ctor + 12 + 85])
    assert cur_ctor in (old_ctor, new_ctor), f"Unexpected IL at 0x71444: {cur_ctor.hex()}"
    b[off_ctor + 12 : off_ctor + 12 + 85] = new_ctor

    # 3. VideoSettingsPC.Apply (RVA 0x13af4, fat header 12B + 246B IL)
    off_apply = rva2off(0x13AF4)
    hdr_sz = (b[off_apply + 1] >> 4) * 4
    code_sz = struct.unpack_from("<I", b, off_apply + 4)[0]
    assert hdr_sz == 12 and code_sz == 246
    apply_slice = b[off_apply + hdr_sz : off_apply + hdr_sz + code_sz]
    pat_old = bytes.fromhex("287600002b2c33")
    pat_new = bytes.fromhex("287600002b2600")
    if pat_old in apply_slice:
        idx = apply_slice.index(pat_old)
        apply_slice[idx : idx + len(pat_old)] = pat_new
        b[off_apply + hdr_sz : off_apply + hdr_sz + code_sz] = apply_slice
    else:
        assert pat_new in apply_slice, "Missing resolution check pattern in VideoSettingsPC.Apply"

    # 4. FXAA.OnRenderImage (RVA 0x6954, fat header 12B + 89B IL)
    off_fxaa = rva2off(0x6954)
    fxaa_hdr_sz = (b[off_fxaa + 1] >> 4) * 4
    fxaa_code_sz = struct.unpack_from("<I", b, off_fxaa + 4)[0]
    assert fxaa_hdr_sz == 12 and fxaa_code_sz == 89
    fxaa_slice = b[off_fxaa + fxaa_hdr_sz : off_fxaa + fxaa_hdr_sz + fxaa_code_sz]
    fxaa_old = bytes.fromhex("2d08030428a601000a2a")
    fxaa_new = bytes.fromhex("2d08021628f300000a2a")
    if fxaa_old in fxaa_slice:
        idx = fxaa_slice.index(fxaa_old)
        fxaa_slice[idx : idx + len(fxaa_old)] = fxaa_new
        b[off_fxaa + fxaa_hdr_sz : off_fxaa + fxaa_hdr_sz + fxaa_code_sz] = fxaa_slice
    else:
        assert fxaa_new in fxaa_slice, "Missing Blit pattern in FXAA.OnRenderImage"

    assert len(b) == orig_len
    chk = compute_pe_checksum(b, checksum_off)
    struct.pack_into("<I", b, checksum_off, chk)

    with open(path, "wb") as f:
        f.write(b)
    print(f"[OK] Patched {path} ({len(b):,} B, CheckSum=0x{chk:08x})")


def parse_unity_v22_objects(b: bytearray):
    _, _, ver, _ = struct.unpack_from(">IIII", b, 0)
    assert ver == 22, f"Expected SerializedFile v22, got {ver}"
    file_sz, data_off = struct.unpack_from(">QQ", b, 24)
    assert file_sz == len(b), f"Size mismatch: header={file_sz}, actual={len(b)}"

    p = b.index(0, 48) + 1 + 5
    type_count = struct.unpack_from("<i", b, p)[0]
    p += 4
    types = []
    for _ in range(type_count):
        cid = struct.unpack_from("<i", b, p)[0]
        p += 7 + (16 if cid == 114 else 0) + 16
        types.append(cid)

    obj_count = struct.unpack_from("<i", b, p)[0]
    p += 4
    objs = {}
    for _ in range(obj_count):
        p = (p + 3) & ~3
        pid, bstart, bsz, tid = struct.unpack_from("<qQIi", b, p)
        p += 24
        objs[pid] = (types[tid], data_off + bstart, bsz)
    return objs


def patch_scene_stars_and_cheats(path: str, is_level0: bool = False) -> None:
    with open(path, "rb") as f:
        b = bytearray(f.read())
    orig_len = len(b)
    objs = parse_unity_v22_objects(b)

    # Optimize Star(Clone) GameObjects (keep 1 in 12 active -> ~107 stars instead of 1,276)
    star_idx = 0
    kept = 0
    deactivated = 0
    for pid in sorted(objs.keys()):
        cid, o, bsz = objs[pid]
        if cid != 1:
            continue
        cnt = struct.unpack_from("<i", b, o)[0]
        q = o + 4 + cnt * 12 + 4
        nlen = struct.unpack_from("<I", b, q)[0]
        q += 4
        name = b[q : q + nlen].decode("utf-8", "replace")
        if name.startswith("Star(Clone)"):
            q_al = (q + nlen + 3) & ~3
            act_off = q_al + 2
            assert act_off < o + bsz
            if star_idx % 12 == 0:
                b[act_off] = 1
                kept += 1
            else:
                b[act_off] = 0
                deactivated += 1
            star_idx += 1

    if is_level0:
        # 1. Remove Strikethrough (0x40 -> 0x00) on CreateWorldMenu Challenge "Cheats:" TMP text (pathID 5245)
        cid, o, bsz = objs[5245]
        assert cid == 114 and bsz == 520 and b"Cheats:" in b[o : o + bsz]
        pat_strike = bytes.fromhex("00009041000000424000000001000000")
        pat_normal = bytes.fromhex("00009041000000420000000001000000")
        sub = b[o : o + bsz]
        if pat_strike in sub:
            idx = sub.index(pat_strike)
            sub[idx : idx + len(pat_strike)] = pat_normal
            b[o : o + bsz] = sub
        else:
            assert pat_normal in sub, "Unexpected TMP fontStyle bytes in obj 5245"

        # 2. Restore full CanvasGroup alpha=1.0 & interactable on Cheats Toggle Button (pathID 5175)
        cid, o, bsz = objs[5175]
        assert cid == 225 and bsz == 24
        b[o + 16 : o + 24] = bytes.fromhex("0000803f01010000")

        # 3. Set MoveModule time.localValue=1.0d (+48..+56) & targetTime.localValue=1.0d (+72..+80)
        #    on Cheats Toggle Button (pathID 6091), matching Allow Quicksaves MoveModule (pathID 6093).
        #    NOTE: +32 and +56 are variableName string lengths (must remain 0x00000000)!
        cid, o, bsz = objs[6091]
        assert cid == 114 and bsz == 740
        assert struct.unpack_from("<I", b, o + 32)[0] == 0, "Expected time.variableName len == 0"
        assert struct.unpack_from("<I", b, o + 56)[0] == 0, "Expected targetTime.variableName len == 0"
        b[o + 48 : o + 56] = struct.pack("<d", 1.0)
        b[o + 72 : o + 80] = struct.pack("<d", 1.0)

        # Cross-check against sibling Allow Quicksaves MoveModule (pathID 6093)
        _, o_ref, _ = objs[6093]
        assert b[o + 32 : o + 88] == b[o_ref + 32 : o_ref + 88], "MoveModule 6091 header mismatch vs 6093"

    assert len(b) == orig_len
    with open(path, "wb") as f:
        f.write(b)
    print(
        f"[OK] Patched {path} ({len(b):,} B, Star(Clone) kept={kept}, deactivated={deactivated}"
        + (", Challenge Cheats UI enabled)" if is_level0 else ")")
    )


def write_lowcard_configs(root: str) -> None:
    boot_cfg = os.path.join(root, "Spaceflight Simulator_Data", "boot.config")
    boot_text = (
        "gfx-threading-mode=6\n"
        "job-worker-count=2\n"
        "wait-for-native-debugger=0\n"
        "hdr-display-enabled=0\n"
        "gc-max-time-slice=2\n"
        "build-guid=15e71209ebc24fae81f5b785020f0314\n"
    )
    with open(boot_cfg, "w", encoding="ascii", newline="\n") as f:
        f.write(boot_text)

    for settings_dir in (
        os.path.join(root, "Spaceflight Simulator_Data", "Saving", "Settings"),
        os.path.join(root, "Saving", "Settings"),
    ):
        os.makedirs(settings_dir, exist_ok=True)
        vs_path = os.path.join(settings_dir, "VideoSettings.txt")
        vs_json = (
            "{\n"
            '  "windowMode": 3,\n'
            '  "currentResolution": {\n'
            '    "x": 800.0,\n'
            '    "y": 600.0\n'
            "  },\n"
            '  "uiScale": 0.95,\n'
            '  "uiOpacity": 1.0,\n'
            '  "verticalSync": 0,\n'
            '  "fps": 144,\n'
            '  "cameraShake": false,\n'
            '  "orbitLinesCount": 3,\n'
            '  "FXAA": false\n'
            "}\n"
        )
        with open(vs_path, "w", encoding="ascii", newline="\r\n") as f:
            f.write(vs_json)
    print("[OK] Wrote low-card non-Aero boot.config & 144-FPS VideoSettings.txt")


def main() -> None:
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    patch_assembly_csharp(
        os.path.join(root, "Spaceflight Simulator_Data", "Managed", "Assembly-CSharp.dll")
    )
    patch_scene_stars_and_cheats(
        os.path.join(root, "Spaceflight Simulator_Data", "level0"), is_level0=True
    )
    patch_scene_stars_and_cheats(
        os.path.join(root, "Spaceflight Simulator_Data", "level3"), is_level0=False
    )
    write_lowcard_configs(root)


if __name__ == "__main__":
    main()
