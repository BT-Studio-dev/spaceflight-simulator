# Spaceflight Simulator 1.6.00.16 — Windows 7 SP1 (64-bit) & 25–40 MB `UnityPlayer.dll` Fix

## 1. Root Cause of the `0xc0000005` Startup Crash on Windows 7 64-bit

Spaceflight Simulator `1.6.00.16` is built with **Unity `6000.1.17f1` (x64 Mono)**, which officially targets Windows 10+. On **Windows 7 SP1 64-bit (Build 7601)**:

1. **`ntdll.dll` API-Set Loader Crash (`0xc0000005`):**
   Stock `UnityPlayer.dll` (`31.9 MB`) and `UnityCrashHandler64.exe` statically import three Windows 8+ API-set virtual DLLs:
   - `api-ms-win-core-synch-l1-2-0.dll` (`WaitOnAddress`, `WakeByAddressSingle`, `WakeByAddressAll`)
   - `api-ms-win-core-winrt-l1-1-0.dll` (`RoInitialize`, `RoUninitialize`, `RoGetActivationFactory`, `RoActivateInstance`)
   - `api-ms-win-core-winrt-string-l1-1-0.dll` (`WindowsCreateString`, `WindowsCreateStringReference`, `WindowsDeleteString`, `WindowsDuplicateString`, `WindowsGetStringRawBuffer`, `WindowsCompareStringOrdinal`)

   Windows 7's `ntdll!ApiSetResolveToHost` intercepts any DLL name starting with `api-ms-win-` **before** checking the game folder and faults with `0xc0000005` (`STATUS_ACCESS_VIOLATION`) during process initialization.

