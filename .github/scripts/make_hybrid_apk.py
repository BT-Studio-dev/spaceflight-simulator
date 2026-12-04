#!/usr/bin/env python3
"""Assemble a 64-bit APK from an official arm64 build plus the patched payload.

A 32-bit-only APK cannot be turned into a 64-bit one: libil2cpp.so and libunity.so
are per-ABI machine code. But the *patch* on top of the game is not native code —
it is dex files plus an assets payload. So if an official 64-bit build of the same
version is supplied, the two can be combined:

    everything from the arm64 base  (manifest, native libraries, Unity data)
  + classes*.dex from the patched build (the injected patch)
  + assets/SignatureKiller/** unless --no-killer
  - the base's META-INF signature  (the result is re-signed afterwards)

The version gate is strict on purpose: mixing 1.7.00.0 dex with 1.6 native code
crashes at launch, so a mismatch aborts instead of producing a broken file.

Usage:
    python3 make_hybrid_apk.py --base official-arm64.apk --patch patched.apk out.apk
    python3 make_hybrid_apk.py --base a.apk --patch p.apk out.apk --no-killer
    python3 make_hybrid_apk.py --self-test
"""

from __future__ import annotations

import argparse
import os
import sys
import tempfile
import zipfile

SIGNATURE_EXT = (".RSA", ".DSA", ".EC", ".SF")
KILLER_PREFIX = "assets/SignatureKiller/"


def _is_signature(name: str) -> bool:
    if not name.startswith("META-INF/"):
        return False
    return name.upper().endswith(SIGNATURE_EXT) or name.upper().endswith("MANIFEST.MF")


def _is_dex(name: str) -> bool:
    return name.endswith(".dex") and "/" not in name


def abis(names):
    return sorted({n.split("/")[1] for n in names if n.startswith("lib/") and n.count("/") >= 2})


def read_manifest_facts(path: str):
    """package / versionName / versionCode, using the shared apk_report reader."""
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import apk_report  # noqa: WPS433 (local sibling module)

    return apk_report.inspect(path)


def assemble(base: str, patch: str, out: str, keep_killer=True, require_version=None):
    base_facts = read_manifest_facts(base)
    patch_facts = read_manifest_facts(patch)

    def say(msg):
        print(msg)

    say("base : %s v%s (%s) abis=%s"
        % (base_facts.get("package"), base_facts.get("versionName"),
           base_facts.get("versionCode"), base_facts.get("abis")))
    say("patch: %s v%s (%s) abis=%s"
        % (patch_facts.get("package"), patch_facts.get("versionName"),
           patch_facts.get("versionCode"), patch_facts.get("abis")))

    if base_facts.get("package") != patch_facts.get("package"):
        raise SystemExit("refusing: different package ids (%s vs %s)"
                         % (base_facts.get("package"), patch_facts.get("package")))
    if base_facts.get("versionName") != patch_facts.get("versionName"):
        raise SystemExit("refusing: base is %s but the patch is %s — different versions of "
                         "native code and dex/metadata crash at launch"
                         % (base_facts.get("versionName"), patch_facts.get("versionName")))
    if require_version and base_facts.get("versionName") != require_version:
        raise SystemExit("refusing: base version is %s, expected %s"
                         % (base_facts.get("versionName"), require_version))
    if not any("64" in a for a in (base_facts.get("abis") or [])):
        raise SystemExit("refusing: the base has no 64-bit native libraries (%s)"
                         % (base_facts.get("abis") or "none"))

    with zipfile.ZipFile(base) as zb, zipfile.ZipFile(patch) as zp:
        base_names = zb.namelist()
        patch_names = zp.namelist()
        patch_dex = [n for n in patch_names if _is_dex(n)]
        if not patch_dex:
            raise SystemExit("refusing: the patched build has no classes*.dex to take")
        killer = [n for n in patch_names if n.startswith(KILLER_PREFIX)] if keep_killer else []
        take_from_patch = dict.fromkeys(patch_dex + killer, True)

        written = set()
        dropped_signature = 0
        dropped_dex = 0
        with zipfile.ZipFile(out, "w") as zo:
            for info in zb.infolist():
                name = info.filename
                if _is_signature(name):
                    dropped_signature += 1
                    continue
                if _is_dex(name) and name in take_from_patch:
                    dropped_dex += 1          # the patched build's copy is added below
                    continue
                data = zb.read(name)
                new = zipfile.ZipInfo(name, date_time=info.date_time)
                new.external_attr = info.external_attr
                new.compress_type = info.compress_type   # resources.arsc must stay STORED
                zo.writestr(new, data)
                written.add(name)

            added = 0
            for name, _ in take_from_patch.items():
                info = zp.getinfo(name)
                data = zp.read(name)
                new = zipfile.ZipInfo(name, date_time=info.date_time)
                new.external_attr = info.external_attr
                new.compress_type = info.compress_type
                zo.writestr(new, data)
                written.add(name)
                added += 1

    facts = read_manifest_facts(out)
    out_abis = facts.get("abis") or []
    problems = []
    if not any("64" in a for a in out_abis):
        problems.append("result has no 64-bit library")
    if not facts.get("dex_files"):
        problems.append("result has no dex")
    if not any(n.startswith("classes") and n in patch_dex for n in written):
        problems.append("patched dex missing")
    if keep_killer and not any(n.startswith(KILLER_PREFIX) for n in written):
        problems.append("killer payload missing")
    if problems:
        raise SystemExit("hybrid is not usable: " + "; ".join(problems))

    say("result: %s v%s abis=%s dex=%d (dropped %d base dex, %d signature files, added %d)"
        % (facts.get("versionName"), facts.get("versionCode"), out_abis,
           len(facts.get("dex_files") or []), dropped_dex, dropped_signature, added))
    return facts


