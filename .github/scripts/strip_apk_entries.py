#!/usr/bin/env python3
"""Copy a zip/apk while dropping entries under one or more path prefixes.

Used to build the slim APK variant: `assets/SignatureKiller/origin.apk` is a
complete second copy of an APK (86.5 MB) that only exists so the signature-killer
patch can answer licence checks. Dropping it cuts the install footprint by a
third, but it breaks the archive's signature, so the result must be re-signed.

Usage:
    python3 strip_apk_entries.py in.apk out.apk --drop assets/SignatureKiller/
    python3 strip_apk_entries.py in.apk out.apk --drop assets/SignatureKiller/ META-INF/
    python3 strip_apk_entries.py --self-test
"""

from __future__ import annotations

import argparse
import os
import sys
import tempfile
import zipfile


def strip(src: str, dst: str, drops):
    kept = removed = 0
    removed_bytes = kept_bytes = 0
    with zipfile.ZipFile(src) as zi, zipfile.ZipFile(dst, "w", zipfile.ZIP_DEFLATED) as zo:
        for info in zi.infolist():
            if any(info.filename.startswith(p) for p in drops):
                removed += 1
                removed_bytes += info.file_size
                continue
            data = zi.read(info.filename)
            new = zipfile.ZipInfo(info.filename, date_time=info.date_time)
            new.external_attr = info.external_attr
            # Keep the original storage method: resources.arsc and some assets must
            # stay STORED (uncompressed) or the package will not load on API 30+.
            new.compress_type = info.compress_type
            zo.writestr(new, data)
            kept += 1
            kept_bytes += info.file_size
    return kept, removed, kept_bytes, removed_bytes


def self_test() -> int:
    with tempfile.TemporaryDirectory() as td:
        src = os.path.join(td, "in.apk")
        dst = os.path.join(td, "out.apk")
        with zipfile.ZipFile(src, "w") as z:
            z.writestr("AndroidManifest.xml", b"manifest")
            z.writestr("lib/armeabi-v7a/libil2cpp.so", b"\x7fELF" * 100)
            z.writestr("assets/SignatureKiller/origin.apk", b"PK" * 1000)
            z.writestr(zipfile.ZipInfo("resources.arsc"), b"\x02\x00\x0c\x00", zipfile.ZIP_STORED)
        kept, removed, _, removed_bytes = strip(src, dst, ["assets/SignatureKiller/"])
        with zipfile.ZipFile(dst) as z:
            names = z.namelist()
        problems = []
        if kept != 3 or removed != 1:
            problems.append("counts kept=%d removed=%d" % (kept, removed))
        if any("SignatureKiller" in n for n in names):
            problems.append("dropped entry still present")
        if "AndroidManifest.xml" not in names or "lib/armeabi-v7a/libil2cpp.so" not in names:
            problems.append("kept entries missing: %s" % names)
        with zipfile.ZipFile(dst) as z:
            if z.getinfo("resources.arsc").compress_type != zipfile.ZIP_STORED:
                problems.append("resources.arsc was recompressed")
        if removed_bytes != 2000:
            problems.append("removed_bytes=%d" % removed_bytes)
        if os.path.getsize(dst) >= os.path.getsize(src):
            problems.append("output not smaller")
        if problems:
            print("SELF-TEST FAILED: " + "; ".join(problems), file=sys.stderr)
            return 1
    print("self-test OK")
    return 0


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("src", nargs="?")
    ap.add_argument("dst", nargs="?")
    ap.add_argument("--drop", nargs="+", default=[])
    ap.add_argument("--self-test", action="store_true")
    args = ap.parse_args(argv)
    if args.self_test:
        return self_test()
    if not args.src or not args.dst:
        ap.error("src and dst are required")
    kept, removed, kept_bytes, removed_bytes = strip(args.src, args.dst, args.drop)
    print("kept %d entries (%.1f MB), dropped %d entries (%.1f MB)"
          % (kept, kept_bytes / 1048576.0, removed, removed_bytes / 1048576.0))
    if not kept:
        print("refusing to write an empty archive", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
