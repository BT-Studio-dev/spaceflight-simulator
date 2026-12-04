# Will this APK install on *that* phone?

The published APK is `armeabi-v7a` only — **32-bit ARM and nothing else**. Two
questions decide everything, and both are answered by the phone in seconds.

## 1. Does the phone still run 32-bit code?

This is a hardware/firmware property, not something an APK can negotiate. If the
list below has no `armeabi` entry, the APK can never install on that device —
"App not installed", "not compatible", or a silent refusal, no matter which build
you hand it.

**With a PC and adb:**

```bash
adb shell getprop ro.product.cpu.abilist     # e.g. arm64-v8a,armeabi-v7a,armeabi
adb shell getprop ro.build.version.sdk       # must be 23 or higher (Android 6.0+)
```

**Without a PC:** install *CPU-Z* or *Device Info HW* from any store and look at
"Supported ABIs" / "Supported ABIs (32-bit)".

| `ro.product.cpu.abilist` | Verdict |
| :--- | :--- |
| `arm64-v8a,armeabi-v7a,armeabi` | ✅ installs and runs (32-bit mode) |
| `armeabi-v7a,armeabi` | ✅ installs and runs (32-bit phone) |
| `arm64-v8a` only | ❌ for the published file — but see **the 64-bit route** below |
| `x86`, `x86_64` only (emulator / x86 tablet) | ❌ for the published file — `INSTALL_FAILED_NO_MATCHING_ABIS`; see "x86 / x86_64 devices" in `README.md` (ARM translation or an x86 base, nothing else) |

A `1 GB RAM` phone almost always *is* in the ✅ rows: it is old enough to still
carry 32-bit support. On those, the install blocker is usually storage, not the
ABI — see `README.md` in this folder (352 MB footprint for the original, 265.7 MB
for the [slim build](https://github.com/BT-Studio-dev/spaceflight-simulator/releases/tag/android-slim)).

## 2. If the answer is "arm64-v8a only" — what would actually fix it?

### The 64-bit route (ready, needs one upload)

The patch is *not* native code — it is dex files plus an assets payload. Native code
is what needs 64 bits. So the build can be assembled instead of recompiled:

```
official 64-bit APK of the same version   (upload it to release tag "android-base")
  + dex + assets payload from release "r" (.github/workflows/android-arm64.yml)
  -> zipalign, apksigner, verify, publish to pre-release "android-arm64"
```

The assembler (`.github/scripts/make_hybrid_apk.py`) refuses to run when the two
archives are not the same `versionName`, when the base has no 64-bit library, or
when it would keep a duplicate dex — a mismatched hybrid crashes at launch, so it
fails loudly instead. One condition cannot be checked by a script: whether the
patched dex agrees with the official native code of that version. Only launching
the result answers that.

This repository cannot fetch Store builds, so the base has to come from you: create
a release with tag `android-base` and attach the official `.apk` of the same
version, then run **Build 64-bit Android APK** from the Actions tab (it also runs
by itself when that release is published). Until then the job logs "NO BASE" and
publishes nothing.

### What is not possible



Not repacking. `lib/armeabi-v7a/libil2cpp.so` and `libunity.so` are **compiled
machine code** produced by Unity's IL2CPP backend for one ABI. Supporting
`arm64-v8a` means compiling that C++ translation of the *whole game* again with a
64-bit Android NDK toolchain, plus the 64-bit Unity runtime. Concretely you need:

1. the Spaceflight Simulator Unity project (or its IL2CPP intermediate sources);
2. the matching Unity editor version (`6000.1.17f1` for 1.6.x, the 1.7 line for
   this APK) and an Android NDK;
3. a 64-bit build of the NEW WORLD mod hooks, or no mod at all.

None of that is in this repository — it contains a Windows game build, a LAN
server, documentation and CI, and the mod itself is a closed-source Windows DLL.
So a 64-bit APK cannot be produced here, by me, or by a smarter repack.

The practical options for a 64-bit-only phone are:

* install the **official** game from the Play Store (it *is* arm64) and accept
  losing the modded/patched features — nothing from this release applies;
* use a device that still supports 32-bit for this build;
* or supply the game's Unity/IL2CPP project, in which case a 64-bit build becomes
  a normal packaging job.

## Quick decision list

1. `ro.build.version.sdk` < 23 → stop, Android 6.0+ is required.
2. `ro.product.cpu.abilist` has no `armeabi*` → stop, this APK cannot run there.
3. Free internal storage < ~370 MB → clear space or use `adb install -r`.
4. An installed copy signed with another key → uninstall it (back up
   `Android/media/com.StefMorojna.SpaceflightSimulator/files/Saving`).
5. Installs but the system kills it → that is 1 GB of RAM, not the APK.
