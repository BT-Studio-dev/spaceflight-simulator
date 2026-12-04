## APK report: `Spaceflight.Simulator_1.7.00.0_apks_kill.apk`

| Field | Value |
| :--- | :--- |
| package id | `com.StefMorojna.SpaceflightSimulator` |
| versionCode | `1139` |
| versionName | `1.7.00.0` |
| minSdk | `23` |
| targetSdk | `36` |
| size (bytes) | `91065938` |
| install footprint (MB uncompressed) | `352.3` |
| largest files | `assets/SignatureKiller/origin.apk (86.5 MB unpacked), lib/armeabi-v7a/libil2cpp.so (46.4 MB unpacked), lib/armeabi-v7a/libunity.so (14.7 MB unpacked), assets/bin/Data/Managed/Metadata/global-metadata.dat (8.1 MB unpacked), classes2.dex (7.7 MB unpacked)` |
| declared hardware features | `OpenGL ES 3.0, android.hardware.touchscreen (optional), android.hardware.touchscreen.multitouch (optional), android.hardware.touchscreen.multitouch.distinct (optional)` |
| zip entries | `1470` |
| native ABIs | `armeabi-v7a` |
| dex files | `classes.dex, classes2.dex, classes3.dex, classes4.dex` |
| Unity IL2CPP | `True` |
| signing schemes | `v1 (JAR), v2` |
| sha256 | `75bf1d2dce4580bd2166b3095bef502644cec0a6d4a1524e7c288739f39f4444` |
| md5 | `8f0fa6fc9e5a4e2ab6d58502265e4992` |
| signer cert (sha256 of v1 block) | `bb2df52cd4198425e0559f73006bd520ce5f5a6e4b6f88e7090875504d808756` |

### What that means for installing over an existing build

* **Package id:** `com.StefMorojna.SpaceflightSimulator` — this is the identity Android uses. A build with a different id is a *different app*, not an update.
* **versionCode:** `1139` / versionName `1.7.00.0` — an update must carry a versionCode higher than the installed one.
* **Android:** minSdk `23` (Android 6.0 or newer required), targetSdk `36`. An older phone — Android 5.x and below — cannot install this at all.
* **Install footprint:** 352 MB uncompressed (the download is 87 MB). The installer writes that onto internal storage, so a phone with ~1 GB free (or with the APK itself sitting in internal storage) fails with "App not installed" / "Insufficient storage". Free roughly 439 MB + 100 MB for saves, or run `adb install -r game.apk` from a PC, which streams the file instead of copying it twice.
* **Embedded APK inside the APK:** assets/SignatureKiller/origin.apk (86.5 MB unpacked) — this is a signature-killer patch payload (a second, complete copy of an APK). Measure, do not assume: removing it from a copy of this archive kept the download within 0.3 MB of the original while the install footprint fell by 86.5 MB, so it is almost entirely padding. It costs disk after installation, not download. Stripping it requires re-signing the archive.
* **Storage on Android 9 and older:** the manifest declares no `WRITE_EXTERNAL_STORAGE`, and `requestLegacyExternalStorage` is not set. Up to API 28 the shared `Android/media/<package>/` folder is only writable with that permission, so Unity logs *"Falling back to old /data storage"* and saves live in app-private storage. The game runs; backups then need `adb backup` (or root), not a file manager.
* **Declared hardware features:** OpenGL ES 3.0, android.hardware.touchscreen (optional), android.hardware.touchscreen.multitouch (optional), android.hardware.touchscreen.multitouch.distinct (optional). A phone that lacks one of these is refused by the installer or hidden in the Play Store.
* **Signing:** v1 (JAR), v2. Replacing an installed app requires the *same* signing certificate; a modified build is signed with a different key than the Play Store copy, so it means "App not installed" until the installed copy is uninstalled (back up `Android/media/com.StefMorojna.SpaceflightSimulator/files/Saving` first).
* **Native ABIs:** armeabi-v7a (32-bit only) — **this is the usual "App not installed" / "not compatible" cause**: chipsets that dropped 32-bit support (Pixel 7 and newer, most Snapdragon 8 Gen 2+ flagships, Android 14+ 64-bit-only devices) refuse this APK no matter what you do. It also caps the app near 3-4 GB of address space, which is where big saves stutter.
* **Code:** 4 dex file(s), Unity IL2CPP native runtime.
* **vs baseline:** same versionCode — Android refuses unless it is signed with the same key *and* reinstalled over an identical build.
* **Certificate:** same as the baseline signer.

