#!/usr/bin/env python3
"""
apply_lowcard_fps_and_cheats.py
Deterministic Windows 7 / 10 / 11 (x64) Old-to-New GPU Optimizer, Blur Eliminator,
Mouse / Card-Click Fixer, and Challenge-Mode Cheats Unlocker
Target: Spaceflight Simulator 1.6.00.16 (Unity 6000.1.17f1 x64)

Applies exact, byte-length-preserving, idempotent patches:
1. Spaceflight Simulator_Data/Managed/Assembly-CSharp.dll:
   - SFS.WorldBase.WorldMode.get_AllowsCheats (RVA 0x39055): return true so Challenge Mode
     worlds allow Cheats without forcing conversion to Sandbox.
   - VideoSettingsPC.Data..ctor (RVA 0x71444): default verticalSync=0, cameraShake=false, FXAA=false.
   - VideoSettingsPC.Apply (RVA 0x13af4): allow custom & native resolutions on all GPU drivers.
   - FXAA.OnRenderImage (RVA 0x6954): disable FXAA camera post-process MonoBehaviour when Off.
   - TranslucentImageSource.OnRenderImage (RVA 0xff4c): disable camera ProgressiveBlur multi-pass
     RenderTexture blitting for sharp menus/modals and massive FPS gains on old/integrated GPUs.
   - TranslucentImage.Start (RVA 0xf680), LateUpdate (RVA 0xf730), ModifyMesh (RVA 0xf814):
     switch all 150+ UI cards & modal dimmers from _BlurTex shader to single-draw-call batched
     UI/Default with crisp dark-navy card styling (zero white blur smear, zero VertexHelper GC).
   - SFS.Input.InputManager.TouchEnd (RVA 0x58918) & HasMoved (RVA 0x58b90):
     raise click timeout (0.35s -> 2.5s) and movement jitter tolerance (0.6% -> 1.5%) so low-FPS
     frames and normal mouse clicks never drop UI card, category, button, or part clicks.
   - PickGridUI.<CreateParts>g__OnHold|0 (RVA 0x74be4) & Part_Utility.RaycastParts (RVA 0x5d288):
     lower sidebar part-pull threshold (25px -> 10px), tighten vertical scroll lock (0.95 -> 0.985),
     and widen thin-part click tolerance (0.10 -> 0.25) for responsive part picking & clicking.
2. Spaceflight Simulator_Data/level0 & level3 (Unity SerializedFile v22):
   - level0 CreateWorldMenu Challenge UI: remove Strikethrough style on "Cheats:", restore full
     CanvasGroup alpha (1.0), and set MoveModule (pid=6091) time/targetTime localValue=1.0d.
   - level0 & level3 background Star(Clone) GameObjects: keep 1 in 12 active (~107 stars).
3. Spaceflight Simulator_Data/boot.config & Saving/Settings/VideoSettings.txt:
   - Auto-native borderless fullscreen resolution ({0, 0}, windowMode=1) for 1:1 mouse coordinates
     out of the box across Windows 7, Windows 10, and Windows 11 (64-bit), 144 FPS, FXAA Off.
"""

import os
import struct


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


