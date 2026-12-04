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

## Slim rebuild (experimental, separate release)

`.github/workflows/android-slim.yml` rebuilds the published APK in CI:

1. downloads the asset from release `r` and refuses to continue unless its sha256
   still starts with `75bf1d2d…`;
2. drops `assets/SignatureKiller/origin.apk` (86.5 MB of second copy of an APK);
3. `zipalign -p 4`, then signs with a **throwaway key** via `apksigner`;
4. publishes the result to its own pre-release tag **`android-slim`** — release
   `r` is never modified — and commits `SLIM-BUILD.md` plus `slim-report.json`.

What you get and what you give up:

* install footprint drops from 352 MB to **265.7 MB** (measured), which is the
  number that decides whether a low-storage phone can install it;
* the download barely changes (91.1 MB → 90.8 MB, measured): removing the 86.5 MB
  entry shrinks the archive by ~0.3 MB, so it is almost all padding — it costs disk
  *after* installation, not download;
* the signature is new, so it installs only after uninstalling any existing copy;
* if the licensed build needs that payload to answer signature checks, the game
  may refuse to start — that is precisely why the original stays published and why
  this one is labelled pre-release/experimental.

## Which beta is this? (why FPS complaints move on their own)

The 1.7.00.0 line is still shipping betas, and several of them are lag fixes rather
than content — from the maintainer's channel:

| build | relevant fixes |
| :--- | :--- |
| b1279 | instanced part rendering disabled (lag on large builds), ½-res flames and smoke, legacy engine / gizmo / Albatross fixes |
| b1282 | **Steam only**: UI tools placement, PDB loading, mod auto-update, mod dependency handling |
| b1284 | **huge lagspike when entering build**, lag with large builds in-flight and in orbit, VAB flame layering, selection outlines not rendering on old phones, corrupt-save handling |

So "low FPS / lagging" is frequently a *build* question, not a settings question: a
1.7.00.0 snapshot older than b1284 still carries the build-entry lagspike and the
large-build stutter. Replace the `.apk` in release `r` with the newest beta and CI
picks it up by itself — both `apk-inspect` (daily, plus on push) and `android-slim`
now read **the newest `.apk` in the release** instead of a hard-coded filename, and
the report advances `apk-baseline.json` when the `versionCode` goes up.

## 64-bit phones (arm64-v8a only)

Nothing here can be produced from the 32-bit archives alone — but the patch is dex
plus assets, and native code is what needs 64 bits, so `android-arm64.yml` can
*assemble* a 64-bit build: official arm64 base (release tag **`android-base`**,
uploaded by hand) + the patched dex/payload (release `r`), version-gated, aligned,
re-signed and published to pre-release **`android-arm64`**. Details and caveats in
[`DEVICE-CHECK.md`](DEVICE-CHECK.md); the assembler and its refusals are in
`.github/scripts/make_hybrid_apk.py`.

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

## First: is the phone even able to run 32-bit code?

See **[`DEVICE-CHECK.md`](DEVICE-CHECK.md)** — one `getprop` (or CPU-Z) tells you
whether the device is `arm64-v8a` only (this APK can never install there, and no
repack can change that) or still carries `armeabi-v7a` (fine, and then the blocker
is storage or the Android version, not the CPU).

## x86 / x86_64 devices (Intel Atom phones, Android emulators)

If `ro.product.cpu.abilist` says `x86` (or `x86_64` without `x86`), the APK is
refused before anything else runs. The installer reports
`INSTALL_FAILED_NO_MATCHING_ABIS`; the file manager only translates that into
"App not installed", which is why it looks like a corrupt download. It is not: the
archive contains `armeabi-v7a` machine code and the CPU cannot execute it.

On real x86 hardware (Asus ZenFone 2/4 with Intel SoCs, some Lenovo/Asus tablets,
Chinese x86 tablets) there is **no ARM translation layer** — ARM apps simply do not
run. The options are:

1. **A different device** with `armeabi-v7a` or `arm64-v8a` in its ABI list.
2. **An environment with ARM translation** on an x86_64 PC: BlueStacks 5 (ARM
   instances), LDPlayer 9, or Windows Subsystem for Android on Windows 11. Unity
   IL2CPP apps often work there, sometimes crash — worth one attempt, not a
   guarantee.
