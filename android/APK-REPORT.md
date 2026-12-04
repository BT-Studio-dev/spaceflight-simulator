## APK report: `Spaceflight.Simulator_1.7.00.0_apks_kill.apk`

| Field | Value |
| :--- | :--- |
| package id | `com.StefMorojna.SpaceflightSimulator` |
| versionCode | `1139` |
| versionName | `1.7.00.0` |
| minSdk | `23` |
| targetSdk | `36` |
| size (bytes) | `91065938` |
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
* **minSdk 23 / targetSdk 36** — the phone must run Android 23 or newer.
* **Signing:** v1 (JAR), v2. Replacing an installed app requires the *same* signing certificate; a different key means "App not installed" until the old copy is uninstalled.
* **Native ABIs:** armeabi-v7a
* **Code:** 4 dex file(s), Unity IL2CPP native runtime.
* **Checksum:** does NOT match the expected `75bf1d2dce4580bd21b66b3095bef5…`.


baseline written to android/apk-baseline.json — keep it to compare later builds.