def replace_once_idempotent(buf: bytearray, old_pat: bytes, new_pat: bytes, label: str) -> None:
    assert len(old_pat) == len(new_pat), f"{label}: length mismatch"
    cnt_old = buf.count(old_pat)
    if cnt_old == 1:
        idx = buf.index(old_pat)
        buf[idx : idx + len(old_pat)] = new_pat
    else:
        assert cnt_old == 0 and buf.count(new_pat) == 1, (
            f"{label}: expected pattern not found uniquely (old={cnt_old}, new={buf.count(new_pat)})"
        )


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
        "02157d860e0004"  # fps = -1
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
    assert (b[off_apply + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_apply + 4)[0] == 246
    apply_slice = bytearray(b[off_apply + 12 : off_apply + 12 + 246])
    replace_once_idempotent(
        apply_slice,
        bytes.fromhex("287600002b2c33"),
        bytes.fromhex("287600002b2600"),
        "VideoSettingsPC.Apply",
    )
    b[off_apply + 12 : off_apply + 12 + 246] = apply_slice

    # 4. FXAA.OnRenderImage (RVA 0x6954, fat header 12B + 89B IL)
    off_fxaa = rva2off(0x6954)
    assert (b[off_fxaa + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_fxaa + 4)[0] == 89
    fxaa_slice = bytearray(b[off_fxaa + 12 : off_fxaa + 12 + 89])
    replace_once_idempotent(
        fxaa_slice,
        bytes.fromhex("2d08030428a601000a2a"),
        bytes.fromhex("2d08021628f300000a2a"),
        "FXAA.OnRenderImage",
    )
    b[off_fxaa + 12 : off_fxaa + 12 + 89] = fxaa_slice

    # 5. TranslucentImageSource.OnRenderImage (RVA 0xff4c, fat header 12B + 173B IL)
    #    Disable camera ProgressiveBlur post-processing: this.enabled = false; Graphics.Blit(src, dst); return;
    off_tis = rva2off(0xFF4C)
    assert (b[off_tis + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_tis + 4)[0] == 173
    tis_old_prefix = bytes.fromhex("28b300000a027bb801000459")
    tis_new_body = bytes.fromhex("021628f300000a030428a601000a2a") + (b"\x00" * (173 - 15))
    cur_tis = bytes(b[off_tis + 12 : off_tis + 12 + 173])
    assert cur_tis.startswith(tis_old_prefix) or cur_tis == tis_new_body, "Unexpected IL at TranslucentImageSource.OnRenderImage"
    b[off_tis + 12 : off_tis + 12 + 173] = tis_new_body

    # 6. TranslucentImage.Start (RVA 0xf680, fat header 12B + 113B IL)
    #    base.Start(); this.material = null; crisp dark card / modal dimmer colors without _BlurTex!
    off_ti_start = rva2off(0xF680)
    assert (b[off_ti_start + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_ti_start + 4)[0] == 113
    ti_start_old_prefix = bytes.fromhex("0228a903000a022828030006")
    ti_start_new = (
        bytes.fromhex(
            "0228a903000a"          # base.Start()
            "02146f8b05000a"        # this.material = null (batched UI/Default)
            "026f6107000a"          # this.color
            "7bdc07000a"            # .a
            "25"                    # dup
            "220000403f"            # 0.75f
            "3147"                  # bge.s DONE (0x20 + 0x47 = 0x67: pop; ret)
            "22cdcc4c3d"            # 0.05f
            "3120"                  # bge.s CARD (0x27 + 0x20 = 0x47)
            # DIMMER (a < 0.05f): Color(0.02f, 0.04f, 0.09f, 0.55f)
            "02"
            "220ad7a33c"
            "228fc2233d"
            "227b14b83d"
            "22cdcc0c3f"
            "737102000a"            # newobj Color::.ctor(r,g,b,a)
            "6ff600000a"            # this.color = ...
            "2a"                    # ret (at 0x46)
            # CARD (0.05f <= a < 0.75f): Color(0.06f, 0.08f, 0.14f, 0.90f)
            "02"                    # (at 0x47)
            "22f628753d"
            "220ad7a33d"
            "228fc20f3e"
            "226666663f"
            "737102000a"            # newobj Color::.ctor(r,g,b,a)
            "6ff600000a"            # this.color = ...
            "2a"                    # ret (at 0x66)
            # DONE (a >= 0.75f, e.g. cyan selected button):
            "262a"                  # pop; ret (at 0x67..0x68 = 105 bytes)
        )
        + (b"\x00" * (113 - 105))
    )
    assert len(ti_start_new) == 113
    cur_ti_start = bytes(b[off_ti_start + 12 : off_ti_start + 12 + 113])
    assert cur_ti_start.startswith(ti_start_old_prefix) or cur_ti_start == ti_start_new, "Unexpected IL at TranslucentImage.Start"
    struct.pack_into("<H", b, off_ti_start + 2, 6)  # maxstack = 6 (ldarg.0 + 4 floats)
    b[off_ti_start + 12 : off_ti_start + 12 + 113] = ti_start_new

    # 7. TranslucentImage.LateUpdate (RVA 0xf730, 213B) & ModifyMesh (RVA 0xf814, 88B) -> ret
    off_ti_lu = rva2off(0xF730)
    assert (b[off_ti_lu + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_ti_lu + 4)[0] == 213
    ti_lu_old_prefix = bytes.fromhex("7ea60100041428da00000a")
    ti_lu_new = b"\x2a" + (b"\x00" * 212)
    cur_ti_lu = bytes(b[off_ti_lu + 12 : off_ti_lu + 12 + 213])
    assert cur_ti_lu.startswith(ti_lu_old_prefix) or cur_ti_lu == ti_lu_new
    b[off_ti_lu + 12 : off_ti_lu + 12 + 213] = ti_lu_new

    off_ti_mm = rva2off(0xF814)
    assert (b[off_ti_mm + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_ti_mm + 4)[0] == 88
    ti_mm_old_prefix = bytes.fromhex("73b303000a0a0306")
    ti_mm_new = b"\x2a" + (b"\x00" * 87)
    cur_ti_mm = bytes(b[off_ti_mm + 12 : off_ti_mm + 12 + 88])
    assert cur_ti_mm.startswith(ti_mm_old_prefix) or cur_ti_mm == ti_mm_new
    b[off_ti_mm + 12 : off_ti_mm + 12 + 88] = ti_mm_new

    # 8. InputManager.TouchEnd (RVA 0x58918, 99B): click timeout 0.35f -> 2.5f
    off_te = rva2off(0x58918)
    assert (b[off_te + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_te + 4)[0] == 99
    te_slice = bytearray(b[off_te + 12 : off_te + 12 + 99])
    replace_once_idempotent(
        te_slice,
        bytes.fromhex("223333b33e"),  # ldc.r4 0.35f
        bytes.fromhex("2200002040"),  # ldc.r4 2.50f
        "InputManager.TouchEnd",
    )
    b[off_te + 12 : off_te + 12 + 99] = te_slice

    # 9. InputManager.HasMoved (RVA 0x58b90, 46B): jitter threshold 0.006f -> 0.015f
    off_hm = rva2off(0x58B90)
    assert (b[off_hm + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_hm + 4)[0] == 46
    hm_slice = bytearray(b[off_hm + 12 : off_hm + 12 + 46])
    replace_once_idempotent(
        hm_slice,
        bytes.fromhex("22a69bc43b"),  # ldc.r4 0.006f
        bytes.fromhex("22f6287c3c"),  # ldc.r4 0.015f
        "InputManager.HasMoved",
    )
    b[off_hm + 12 : off_hm + 12 + 46] = hm_slice

    # 10. PickGridUI.<CreateParts>g__OnHold|0 (RVA 0x74be4, 270B):
    #     drag pull threshold 25f -> 10f; vertical scroll lock 0.95f -> 0.985f
    off_pg = rva2off(0x74BE4)
    assert (b[off_pg + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_pg + 4)[0] == 270
    pg_slice = bytearray(b[off_pg + 12 : off_pg + 12 + 270])
    replace_once_idempotent(
        pg_slice,
        bytes.fromhex("220000c841"),  # ldc.r4 25.0f
        bytes.fromhex("2200002041"),  # ldc.r4 10.0f
        "PickGridUI.OnHold drag distance",
    )
    replace_once_idempotent(
        pg_slice,
        bytes.fromhex("223333733f"),  # ldc.r4 0.95f
        bytes.fromhex("22ec517c3f"),  # ldc.r4 0.985f
        "PickGridUI.OnHold scroll angle",
    )
    b[off_pg + 12 : off_pg + 12 + 270] = pg_slice

    # 11. Part_Utility.RaycastParts (RVA 0x5d288, 146B): thin-part click tolerance 0.1f -> 0.25f
    off_rp = rva2off(0x5D288)
    assert (b[off_rp + 1] >> 4) * 4 == 12 and struct.unpack_from("<I", b, off_rp + 4)[0] == 146
    rp_slice = bytearray(b[off_rp + 12 : off_rp + 12 + 146])
    replace_once_idempotent(
        rp_slice,
        bytes.fromhex("22cdcccc3d"),  # ldc.r4 0.10f
        bytes.fromhex("220000803e"),  # ldc.r4 0.25f
        "Part_Utility.RaycastParts",
    )
    b[off_rp + 12 : off_rp + 12 + 146] = rp_slice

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
        "gfx-threading-mode=1\n"
        "job-worker-count=2\n"
        "wait-for-native-debugger=0\n"
        "hdr-display-enabled=0\n"
        "gc-max-time-slice=2\n"
        "build-guid=15e71209ebc24fae81f5b785020f0314\n"
    )
    with open(boot_cfg, "w", encoding="ascii", newline="\n") as f:
        f.write(boot_text)

    # Default to Borderless Native ({0, 0}, windowMode=1): VideoSettingsPC.Apply resolves {0, 0}
    # to the exact physical monitor resolution on Windows 7 / 10 / 11 (x64) for 1:1 mouse X/Y.
    for settings_dir in (
        os.path.join(root, "Spaceflight Simulator_Data", "Saving", "Settings"),
        os.path.join(root, "Saving", "Settings"),
    ):
        os.makedirs(settings_dir, exist_ok=True)
        vs_path = os.path.join(settings_dir, "VideoSettings.txt")
        vs_json = (
            "{\n"
            '  "windowMode": 1,\n'
            '  "currentResolution": {\n'
            '    "x": 0.0,\n'
            '    "y": 0.0\n'
            "  },\n"
            '  "uiScale": 1.0,\n'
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
    print("[OK] Wrote Win 7/10/11 x64 boot.config & native 1:1 144-FPS VideoSettings.txt")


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