3. **An x86 build of the game.** None is published; building one needs the Unity
   project and the Android NDK, exactly like the arm64 case. If an x86 or x86_64
   base APK ever exists, `.github/workflows/android-arm64.yml` assembles it the
   same way (it accepts any base that has a 64-bit library, and an `x86`-only base
   would need the script's ABI rule relaxed).

### Getting adb without winget (Windows 7 / 8 / 8.1, or a locked-down PC)

`winget` only exists on Windows 10 1809+ with the App Installer — the classic
"`'winget' is not recognized`" on Windows 7/8. Download platform-tools directly:

```bat
cd /d "%USERPROFILE%\Downloads"
:: download https://dl.google.com/android/repository/platform-tools-latest-windows.zip first
tar -xf platform-tools-latest-windows.zip
:: no tar (Windows 7/8)? use PowerShell 5:
:: powershell -Command "Expand-Archive platform-tools-latest-windows.zip -Force"
platform-tools\adb.exe version
platform-tools\adb.exe devices
```

Then either `cd platform-tools` before running `adb`, or add it to PATH once
(`setx PATH "%PATH%;%USERPROFILE%\Downloads\platform-tools"`, then open a new
prompt). `adb-check.cmd` looks in `%USERPROFILE%\Downloads\platform-tools`,
`%USERPROFILE%\platform-tools`, `C:\platform-tools`, the Android SDK folder and
next to itself. If it lives somewhere else entirely, point it there explicitly:

```bat
set SFS_ADB=F:\some\odd place\platform-tools\adb.exe
adb-check.cmd
```

On Windows, `android\adb-check.cmd` does all of this for you — it is not part of
platform-tools, so fetch it first (browser or this one-liner, which works on
Windows 7 PowerShell too):

```bat
powershell -Command "(New-Object Net.WebClient).DownloadFile('https://raw.githubusercontent.com/BT-Studio-dev/spaceflight-simulator/arena/d586e1b9-spaceflight-simulator/android/adb-check.cmd','adb-check.cmd')"
```

Then, from the folder that now contains `adb-check.cmd`: run it with no
arguments for the phone's model, Android SDK and ABI list plus a verdict, or pass an
APK path (`adb-check.cmd "%USERPROFILE%\Downloads\(...).apk"`) to also run
`adb install -r` and translate the failure code.

### Known issue: `SFS.Audio` NullReferenceException loop (slim build)

Seen on the slim APK launched on Android 8.1 (Galaxy A2 Core), repeating every
frame:

```
NullReferenceException: Object reference not set to an instance of an object.
  at SFS.Audio.DBAZAYLMVMHMNZPI.ADDKMMLIKIL ()
  at SFS.Audio.DBAZAYLMVMHMNZPI.GONOMFIGEC (System.Int32)
  at SFS.Audio.DBAZAYLMVMHMNZPI.Update ()
```

The game still reaches the menu, but the audio manager never initialises, the
exception fires ~60×/s and that alone costs frames on a 1 GB device. Working
hypothesis: removing `assets/SignatureKiller/origin.apk` left the signature-killer
patch without the payload it answers checks with, and whatever initialisation runs
before the audio subsystem was left half-done (the same run also logged
`The referenced script on this Behaviour (Game Object '--- UI ---') is missing!`).

**A/B test that settles it** — keep the saves, then compare the two published files:

```bat
adb backup -f sfs.ab com.StefMorojna.SpaceflightSimulator
adb uninstall com.StefMorojna.SpaceflightSimulator
adb install -r "Spaceflight.Simulator_1.7.00.0_apks_kill.apk"     :: original, release r
adb logcat -c && adb logcat -s Unity | findstr /i "NullReference"
```

* original is clean → the strip is the cause: use the original (352 MB installed) and
  treat the slim build as storage-only, not as a replacement;
* original shows the same loop → the defect is in the patched build itself and the
  strip is innocent; nothing in this repository can fix it.

### Unity logs `Falling back to old /data storage` (Android 9 and older)

```
IOException: Permission denied
Access to the path '/storage/emulated/0/Android/media/com.StefMorojna.SpaceflightSimulator/' is denied.
  at AndroidMigration.TryMigrateFiles()
```

Harmless on an old phone, and expected: the manifest targets API 36 and declares no
`WRITE_EXTERNAL_STORAGE`. Up to API 28 the shared `Android/media/<package>/` folder
only accepts writes with that permission, so the game cannot create it and uses
app-private storage instead. It runs normally; what changes is where the worlds live:

* saves are inside `/data/data/com.StefMorojna.SpaceflightSimulator/files/` — invisible
  to a file manager, and deleted when the app is uninstalled or "clear data" is used;
* to keep a copy, use `adb backup -f sfs.ab com.StefMorojna.SpaceflightSimulator`
  (needs USB debugging, works on 8.1), or copy the folder with root;
* `Android/media/.../files/Saving` stays empty on this build, so instructions that say
  "back up that folder" do not apply here.

### `INSTALL_FAILED_VERIFICATION_FAILURE`

Good news when you see it: the CPU and Android version are fine, a *verifier*
rejected the package — Play Protect, or the vendor scanner on MIUI/EMUI/ColorOS.
A re-signed build with a signature-killer payload is exactly what those scanners
flag. Turn the verifier off for the install:

```bat
adb shell settings put global verifier_verify_adb_installs 0
adb shell settings put global package_verifier_enable 0
adb install -r "path\to\game.apk"
```

If it still refuses: Play Store → **Play Protect** → gear icon → switch off
**Scan apps with Play Protect** (turn it back on afterwards). On Xiaomi also enable
Developer options → **Install via USB** (and "USB debugging (Security settings)").

Reading the real error instead of the toast: `adb install -r file.apk` prints
`INSTALL_FAILED_NO_MATCHING_ABIS` (ABI), `INSTALL_FAILED_INSUFFICIENT_STORAGE`
(space), `INSTALL_FAILED_UPDATE_INCOMPATIBLE` (different signing key),
`INSTALL_FAILED_OLDER_SDK` (Android too old). Those four cover every case in this
document.

## Reading the numbers on a 1 GB phone (CPU 100%, RAM 700 MB, battery 20%)

Those three readings together describe a device running the game *at* its ceiling,
not an APK that was packed wrong:

| Reading | What it means | What actually helps |
| :--- | :--- | :--- |
| **CPU 100%** | Unity's main loop plus physics saturates its thread. On 4 cores many monitors show ~25% of the *total* while one core is pegged; a monitor showing 100% of total means every core is busy and the governor is at its limit. | fewer parts, lower render quality, no other mods/packs; a faster phone. Not a repack, not a cache wipe. |
| **RAM ~700 MB of 1 GB** | the low-memory killer starts evicting other apps around 75-85% and will kill the game on a big world. Unity memory is mostly *native*, so `largeHeap` would not raise this ceiling. | smallest possible world, close everything else, save often; the slim APK saves storage, not RAM. |
| **Battery 20%** | below roughly 20-30% Android enters power saving and/or the SoC throttles on heat, so the CPU cannot sustain 100% — frame time doubles exactly when the game is loaded. | charge above ~50%, disable battery saver, play cool (no case, not on a bed). |

Practical order on that device: charge first, then drop quality and part count, then
keep the world small. If it still gets killed, the limit is 1 GB of RAM — no build
in this release changes that, and the desktop/Windows build is the alternative.

## Android 8.0 (API 26) specifically

`minSdk 23`, so **Android 8.0 is supported** — the OS is not the blocker on that
version. What *is* different on 8.0, and trips people up:

1. **"Install unknown apps" is per-app since 8.0.** There is no global switch:
   Settings → Apps → (your file manager / browser) → **Install unknown apps** →
   Allow. Without it the APK opens and the Install button stays grey.
2. **Play Protect** may show *"Unsafe app blocked"* for a re-signed/patched build.
   Choose **Install anyway** (or Settings → Play Protect → turn off scanning for
   the install). Expected for any modified APK; it is not a virus verdict.
3. **Background limits.** 8.0 kills backgrounded apps aggressively — a long world
   save that you tab away from can be dropped. Keep the game in the foreground
   while saving.
4. **OpenGL ES 3.0.** The manifest requires it and a 1 GB Android 8 phone is right
   at the edge of that era (Mali-400 / Adreno 3xx are ES 2.0 only). Check with
   CPU-Z → "OpenGL ES version": with 2.0 the APK installs but renders black or
   crashes on launch.
5. Storage: the original needs ~440 MB free while installing (352 MB unpacked),
   the slim build ~370 MB (266 MB unpacked).

## "App not installed" on a low-end / 1 GB RAM phone

Work through this in order — each step is a real cause, not a guess:

1. **Android version.** `minSdk 23` means **Android 6.0 Marshmallow or newer**. A
   1 GB phone still on Android 5.0/5.1 is refused outright; no APK edit changes
   that (it would need the app rebuilt against an older SDK).
2. **Free internal storage.** The APK is 86.8 MB but expands to **352 MB**, because
   86.5 MB of it is `assets/SignatureKiller/origin.apk` — a complete second copy of
   an APK carried by the signature-killer patch that was applied to this build.
   Android writes the unpacked contents to internal storage while installing, so
   you need **roughly 440-500 MB free** (352 MB unpacked + the 87 MB file itself). The installer needs that much
   *free* space while it unpacks, and the file manager usually copies the APK into
   internal storage first — so budget about **2× that number**. On a 1 GB-storage
   phone, move photos/music to the SD card, or install from a PC with
   `adb install -r Spaceflight.Simulator_1.7.00.0_apks_kill.apk`, which streams the
   file and skips the second copy.
3. **Uninstall the old copy first.** The Store build and this build have different
   signing keys, so an upgrade-in-place always fails. Back up
   `Android/media/com.StefMorojna.SpaceflightSimulator/files/Saving` first.
4. **Play Store "not compatible".** The Store copy is a different, 64-bit binary.
   This APK bypasses the Store entirely — install it with a file manager
   ("Install unknown apps" permission for that app) or `adb`. Do not expect the
   Store to offer an update for it.
5. **Why it is so big.** `assets/SignatureKiller/origin.apk` (86.5 MB) exists only
   so the patched build can answer signature/licence checks with the original
   archive. It is dead weight for gameplay: the real game payload is
   `lib/armeabi-v7a/libil2cpp.so` (46 MB), `libunity.so` (15 MB),
   `global-metadata.dat` (8 MB) and the four dex files. Removing the embedded copy
   would cut the download to about a third and the footprint to about 265 MB, but
   it invalidates the signature, so the whole APK would have to be re-signed — and
   that breaks the patch unless it is rebuilt properly. Say the word if you want
   that attempted as a separate, clearly-labelled "slim" build.
6. **It installs but gets killed while playing.** On 1 GB of RAM Android will
   reclaim the app under memory pressure; that is RAM, not the APK. Close
   background apps, keep part counts and quality low, and expect long saves to be
   slow — the game itself wants comfortably more than 1 GB.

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
