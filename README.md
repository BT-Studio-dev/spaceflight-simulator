# Spaceflight Simulator `v1.6.00.16` — Windows 7 / 10 / 11 (64-bit / x64) Old-to-New GPU & 144-FPS Edition

Complete portable **64-bit (`x64`) Windows** build of **Spaceflight Simulator `v1.6.00.16`** (`Unity 6000.1.17f1`) engineered for **Windows 7 SP1, Windows 10, and Windows 11 (`64-bit / x64`)** across **old/low-end GPUs (including WARP & Non-Aero) through modern high-VRAM GPUs**, featuring **1:1 mouse & card-click precision**, **zero-blur crisp UI cards**, a `#![no_std]` **Rust 144-FPS Auto-Tiering Booster** (`SFS_Win7_FPS_Booster.exe`), and unlocked **Challenge Mode `Cheats`**.

---

## Download

| Release Package | Platform | Description |
| :--- | :---: | :--- |
| **[`SFS-1.6.00.16-Experimental-Play-Update.zip`](https://github.com/BT-Studio-dev/spaceflight-simulator/releases/download/r/SFS-1.6.00.16-Experimental-Play-Update.zip)** | Windows 7 SP1 / 8.1 / 10 / 11 (`64-bit / x64`) | **Recommended: one download with everything** — the game, the SFS NEW WORLD multiplayer client and the experimental LAN server in `SFS-NEW-WORLD-Experimental-LAN-Server\` (run `Play-LAN.cmd` inside it). |
| **[`SFS-1.6.00.16-Windows7-x64-Complete.zip`](https://github.com/BT-Studio-dev/spaceflight-simulator/releases/download/r/SFS-1.6.00.16-Windows7-x64-Complete.zip)** | Windows 7 SP1 / 8.1 / 10 / 11 (`64-bit / x64`) | Ready-to-play standalone x64 build with `SFS_Win7_FPS_Booster.exe`, hybrid Win 7/10/11 `win7fix.dll`, `icu.dll`, blur-free batched UI cards, 1:1 mouse & card/part click fixes, old-to-new GPU auto-tiering, and Challenge Mode `Cheats`. |


## Android build (informational)

The `.apk` in the release is **not built by this repository** (there is no Android source tree here), so CI inspects the published archive and commits the findings instead of advertising guesses:

* **[`android/APK-REPORT.md`](android/APK-REPORT.md)** — package `com.StefMorojna.SpaceflightSimulator`, versionCode `1139`, minSdk `23`, signing schemes, sha256, plus the verdict on installing over an existing copy.
* **[`android/README.md`](android/README.md)** — why "App not installed" happens, and how to read any APK yourself with `python3 .github/scripts/apk_report.py game.apk`.

Low-end phones: `minSdk 23` (**Android 6.0+**), and the installer needs the *uncompressed* footprint in free internal storage — on a 1 GB-RAM / low-storage phone follow the checklist in [`android/README.md`](android/README.md), and prefer `adb install -r` over copying the APK into internal storage.

Before downloading for a phone, check it can run 32-bit ARM at all — one command, see [`android/DEVICE-CHECK.md`](android/DEVICE-CHECK.md).

Headline facts: the published APK carries **only `armeabi-v7a` (32-bit)** native code, so 64-bit-only hardware (Pixel 7+, Snapdragon 8 Gen 2+ flagships) refuses it, and it is signed with a key that is not the Play Store one — uninstall the Store copy (after backing up `Android/media/com.StefMorojna.SpaceflightSimulator/files/Saving`) before installing. Multiplayer is desktop-only: the NEW WORLD mod is a Windows .NET DLL and the LAN server targets the Windows game.

---

## Quick Start (Windows 7 / 10 / 11 64-bit)

1. Download and extract **[`SFS-1.6.00.16-Windows7-x64-Complete.zip`](https://github.com/BT-Studio-dev/spaceflight-simulator/releases/download/r/SFS-1.6.00.16-Windows7-x64-Complete.zip)**.
2. *(Fresh Windows 7 SP1 installs only)* Ensure **[Visual C++ 2015–2022 Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)** and **Windows 7 Update KB2999226** (Universal CRT `ucrtbase.dll`) are installed. *(Already built into Windows 10 & Windows 11 x64.)*
3. Launch the game:
   - **Recommended (Auto-Tiers Old-to-New GPUs + 0.5 ms 144-FPS Timer):** Run **`SFS_Win7_FPS_Booster.exe`**
   - **Direct Launch (Borderless 1:1 Native Resolution):** Run **`Spaceflight Simulator.exe`**

---

## Linux installer (experimental / Wine)

Linux users can try the Windows x64 package through Wine using the [experimental Linux installer](linux/README.md). It is **not a native Linux build**, does not install system packages or Wine automatically, and has not been verified on a real Linux/Wine setup. The installer launches the game directly; the Windows-only booster and LAN server are not native Linux programs. Back up saves before testing.

---

## Key Features & Fixes

### 1. Crisp Blur-Free UI Cards (`TranslucentImage` / `ProgressiveBlur` Optimization)
- **Camera Multi-Pass Blur Disabled:** Disables `TranslucentImageSource.OnRenderImage` (`ProgressiveBlur` multi-pass downsample/upsample `RenderTexture` blits), keeping the rocket & build grid razor-sharp behind pause/modal dialogs and eliminating heavy fillrate stalls on low-end and integrated GPUs.
- **Batched Crisp Dark-Navy UI Cards:** Switches all `150+` `TranslucentImage` UI cards, category buttons, and modal backdrops from `_BlurTex` sampling to single-draw-call batched `UI/Default` rendering with clean dark-navy contrast (no washed-out white blur halos and zero `List<UIVertex>` mesh-rebuild GC allocations).

### 2. 1:1 Mouse Precision & All Card / Part Click Fixes
- **Exact DPI & Client-Rect Alignment (Win 7 / 10 / 11 x64):**
  - `win7fix.dll` dynamically forwards `AdjustWindowRectExForDpi` to native `USER32.dll` on **Windows 10 / 11** (`PerMonitorV2`) and calls physical-pixel `AdjustWindowRectEx` directly on **Windows 7 SP1** (fixing `125%` / `150%` DPI frame scaling mismatches).
  - `SFS_Win7_FPS_Booster.exe` enables Per-Monitor V2 / System DPI awareness before querying display metrics, using **Borderless 1:1 Native** (`windowMode: 1`) by default and clamping windowed dimensions inside the desktop work area so mouse X/Y coordinates always match visual UI & rocket parts 1:1.
- **Zero Dropped Card, Category, or Part Clicks:**
  - Raises `SFS.Input.InputManager.TouchEnd` click timeout (`0.35 s` $\rightarrow$ `2.50 s`) and `HasMoved` jitter tolerance (`0.6%` $\rightarrow$ `1.5%`) so low-FPS hitches or deliberate mouse clicks never silently drop card or button clicks.
  - Lowers `PickGridUI` part-pull distance (`25 px` $\rightarrow$ `10 px`), tightens vertical scroll lock (`0.95` $\rightarrow$ `0.985`), and widens `Part_Utility.RaycastParts` edge tolerance (`0.10` $\rightarrow$ `0.25`) so dragging narrow parts (e.g. `Redstone Atlas` tanks/adapters) from the part list and clicking thin parts on the Build Grid works effortlessly.

### 3. Old-to-New GPU Auto-Tiering & Rust Booster (`SFS_Win7_FPS_Booster.exe`)
Built from [`rust_fps_booster/`](rust_fps_booster/) in `#![no_std]` + `#![no_main]` Rust (`Subsystem 6.01`, zero CRT or Win8+ static imports, zero AVX instructions):
- **4 Automatic Hardware Tiers:**
  - **Tier 0 — CPU WARP / Software Fallback:** `800x600` DPI-aligned Windowed, `-force-gfx-direct`, `job-worker-count=1`, `60 FPS`.
  - **Tier 1 — Legacy / Low-VRAM DX10–11 GPUs:** Borderless 1:1 Native (or Exclusive Fullscreen on Win7 Non-Aero to bypass GDI desktop blits), `gfx-threading-mode=1`, `1–2` job workers, `144 FPS`.
  - **Tier 2 — Mid-Range & Modern Integrated GPUs (Intel HD/UHD/Iris Xe, AMD Radeon/Ryzen iGPU):** Recognizes shared + dedicated GPU memory, Borderless 1:1 Native, `2–4` job workers, `144 FPS`.
  - **Tier 3 — Modern Discrete GPUs (`>= 2 GB` VRAM, GTX/RTX/RX/Arc):** Automatically selects the high-performance discrete adapter on hybrid/Optimus systems (`-force-device-index`), native D3D11 multi-threaded rendering (`gfx-threading-mode=2`), `2–6` job workers, and native `dxgi.dll!CreateDXGIFactory2` Flip-Model / `144 FPS+`.
- **0.5 ms High-Resolution Kernel Timer:** Holds `NtSetTimerResolution(5000, 1, ...)` + `timeBeginPeriod(1)` active while the game runs for smooth **144 FPS** pacing on Windows 7, 10, and 11.
- **Optional CLI Overrides:**
  ```bat
  SFS_Win7_FPS_Booster.exe --ultra-low    :: Force 640x480
  SFS_Win7_FPS_Booster.exe --low          :: Force 800x600
  SFS_Win7_FPS_Booster.exe --med          :: Force 1024x768
  SFS_Win7_FPS_Booster.exe --native       :: Force native desktop resolution
  SFS_Win7_FPS_Booster.exe --windowed     :: Force DPI-aligned windowed mode
  SFS_Win7_FPS_Booster.exe --fullscreen   :: Force exclusive fullscreen
  SFS_Win7_FPS_Booster.exe --apply-only   :: Write configs without launching
  ```

### 4. Hybrid Windows 7 / 10 / 11 x64 Engine Runtime & Gameplay Tweaks
- **Hybrid `win7fix.dll` (`Subsystem 6.1`, SSE-free x64 build):** Dynamically delegates to native `kernelbase.dll`, `user32.dll`, `dxgi.dll`, `d3d11.dll`, and `combase.dll` APIs on **Windows 10 / 11 x64**, while providing rock-solid `SRWLOCK` + `CONDITION_VARIABLE` `WaitOnAddress` futexes, DXGI 1.1/1.0 fallback, and WinRT `Ro*` + `HSTRING` shims on **Windows 7 SP1 x64**.
- **`icu.dll` (`Subsystem 6.1`):** Supplies `u_errorName` and `ucal_getTimeZoneIDForWindowsID` for Firebase x64 plugins on Windows 7.
- **Challenge Mode `Cheats` & Scene Optimizations:** Unlocks `Cheats` in **Challenge** mode (`WorldMode.AllowsCheats` + Create World UI toggle), disables `FXAA` camera post-processing when off, and trims redundant background `Star(Clone)` objects by `91.6%` in `level0` and `level3`.

---

## VPN app downloads (Android / Windows / Linux)

One official multi-platform download hub for Proton VPN is [protonvpn.com/download](https://protonvpn.com/download); platform links and the important distinction between a privacy VPN and a private game network are saved in [`vpn/README.md`](vpn/README.md). This app is for internet privacy and does **not** create the private mesh/LAN needed to connect SFS multiplayer players. The current Windows app needs Windows 10 or later.

## Optional multiplayer over a VPN

An **experimental** third-party multiplayer setup for up to four connected players and in-game text chat is available in [`multiplayer/README.md`](multiplayer/README.md). It requires separate installation of the multiplayer mod, UITools, a dedicated server and a trusted VPN such as Radmin VPN. A user reported dependency and scene-unload errors on Windows 7 with the upstream prebuilt client; an alternative client build is available for testing, but is not yet verified in gameplay. A VPN cannot guarantee low network latency. Back up worlds first.

---

## SFS NEW WORLD LAN server (experimental)

The bundled `Mods/SFS NEW WORLD` client (Allsh0's mod, beta 1) is client-only and
finds no servers on its own. [`multiplayer/neworld-lan/`](multiplayer/neworld-lan/README.md)
contains an independent LAN server that speaks its protocol - UDP 9807 discovery,
the join handshake, rooms, chat and rocket relay - plus `Play-LAN.cmd` to start
the server and the game together. CI compiles it, runs a headless protocol test
and publishes `SFS-NEW-WORLD-Experimental-LAN-Server.zip` on every push. It is experimental and untested in a real
session; back up worlds first.

## Repository Layout

- `SFS_Win7_FPS_Booster.exe` — Compiled native Rust Win 7 / 10 / 11 (x64) old-to-new GPU 144-FPS booster & launcher
- `Spaceflight Simulator.exe` / `UnityPlayer.dll` / `Spaceflight Simulator_Data/` — Patched x64 game runtime & optimized data
- `win7fix.dll` / `icu.dll` — Audited hybrid Win 7 / 10 / 11 x64 compatibility runtime DLLs
- `rust_fps_booster/` — Rust `#![no_std]` source crate for `SFS_Win7_FPS_Booster.exe`
- `windows7_fix/` — Hybrid C runtime sources (`win7fix.c`, `icu_win7.c`) and deterministic PE/IL/asset patch scripts
- `.github/workflows/windows7-64bit.yml` — Automated CI build, PE/opcode audit, and GitHub Release `r` publisher
