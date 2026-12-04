# Android build — what the APK actually is

The `.apk` in the release was **not** produced by this repository: there is no
Android source tree and no Android CI job here. The only reliable description of
it is the archive itself, so CI reads it and commits the result:

* **[`APK-REPORT.md`](APK-REPORT.md)** — package id, `versionCode`, min/target
  SDK, native ABIs, signing schemes, checksums and a plain-language verdict,
  refreshed automatically by `.github/workflows/apk-inspect.yml`.
* **[`apk-baseline.json`](apk-baseline.json)** — the same facts for the build
  currently published, used as the "installed version" side of the comparison.
  When a newer APK is uploaded, the report says whether it installs *over* this
  one (higher `versionCode`, same package, same certificate) or needs an
  uninstall first.

## Reading it yourself

The reader is standard library only, so it runs anywhere Python 3.8+ exists —
no Java, no `aapt2`, no `apksigner`:

```bash
python3 .github/scripts/apk_report.py path/to/game.apk
python3 .github/scripts/apk_report.py path/to/game.apk --baseline android/apk-baseline.json
python3 .github/scripts/apk_report.py path/to/game.apk --expect-sha256-prefix 75bf1d2d
python3 .github/scripts/apk_report.py --self-test
```

Run it on a *new* APK and on the APK already installed on the phone to get a
straight answer about "App not installed" instead of a guess.

## Facts about the currently published build

| | |
| :--- | :--- |
| package | `com.StefMorojna.SpaceflightSimulator` |
| versionName | `1.7.00.0` |
| versionCode | `1139` |
| native ABI | `armeabi-v7a` — **32-bit only** |
| minSdk / targetSdk | `23` / `36` |
| signing | v1 + v2, *not* the Play Store key |
| sha256 | `75bf1d2dce4580bd2166b3095bef502644cec0a6d4a1524e7c288739f39f4444` |

Consequences, in the order people hit them:

1. **"App not installed" on a new phone** — the APK contains only 32-bit native
   code. Devices whose chipset dropped 32-bit support (Pixel 7 and newer, most
   Snapdragon 8 Gen 2/3 flagships, Android 14+ 64-bit-only hardware) cannot run
   it at all. Nothing in this repository can change that; it needs a rebuild that
   ships `arm64-v8a` native libraries, which in turn needs the Android project
   sources and the IL2CPP toolchain.
2. **"App not installed" over the Play Store copy** — a modified build is signed
   with a different certificate. Uninstall the Store version first, after copying
   `Android/media/com.StefMorojna.SpaceflightSimulator/files/Saving` somewhere safe.
3. **Low FPS / stutter on a 32-bit install** — the process is limited to roughly
   3-4 GB of address space, so large saves and high part counts hit the wall
   sooner. Lowering render quality and part count is the only lever here.
4. **No multiplayer on Android** — the NEW WORLD mod is a Windows .NET DLL; the
   mobile build cannot load it. The LAN server in this repository is for the
   desktop game only.