2. **6 Missing Exports in Windows 7 System DLLs (`KnownDLLs`):**
   Stock `UnityPlayer.dll` also imports 6 functions added in Windows 8 / 8.1 / 10 from system DLLs that Windows always loads from `C:\Windows\System32`:
   - `KERNEL32.dll!SetThreadDescription` (Windows 10 1607+)
   - `USER32.dll!AdjustWindowRectExForDpi` (Windows 10 1607+)
   - `ole32.dll!RoGetAgileReference` (Windows 8.1+)
   - `dxgi.dll!CreateDXGIFactory2` (Windows 8.1+; Unity's D3D11 renderer actually requests DXGI 1.0 `IID_IDXGIFactory`, which Windows 7 `CreateDXGIFactory1` supports natively)
   - `d3d11.dll!D3D11On12CreateDevice` (Windows 10+)
   - `WS2_32.dll!GetAddrInfoExCancel` (Windows 8+)

3. **Windows 10+ `icu.dll` Required by Firebase Plugins:**
   `FirebaseCppApp-13_9_0.dll` and `FirebaseCppRemoteConfig.dll` (loaded at startup by `FbAuth.Init`) import `icu.dll` (`u_errorName`, `ucal_getTimeZoneIDForWindowsID`), which only ships in Windows 10 1903+.

4. **CPU Compatibility (`Intel Core 2 Duo E8400 @ 3.00GHz`):**
   `UnityPlayer.dll` (`6000.1.17f1`) uses SSE2 baseline instructions and guards `POPCNT` / `AVX` code paths behind `CPUID` checks, so **Core 2 Duo E8400 (SSE4.1)** is fully supported without illegal-instruction (`0xc000001d`) crashes.

---

## 2. What Was Fixed in This Repository

| File | Size | Description |
| :--- | :---: | :--- |
| `UnityPlayer.dll` | **31.9 MB** (`33,524,736` B) | Exact Unity `6000.1.17f1` x64 runtime patched for Windows 7 SP1 x64 (`.w7fix` import redirector, OS/Subsystem `6.1`, valid PE CheckSum) |
| `UnityCrashHandler64.exe` | **1.47 MB** (`1,545,216` B) | Patched to route `api-ms-win-core-synch-l1-2-0.dll` to `win7fix.dll` so child crash handler does not fault on launch |
| `win7fix.dll` | **7.5 KB** (`7,680` B) | Native Windows 7 x64 shim implementing all 19 Win8/Win10+ synchronization, WinRT `HSTRING`, DPI, and DXGI functions on top of Win7 SP1 `SRWLOCK`/`CONDITION_VARIABLE` & `dxgi.dll` |
| `icu.dll` | **6.0 KB** (`6,144` B) | Lightweight Windows 7 x64 ICU replacement (`u_errorName` + Windows-to-IANA timezone mapping) in root and `Spaceflight Simulator_Data/Plugins/x86_64/` |
| `Play_Windows7_64bit.bat` | — | One-click Windows 7 SP1 64-bit launcher (`-force-d3d11` + prerequisite checks) |
| `Split_25MB_For_GitHub.bat` / `Restore_Split_Files.bat` | — | Drag-and-drop **20 MB** splitter & joiner to bypass GitHub's **25 MB** browser upload limit for 25–40+ MB files |
| `windows7_fix/` | — | Complete C source (`win7fix.c`, `icu_win7.c`), PE32+ builder (`build_pe_dll.py`), and PE import patcher (`patch_pe_win7.py`) |
| `.github/workflows/windows7-64bit.yml` | — | GitHub Actions workflow that auto-joins `.part1`/`.part2` uploads, builds shims, verifies PE headers, and publishes a downloadable Windows 7 patch ZIP |

---

## 3. How to Run on Your Windows 7 SP1 64-bit PC (Integrated with Release `r`)

Your uploaded GitHub Release **[`releases/tag/r`](https://github.com/BT-Studio-dev/spaceflight-simulator-1.6.0.0-date/releases/tag/r)** contains both >25 MB files:
- `resources.assets` (`39,141,812` bytes / `37.33 MiB`, SHA-256 `375cdef36893885cc6b9c907398c15174303344c60e5dc3f0d278f1545b75e9a`)
- `UnityPlayer.dll` (`33,534,376` bytes / `31.98 MiB`, stock unpatched Unity `6000.1.17f1` runtime — matching byte-for-byte the runtime patched into this repository)

### Option A — One-Click Complete Download from Release `r`
GitHub Actions automatically builds and attaches two ready-to-use packages directly onto **[`releases/tag/r`](https://github.com/BT-Studio-dev/spaceflight-simulator-1.6.0.0-date/releases/tag/r)**:
- **`SFS-1.6.00.16-Windows7-x64-Complete.zip`** — Full standalone Windows 7 64-bit game folder (`resources.assets` + patched `UnityPlayer.dll` + `win7fix.dll` + `icu.dll` + all game data). Just unzip and run **`Play_Windows7_64bit.bat`**.
- **`SFS-1.6.00.16-Windows7-x64-Patch.zip`** — Lightweight Windows 7 64-bit patch overlay (~15 MB) to extract into your existing local `Spaceflight.Sim.v1.6.00.16` folder.

### Option B — Using Your Existing Local `Spaceflight.Sim.v1.6.00.16` Folder or Branch Checkout
Copy these files from this repository into your `Spaceflight.Sim.v1.6.00.16` folder (overwriting `UnityPlayer.dll` and `UnityCrashHandler64.exe`):
1. `UnityPlayer.dll` (`31.9 MB` Windows-7-patched version — note: even if you overwrite it with the unpatched `33,534,376`-byte `UnityPlayer.dll` from Release `r`, `Play_Windows7_64bit.bat` automatically detects and patches it in-place via `windows7_fix\Apply_Win7_Patch.ps1`!)
2. `UnityCrashHandler64.exe`
3. `win7fix.dll`
4. `icu.dll` (also copied automatically into `Spaceflight Simulator_Data\Plugins\x86_64\icu.dll`)
5. `Play_Windows7_64bit.bat` & `Download_Release_Assets_Win7.bat` (automatically moves or downloads `resources.assets` into `Spaceflight Simulator_Data\resources.assets` if missing)

Then double-click **`Play_Windows7_64bit.bat`**.

### Windows 7 SP1 System Prerequisites
- **Visual C++ 2015–2022 Redistributable (x64)** + **Windows 7 Update KB2999226** (Universal CRT `ucrtbase.dll`), required by `FirebaseCpp*.dll`.
- **DirectX 11 GPU** (Feature Level 10.0+). If your Core 2 Duo E8400 PC uses an older DX9-only integrated chipset (such as Intel G31/G33 GMA 3100), run:
  ```bat
  Play_Windows7_64bit.bat -force-driver-type-warp
  ```

---

## 4. `UnityPlayer.dll` (25 MB to 40 MB) GitHub Upload Limit Fix

GitHub's **web browser uploader** blocks files larger than **25 MB** (which is why `UnityPlayer.dll` at **31.9 MB** and `Spaceflight Simulator_Data\resources.assets` could not be uploaded in the browser), whereas **Git commits** allow files up to **100 MB**.

1. **`UnityPlayer.dll` (`31.9 MB`) is already restored in this repo** via direct Git commit (no Git LFS quota required).
2. **To upload any other 25 MB – 40+ MB file (such as `resources.assets`) using only a web browser on Windows 7:**
   - Drag and drop the file onto **`Split_25MB_For_GitHub.bat`**.
   - It creates **`<filename>.part1`**, **`<filename>.part2`** (`20 MB` each — safely under GitHub's 25 MB web limit).
   - Upload the `.part1` and `.part2` files through GitHub's web uploader:
     - Locally, **`Play_Windows7_64bit.bat`** (or **`Restore_Split_Files.bat`**) automatically joins them back using `copy /b`.
     - On GitHub, **`.github/workflows/windows7-64bit.yml`** also rejoins `*.part1` + `*.part2` automatically during builds.
