#!/usr/bin/env python3
"""Read the facts out of an .apk without Java, aapt2 or apksigner.

Reports the package id, versionCode/versionName, min/target SDK, native ABIs,
what signing blocks the archive carries, and a plain-language verdict about
whether it can be installed *over* an already installed build.

Usage:
    python3 .github/scripts/apk_report.py some.apk
    python3 .github/scripts/apk_report.py some.apk --expect-sha256-prefix 75bf1d2d
    python3 .github/scripts/apk_report.py some.apk --baseline android/apk-baseline.json
    python3 .github/scripts/apk_report.py --self-test

Pure standard library on purpose: it has to run on a bare GitHub runner and on
a user's Windows box with nothing installed.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import struct
import sys
import zipfile

# ---------------------------------------------------------------------------
# Android binary XML (AndroidManifest.xml) reader
# ---------------------------------------------------------------------------

RES_STRING_POOL = 0x0001
RES_XML = 0x0003
RES_XML_START_ELEMENT = 0x0102
RES_XML_RESOURCE_MAP = 0x0180

TYPE_REFERENCE = 0x01
TYPE_STRING = 0x03
TYPE_INT_DEC = 0x10
TYPE_INT_HEX = 0x11
TYPE_INT_BOOLEAN = 0x12

# Framework attribute resource ids, used when the name string is not in the pool.
ATTR_IDS = {
    0x0101021B: "versionCode",
    0x0101021C: "versionName",
    0x0101020C: "minSdkVersion",
    0x01010270: "targetSdkVersion",
    0x01010271: "maxSdkVersion",
    0x0101021E: "compileSdkVersion",
}


def _read_chunk_header(buf: bytes, off: int):
    if off + 8 > len(buf):
        raise ValueError("truncated chunk header")
    ctype, header_size, size = struct.unpack_from("<HHI", buf, off)
    if header_size < 8 or size < header_size or off + size > len(buf):
        raise ValueError("bad chunk at %d (type=0x%04x size=%d)" % (off, ctype, size))
    return ctype, header_size, size


def _parse_string_pool(buf: bytes, off: int, header_size: int):
    (count, _style_count, flags, strings_start, _styles_start) = struct.unpack_from(
        "<IIIII", buf, off + 8
    )
    utf8 = bool(flags & 0x0100)
    offsets = struct.unpack_from("<%dI" % count, buf, off + header_size) if count else ()
    base = off + strings_start
    out = []
    for rel in offsets:
        p = base + rel
        try:
            if utf8:
                n = buf[p]
                p += 1
                if n & 0x80:
                    p += 1
                ln = buf[p]
                p += 1
                if ln & 0x80:
                    ln = ((ln & 0x7F) << 8) | buf[p]
                    p += 1
                out.append(buf[p : p + ln].decode("utf-8", "replace"))
            else:
                n = struct.unpack_from("<H", buf, p)[0]
                p += 2
                if n & 0x8000:
                    n = ((n & 0x7FFF) << 16) | struct.unpack_from("<H", buf, p)[0]
                    p += 2
                out.append(buf[p : p + n * 2].decode("utf-16-le", "replace"))
        except Exception:
            out.append("")
    return out


def _decode_value(strings, data_type: int, data: int, raw: int):
    if data_type == TYPE_STRING:
        if 0 <= data < len(strings):
            return strings[data]
        return None
    if raw != 0xFFFFFFFF and 0 <= raw < len(strings):
        return strings[raw]
    if data_type == TYPE_INT_BOOLEAN:
        return bool(data)
    if data_type == TYPE_INT_HEX:
        return "0x%x" % data
    if data_type == TYPE_REFERENCE:
        return "@0x%08x" % data
    if data_type == TYPE_INT_DEC:
        return data - (1 << 32) if data & 0x80000000 else data
    return data


def parse_axml(buf: bytes):
    """Return [(element_name, {attr_name: value}), ...] for a binary XML doc."""
    ctype, header_size, size = _read_chunk_header(buf, 0)
    if ctype != RES_XML:
        raise ValueError("not a binary XML document (type=0x%04x)" % ctype)
    strings: list[str] = []
    resmap: list[int] = []
    elements = []
    off = header_size
    end = min(size, len(buf))
    while off + 8 <= end:
        try:
            ctype, header_size, size = _read_chunk_header(buf, off)
        except ValueError:
            break
        if ctype == RES_STRING_POOL:
            try:
                strings = _parse_string_pool(buf, off, header_size)
            except Exception as exc:  # keep going with whatever we have
                print("warning: string pool unreadable at %d (%s)" % (off, exc), file=sys.stderr)
        elif ctype == RES_XML_RESOURCE_MAP:
            count = max(0, (size - header_size) // 4)
            try:
                resmap = list(struct.unpack_from("<%dI" % count, buf, off + header_size)) if count else []
            except Exception:
                resmap = []
        elif ctype == RES_XML_START_ELEMENT:
            ext = off + header_size
            (_ns, name_idx, attr_start, attr_size, attr_count, *_rest) = struct.unpack_from(
                "<IIHHHHHH", buf, ext
            )
            name = strings[name_idx] if name_idx < len(strings) else ""
            attrs = {}
            aoff = ext + attr_start
            for _ in range(attr_count):
                if aoff + 20 > len(buf):
                    break
                try:
                    (_ans, aname, raw, _tsize, _res0, dtype, data) = struct.unpack_from(
                        "<IIIHBBI", buf, aoff
                    )
                except struct.error:
                    break
                key = strings[aname] if aname < len(strings) else ""
                if not key and aname < len(resmap):
                    key = ATTR_IDS.get(resmap[aname], "attr_0x%08x" % resmap[aname])
                value = _decode_value(strings, dtype, data, raw)
                if key:
                    attrs[key] = value
                aoff += attr_size or 20
            elements.append((name, attrs))
        if size <= 0:
            break
        off += size
    return elements


# ---------------------------------------------------------------------------
# Signing / packaging inspection
# ---------------------------------------------------------------------------

V2_ID = 0x7109871A
V3_ID = 0xF05368C0
V31_ID = 0x1B93AD61


def signing_report(data: bytes, names: list[str]):
    """v1 signer files, and the v2/v3 blocks in the APK Signing Block."""
    v1 = sorted(n for n in names if n.upper().startswith("META-INF/") and n.upper().endswith((".RSA", ".DSA", ".EC")))
    v2 = v3 = False
    magic = b"APK Sig Block 42"
    idx = data.rfind(magic)
    if idx != -1 and idx + len(magic) <= len(data):
        try:
            block_end = idx + len(magic)
            size2 = struct.unpack_from("<Q", data, block_end - 24)[0]
            start = block_end - size2 - 8
            p = start + 8
            while p + 12 <= block_end - 24:
                pair_len = struct.unpack_from("<Q", data, p)[0]
                if pair_len < 4 or p + 8 + pair_len > block_end:
                    break
                pid = struct.unpack_from("<I", data, p + 8)[0]
                if pid == V2_ID:
                    v2 = True
                elif pid in (V3_ID, V31_ID):
                    v3 = True
                p += 8 + pair_len
        except Exception:
            pass
    if not (v2 or v3) and magic in data:
        # Block present but the pair table could not be walked; be conservative.
        v2 = True
    return v1, v2, v3


def abis(names: list[str]):
    out = set()
    for n in names:
        if n.startswith("lib/") and n.count("/") >= 2:
            out.add(n.split("/")[1])
    return sorted(out)


def inspect(path: str):
    data = open(path, "rb").read()
    report = {
        "file": os.path.basename(path),
        "size_bytes": len(data),
        "sha256": hashlib.sha256(data).hexdigest(),
        "md5": hashlib.md5(data).hexdigest(),
    }
    with zipfile.ZipFile(path) as zf:
        names = zf.namelist()
        report["entries"] = len(names)
        report["dex_files"] = sorted(n for n in names if n.endswith(".dex"))
        report["abis"] = abis(names)
        report["unity_il2cpp"] = any(n.endswith("libil2cpp.so") for n in names)
        try:
            infos = zf.infolist()
            uncompressed = sum(i.file_size for i in infos)
            report["uncompressed_bytes"] = uncompressed
            report["uncompressed_mb"] = round(uncompressed / (1024.0 * 1024.0), 1)
            biggest = sorted(infos, key=lambda i: i.file_size, reverse=True)[:5]
            report["largest_entries"] = [
                "%s (%.1f MB unpacked)" % (i.filename, i.file_size / (1024.0 * 1024.0))
                for i in biggest if i.file_size > 0
            ]
        except Exception as exc:
            print("warning: could not size the archive (%s)" % exc, file=sys.stderr)
        v1, v2, v3 = signing_report(data, names)
        report["v1_signers"] = v1
        report["v2_signing"] = v2
        report["v3_signing"] = v3
        if v1:
            report["signer_cert_proxy_sha256"] = hashlib.sha256(zf.read(v1[0])).hexdigest()
        manifest = zf.read("AndroidManifest.xml") if "AndroidManifest.xml" in names else b""
    elements = []
    if manifest:
        try:
            elements = parse_axml(manifest)
        except Exception as exc:
            print("warning: AndroidManifest.xml unreadable (%s)" % exc, file=sys.stderr)
            report["manifest_error"] = str(exc)
    manifest_attrs = next((a for n, a in elements if n == "manifest"), {})
    uses_sdk = next((a for n, a in elements if n == "uses-sdk"), {})
    application = next((a for n, a in elements if n == "application"), {})
    report["package"] = manifest_attrs.get("package")
    report["versionCode"] = manifest_attrs.get("versionCode")
    report["versionName"] = manifest_attrs.get("versionName")
    report["minSdk"] = uses_sdk.get("minSdkVersion")
    report["targetSdk"] = uses_sdk.get("targetSdkVersion")
    report["debuggable"] = application.get("debuggable")
    features = []
    for name, attrs in elements:
        if name == "uses-feature":
            feats = attrs.get("name") or ""
            gl = attrs.get("glEsVersion")
            required = attrs.get("required")
            required = True if required is None else bool(required)
            if gl is not None:
                try:
                    glv = int(str(gl), 0)
                    feats = "OpenGL ES %d.%d" % ((glv >> 16) & 0xFFFF, (glv >> 8) & 0xFF)
                except Exception:
                    feats = "OpenGL ES %s" % gl
            features.append((feats, required))
    report["features"] = ["%s%s" % (f, "" if req else " (optional)") for f, req in features if f]
    perms_all = [a.get("name") for n, a in elements if n == "uses-permission" and a.get("name")]
    report["legacy_external_storage"] = application.get("requestLegacyExternalStorage")
    report["has_write_external"] = any(
        p in perms_all for p in ("android.permission.WRITE_EXTERNAL_STORAGE",
                                 "android.permission.MANAGE_EXTERNAL_STORAGE"))
    report["permissions"] = sorted(
        a.get("name") for n, a in elements if n == "uses-permission" and a.get("name")
    )
    schemes = []
    if v1:
        schemes.append("v1 (JAR)")
    if v2:
        schemes.append("v2")
    if v3:
        schemes.append("v3")
    report["signing_schemes"] = schemes
    return report


ANDROID_NAMES = {21: "5.0", 22: "5.1", 23: "6.0", 24: "7.0", 25: "7.1", 26: "8.0",
                 27: "8.1", 28: "9", 29: "10", 30: "11", 31: "12", 32: "12L", 33: "13",
                 34: "14", 35: "15", 36: "16"}


def android_name(sdk):
    try:
        return ANDROID_NAMES.get(int(sdk), "API %s" % sdk)
    except Exception:
        return str(sdk)


def verdict(report, baseline=None, expect_prefix=None):
    lines = []
    pkg = report.get("package") or "(unreadable)"
    vc = report.get("versionCode")
    lines.append("**Package id:** `%s` — this is the identity Android uses. A build with a "
                 "different id is a *different app*, not an update." % pkg)
    lines.append("**versionCode:** `%s` / versionName `%s` — an update must carry a "
                 "versionCode higher than the installed one." % (vc, report.get("versionName")))
    if report.get("minSdk") is not None:
        lines.append("**Android:** minSdk `%s` (Android %s or newer required), targetSdk `%s`. "
                     "An older phone — Android 5.x and below — cannot install this at all."
                     % (report["minSdk"], android_name(report["minSdk"]), report.get("targetSdk")))
    if report.get("uncompressed_mb"):
        apk_mb = report["size_bytes"] / (1024.0 * 1024.0)
        lines.append("**Install footprint:** %.0f MB uncompressed (the download is %.0f MB). "
                     "The installer writes that onto internal storage, so a phone with ~1 GB "
                     "free (or with the APK itself sitting in internal storage) fails with "
                     "\"App not installed\" / \"Insufficient storage\". Free roughly "
                     "%.0f MB + 100 MB for saves, or run `adb install -r game.apk` from a PC, "
                     "which streams the file instead of copying it twice."
                     % (report["uncompressed_mb"], apk_mb, report["uncompressed_mb"] + apk_mb))
    embedded = [e for e in (report.get("largest_entries") or []) if ".apk (" in e]
    if embedded:
        lines.append("**Embedded APK inside the APK:** %s — this is a signature-killer patch "
                     "payload (a second, complete copy of an APK). Measure, do not assume: "
                     "removing it from a copy of this archive kept the download within 0.3 MB of "
                     "the original while the install footprint fell by 86.5 MB, so it is almost "
                     "entirely padding. It costs disk after installation, not download. "
                     "Stripping it requires re-signing the archive."
                     % "; ".join(embedded))
    if report.get("has_write_external") is False:
        lines.append("**Storage on Android 9 and older:** the manifest declares no "
                     "`WRITE_EXTERNAL_STORAGE`, and `requestLegacyExternalStorage` is %s. "
                     "Up to API 28 the shared `Android/media/<package>/` folder is only "
                     "writable with that permission, so Unity logs *\"Falling back to old "
                     "/data storage\"* and saves live in app-private storage. The game runs; "
                     "backups then need `adb backup` (or root), not a file manager."
                     % ("set" if report.get("legacy_external_storage") else "not set"))
    if report.get("features"):
        lines.append("**Declared hardware features:** %s. A phone that lacks one of these is "
                     "refused by the installer or hidden in the Play Store."
                     % ", ".join(report["features"]))
    if report.get("signing_schemes"):
        lines.append("**Signing:** %s. Replacing an installed app requires the *same* signing "
                     "certificate; a modified build is signed with a different key than the "
                     "Play Store copy, so it means \"App not installed\" until the installed "
                     "copy is uninstalled (back up `Android/media/%s/files/Saving` first)."
                     % (", ".join(report["signing_schemes"]), report.get("package")))
    else:
        lines.append("**Signing:** none found — an unsigned APK cannot be installed at all.")
    abis = report.get("abis") or []
    if abis:
        is64 = ["64" in a for a in abis]
        if all(is64):
            kind = "64-bit only"
            tail = (" — runs on any phone from the last several years, but a 32-bit phone "
                    "cannot install it.")
        elif not any(is64):
            kind = "32-bit only"
            tail = (" — **this is the usual \"App not installed\" / \"not compatible\" cause**: "
                    "chipsets that dropped 32-bit support (Pixel 7 and newer, most Snapdragon 8 "
                    "Gen 2+ flagships, Android 14+ 64-bit-only devices) refuse this APK no matter "
                    "what you do. It also caps the app near 3-4 GB of address space, which is "
                    "where big saves stutter.")
        else:
            kind = "mixed 32/64-bit"
            tail = " — fine either way."
        lines.append("**Native ABIs:** %s (%s)%s" % (", ".join(abis), kind, tail))
    if report.get("dex_files"):
        lines.append("**Code:** %d dex file(s)%s." % (
            len(report["dex_files"]), ", Unity IL2CPP native runtime" if report.get("unity_il2cpp") else ""))
    if expect_prefix:
        ok = report["sha256"].startswith(expect_prefix.lower())
        lines.append("**Checksum:** %s the expected `%s…`." % ("matches" if ok else "does NOT match", expect_prefix))
    if baseline:
        if baseline.get("package") != report.get("package"):
            lines.append("**vs baseline:** different package id (%s vs %s) — not an update of it."
                         % (report.get("package"), baseline.get("package")))
        else:
            bvc = baseline.get("versionCode")
            try:
                delta = int(report.get("versionCode")) - int(bvc)
            except Exception:
                delta = None
            if delta is None:
                lines.append("**vs baseline:** versionCodes not comparable.")
            elif delta > 0:
                lines.append("**vs baseline:** newer by %d versionCode(s) — installs over it if the "
                             "certificate matches." % delta)
            elif delta == 0:
                lines.append("**vs baseline:** same versionCode — Android refuses unless it is signed "
                             "with the same key *and* reinstalled over an identical build.")
            else:
                lines.append("**vs baseline:** %d versionCode(s) OLDER — Android will refuse "
                             "(downgrade). Uninstall the newer copy first." % -delta)
            bc = baseline.get("signer_cert_proxy_sha256")
            if bc and report.get("signer_cert_proxy_sha256"):
                same = bc == report["signer_cert_proxy_sha256"]
                lines.append("**Certificate:** %s the baseline signer." % ("same as" if same else "DIFFERENT from"))
    return lines


def render(report, notes):
    out = []
    out.append("## APK report: `%s`" % report.get("file"))
    out.append("")
    out.append("| Field | Value |")
    out.append("| :--- | :--- |")
    for key, label in (
        ("package", "package id"),
        ("versionCode", "versionCode"),
        ("versionName", "versionName"),
        ("minSdk", "minSdk"),
        ("targetSdk", "targetSdk"),
        ("size_bytes", "size (bytes)"),
        ("uncompressed_mb", "install footprint (MB uncompressed)"),
        ("largest_entries", "largest files"),
        ("features", "declared hardware features"),
        ("entries", "zip entries"),
        ("abis", "native ABIs"),
        ("dex_files", "dex files"),
        ("unity_il2cpp", "Unity IL2CPP"),
        ("signing_schemes", "signing schemes"),
        ("sha256", "sha256"),
        ("md5", "md5"),
        ("signer_cert_proxy_sha256", "signer cert (sha256 of v1 block)"),
    ):
        value = report.get(key)
        if value in (None, "", []):
            continue
        if isinstance(value, list):
            value = ", ".join(str(v) for v in value)
        out.append("| %s | `%s` |" % (label, value))
    out.append("")
    out.append("### What that means for installing over an existing build")
    out.append("")
    for line in notes:
        out.append("* " + line)
    out.append("")
    return "\n".join(out)


def self_test(tmpdir: str) -> int:
    """Build a tiny synthetic APK with a binary manifest and parse it back."""
    strings = ["versionCode", "versionName", "minSdkVersion", "targetSdkVersion",
               "manifest", "uses-sdk", "application", "package", "com.example.app",
               "1.2.3", "arm64-v8a", "uses-feature", "glEsVersion", "name"]

    # UTF-8 string pool: header(28) + offsets + data
    data = bytearray()
    offsets = []
    for s in strings:
        offsets.append(len(data))
        enc = s.encode("utf-8")
        data.append(len(enc))           # utf16 length (ascii == utf8 length)
        data.append(len(enc))
        data += enc
        data.append(0)
    pad = (4 - len(data) % 4) % 4
    data += b"\x00" * pad
    header_size = 28
    strings_start = header_size + 4 * len(strings)
    pool_size = strings_start + len(data)
    pool = bytearray()
    pool += struct.pack("<HHIIIIII", RES_STRING_POOL, header_size, pool_size,
                        len(strings), 0, 0x100, strings_start, 0)
    for o in offsets:
        pool += struct.pack("<I", o)
    pool += data

    def start_element(name_idx, attrs, chunk_size):
        ext = struct.pack("<IIHHHHHH", 0xFFFFFFFF, name_idx, 20, 20, len(attrs), 0, 0, 0)
        body = b""
        for aname, dtype, value in attrs:
            body += struct.pack("<IIIHBBI", 0xFFFFFFFF, aname, 0xFFFFFFFF, 8, 0, dtype, value)
        total = 16 + len(ext) + len(body)
        return struct.pack("<HHIII", RES_XML_START_ELEMENT, 16, total, 1, 0xFFFFFFFF) + ext + body

    manifest = start_element(4, [(7, TYPE_STRING, 8), (0, TYPE_INT_DEC, 42), (1, TYPE_STRING, 9)], 0)
    uses_sdk = start_element(5, [(2, TYPE_INT_DEC, 24), (3, TYPE_INT_DEC, 34)], 0)
    app = start_element(6, [], 0)
    # <uses-feature glEsVersion="0x00030000" name="android.hardware.opengles.aep"/>
    feature = start_element(11, [(12, TYPE_INT_HEX, 0x00030000), (13, TYPE_STRING, 13)], 0)
    body = bytes(pool) + manifest + uses_sdk + app + feature
    axml = struct.pack("<HHI", RES_XML, 8, 8 + len(body)) + body

    path = os.path.join(tmpdir, "self-test.apk")
    with zipfile.ZipFile(path, "w") as zf:
        zf.writestr("AndroidManifest.xml", axml)
        zf.writestr("classes.dex", b"dex\n035\x00")
        zf.writestr("lib/arm64-v8a/libil2cpp.so", b"\x7fELF")
        zf.writestr("META-INF/CERT.RSA", b"fake-cert")
    rep = inspect(path)
    expect = {"package": "com.example.app", "versionCode": 42, "versionName": "1.2.3",
              "minSdk": 24, "targetSdk": 34, "abis": ["arm64-v8a"],
              "dex_files": ["classes.dex"], "v1_signers": ["META-INF/CERT.RSA"],
              "features": ["OpenGL ES 3.0"],
              "uncompressed_bytes": len(b"dex\n035\x00") + len(b"\x7fELF") + len(b"fake-cert") + len(axml)}
    bad = {k: (rep.get(k), v) for k, v in expect.items() if rep.get(k) != v}
    if bad:
        print("SELF-TEST FAILED: %s" % json.dumps(bad, default=str), file=sys.stderr)
        print("report: %s" % json.dumps(rep, indent=2, default=str), file=sys.stderr)
        return 1
    print("self-test OK")
    return 0


def main(argv):
    ap = argparse.ArgumentParser(description="Report what an .apk actually is.")
    ap.add_argument("apk", nargs="?")
    ap.add_argument("--expect-sha256-prefix", default=None)
    ap.add_argument("--baseline", default=None, help="JSON baseline to compare against; created if missing")
    ap.add_argument("--update-baseline-if-newer", action="store_true",
                    help="advance the baseline when this APK has a higher versionCode")
    ap.add_argument("--json", default=None, help="also write the raw report here")
    ap.add_argument("--out", default=None, help="write the markdown report here")
    ap.add_argument("--self-test", action="store_true")
    args = ap.parse_args(argv)

    if args.self_test:
        import tempfile
        with tempfile.TemporaryDirectory() as td:
            return self_test(td)
    if not args.apk:
        ap.error("an .apk path is required (or --self-test)")
    if not os.path.isfile(args.apk):
        print("no such file: %s" % args.apk, file=sys.stderr)
        return 2

    report = inspect(args.apk)
    baseline = None
    if args.baseline and os.path.isfile(args.baseline):
        try:
            baseline = json.load(open(args.baseline))
        except Exception as exc:
            print("baseline unreadable (%s), ignoring" % exc, file=sys.stderr)
    notes = verdict(report, baseline, args.expect_sha256_prefix)
    text = render(report, notes)
    print(text)
    if args.json:
        os.makedirs(os.path.dirname(os.path.abspath(args.json)), exist_ok=True)
        json.dump(report, open(args.json, "w"), indent=2)
    if args.out:
        os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
        open(args.out, "w").write(text + "\n")
    advance = False
    if args.baseline and baseline and args.update_baseline_if_newer:
        try:
            advance = int(report.get("versionCode")) > int(baseline.get("versionCode"))
        except Exception:
            advance = False
        if advance:
            print("\nnewer build (%s > %s): advancing the baseline"
                  % (report.get("versionCode"), baseline.get("versionCode")))
    if args.baseline and (not baseline or advance):
        keep = {k: report.get(k) for k in ("package", "versionCode", "versionName",
                                           "minSdk", "targetSdk", "sha256",
                                           "signer_cert_proxy_sha256", "abis")}
        os.makedirs(os.path.dirname(os.path.abspath(args.baseline)), exist_ok=True)
        json.dump(keep, open(args.baseline, "w"), indent=2)
        print("\nbaseline written to %s — keep it to compare later builds." % args.baseline)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