def self_test() -> int:
    with tempfile.TemporaryDirectory() as td:
        base = os.path.join(td, "base.apk")
        patch = os.path.join(td, "patch.apk")
        out = os.path.join(td, "out.apk")

        # Reuse the report reader's fixture builder by writing two tiny APKs whose
        # manifests it can parse.
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        import apk_report

        manifest = _fixture_manifest()
        def make2(path, abis_, dex, killer):
            with zipfile.ZipFile(path, "w") as z:
                z.writestr(zipfile.ZipInfo("resources.arsc"), b"\x02\x00", zipfile.ZIP_STORED)
                z.writestr("classes.dex", dex)
                z.writestr("META-INF/CERT.SF", b"sf")
                z.writestr("META-INF/CERT.RSA", b"cert")
                for a in abis_:
                    z.writestr("lib/%s/libil2cpp.so" % a, b"\x7fELF" * 8)
                if killer:
                    z.writestr(KILLER_PREFIX + "origin.apk", b"PK" * 64)
                z.writestr("AndroidManifest.xml", manifest)

        make2(base, ["arm64-v8a"], b"BASE-DEX", killer=False)
        make2(patch, ["armeabi-v7a"], b"PATCHED-DEX", killer=True)

        facts = assemble(base, patch, out, keep_killer=True)
        with zipfile.ZipFile(out) as z:
            names = z.namelist()
            dex = z.read("classes.dex")
            stored = z.getinfo("resources.arsc").compress_type == zipfile.ZIP_STORED
        problems = []
        if "lib/arm64-v8a/libil2cpp.so" not in names:
            problems.append("lost the 64-bit library")
        if "lib/armeabi-v7a/libil2cpp.so" in names:
            problems.append("kept the 32-bit library")
        if dex != b"PATCHED-DEX":
            problems.append("dex not taken from the patch")
        if any(n.startswith("META-INF/") for n in names):
            problems.append("old signature kept")
        if KILLER_PREFIX + "origin.apk" not in names:
            problems.append("killer payload not carried over")
        if not stored:
            problems.append("resources.arsc recompressed")
        if len(names) != len(set(names)):
            problems.append("duplicate entries in the output")
        if "arm64-v8a" not in (facts.get("abis") or []):
            problems.append("report does not see the 64-bit ABI")
        # A version mismatch must refuse rather than produce a broken chimera.
        old_patch = os.path.join(td, "old.apk")
        bad_manifest = _fixture_manifest(version_name="1.0.0")
        with zipfile.ZipFile(old_patch, "w") as z:
            z.writestr("classes.dex", b"OLD-DEX")
            z.writestr("AndroidManifest.xml", bad_manifest)
        try:
            assemble(base, old_patch, os.path.join(td, "bad.apk"))
        except SystemExit as exc:
            if "different versions" not in str(exc):
                problems.append("wrong refusal: %s" % exc)
        else:
            problems.append("mismatched versions were not refused")

        if problems:
            print("SELF-TEST FAILED: " + "; ".join(problems), file=sys.stderr)
            return 1
    print("self-test OK")
    return 0


def _fixture_manifest(version_name="1.2.3") -> bytes:
    """Same synthetic binary manifest the report reader is tested with."""
    import struct

    strings = ["versionCode", "versionName", "minSdkVersion", "targetSdkVersion",
               "manifest", "uses-sdk", "application", "package", "com.example.app", version_name]
    data = bytearray()
    offsets = []
    for s in strings:
        offsets.append(len(data))
        enc = s.encode("utf-8")
        data.append(len(enc))
        data.append(len(enc))
        data += enc
        data.append(0)
    pad = (4 - len(data) % 4) % 4
    data += b"\x00" * pad
    header_size = 28
    strings_start = header_size + 4 * len(strings)
    pool_size = strings_start + len(data)
    pool = bytearray(struct.pack("<HHIIIIII", 0x0001, header_size, pool_size,
                                 len(strings), 0, 0x100, strings_start, 0))
    for o in offsets:
        pool += struct.pack("<I", o)
    pool += data

    def elem(name_idx, attrs):
        ext = struct.pack("<IIHHHHHH", 0xFFFFFFFF, name_idx, 20, 20, len(attrs), 0, 0, 0)
        body = b""
        for aname, dtype, value in attrs:
            body += struct.pack("<IIIHBBI", 0xFFFFFFFF, aname, 0xFFFFFFFF, 8, 0, dtype, value)
        total = 16 + len(ext) + len(body)
        return struct.pack("<HHIII", 0x0102, 16, total, 1, 0xFFFFFFFF) + ext + body

    body = bytes(pool)
    body += elem(4, [(7, 0x03, 8), (0, 0x10, 42), (1, 0x03, 9)])
    body += elem(5, [(2, 0x10, 24), (3, 0x10, 34)])
    body += elem(6, [])
    return struct.pack("<HHI", 0x0003, 8, 8 + len(body)) + body


def main(argv):
    ap = argparse.ArgumentParser(description="Combine an official 64-bit build with a patched payload.")
    ap.add_argument("--base", help="official 64-bit APK (native code + Unity data)")
    ap.add_argument("--patch", help="patched APK (dex + signature-killer payload)")
    ap.add_argument("out", nargs="?", help="output APK")
    ap.add_argument("--no-killer", action="store_true", help="do not carry the signature-killer payload")
    ap.add_argument("--require-version", default=None, help="abort unless the base has this versionName")
    ap.add_argument("--self-test", action="store_true")
    args = ap.parse_args(argv)
    if args.self_test:
        return self_test()
    if not (args.base and args.patch and args.out):
        ap.error("--base, --patch and an output path are required")
    assemble(args.base, args.patch, args.out, keep_killer=not args.no_killer,
             require_version=args.require_version)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
