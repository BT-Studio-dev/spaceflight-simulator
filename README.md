# Spaceflight Simulator `v1.6.00.16` — Windows 7 SP1 (64-bit) & 144-FPS Low-Card Edition

Complete portable **64-bit Windows** build of **Spaceflight Simulator `v1.6.00.16`** (`Unity 6000.1.17f1`) engineered to run natively on **Windows 7 SP1 x64 (`Build 7601`)** as well as Windows 8.1 / 10 / 11, including a `#![no_std]` **Rust 144-FPS Low-Card / Non-Aero Booster** (`SFS_Win7_FPS_Booster.exe`) and unlocked **Challenge Mode `Cheats`**.

---

## Download

| Release Package | Platform | Description |
| :--- | :---: | :--- |
| **[`SFS-1.6.00.16-Windows7-x64-Complete.zip`](https://github.com/BT-Studio-dev/spaceflight-simulator/releases/download/r/SFS-1.6.00.16-Windows7-x64-Complete.zip)** | Windows 7 SP1 / 8.1 / 10 / 11 (x64) | Ready-to-play standalone build with `SFS_Win7_FPS_Booster.exe`, patched `UnityPlayer.dll`, `win7fix.dll`, `icu.dll`, low-card CPU/GPU optimizations, and Challenge Mode `Cheats` enabled. |

---

## Quick Start

1. Download and extract **[`SFS-1.6.00.16-Windows7-x64-Complete.zip`](https://github.com/BT-Studio-dev/spaceflight-simulator/releases/download/r/SFS-1.6.00.16-Windows7-x64-Complete.zip)**.
2. *(Fresh Windows 7 SP1 systems)* Ensure **[Visual C++ 2015–2022 Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)** and **Windows 7 Update KB2999226** (Universal CRT `ucrtbase.dll`) are installed.
3. Launch the game:
   - **Recommended (Low-End GPU / Non-Aero Theme / 144 FPS):** Run **`SFS_Win7_FPS_Booster.exe`**
   - **Direct Launch:** Run **`Spaceflight Simulator.exe`**

---

## Key Features & Fixes

### 1. Native Rust Windows 7 144-FPS Booster (`SFS_Win7_FPS_Booster.exe`)
Built from [`rust_fps_booster/`](rust_fps_booster/) in `#![no_std]` + `#![no_main]` Rust targeting `x86_64-pc-windows-msvc` (`Subsystem 6.01`, pure `KERNEL32` / `USER32` / `WINMM` imports, zero CRT or Win8+ API-set dependencies, zero AVX instructions):
- **Windows 7 `0.5 ms` Kernel Timer Unlock (`144 FPS`):** Unity 6 calls Windows 8+ `CreateWaitableTimerExW(..., CREATE_WAITABLE_TIMER_HIGH_RESOLUTION)`, which fails on Windows 7 and falls back to `15.625 ms` (`~64 Hz`) sleeps. `SFS_Win7_FPS_Booster.exe` holds `NtSetTimerResolution(5000, 1, ...)` + `timeBeginPeriod(1)` active while the game runs for smooth **144 FPS** frame pacing.
- **DWM Aero Glass & DXGI Hardware/WARP Auto-Tuning:**
  - **Software / WARP CPU Renderer (No DX10/11 GPU):** Automatically selects `640x480` Windowed, `job-worker-count=1`, and `-force-gfx-direct` to eliminate `88–100%` CPU thread contention.
  - **Windows 7 Non-Aero / Basic Theme on Hardware GPU:** Automatically selects `800x600` Exclusive Fullscreen (`windowMode: 0`) to bypass unaccelerated GDI desktop blits.
  - **Hardware DX11 GPU (`>= 1 GB` VRAM + Aero ON):** Runs native desktop resolution at `144 FPS` (`VSync: Off`, `FXAA: Off`).
- **Command-Line Presets:**
  ```bat
  SFS_Win7_FPS_Booster.exe --ultra-low    :: Force 640x480
  SFS_Win7_FPS_Booster.exe --low          :: Force 800x600
  SFS_Win7_FPS_Booster.exe --med          :: Force 1024x768
  SFS_Win7_FPS_Booster.exe --native       :: Force native desktop resolution
  SFS_Win7_FPS_Booster.exe --windowed     :: Force windowed mode
  SFS_Win7_FPS_Booster.exe --fullscreen   :: Force exclusive fullscreen
  SFS_Win7_FPS_Booster.exe --apply-only   :: Write configs without launching
  ```

### 2. Windows 7 SP1 x64 Engine Compatibility (`windows7_fix/`)
- **Fixes `0xc0000005` (`ntdll!ApiSetResolveToHost`) Startup Crash:** Redirects Windows 8/10 virtual API-set imports (`api-ms-win-core-synch-l1-2-0.dll`, `api-ms-win-core-winrt-l1-1-0.dll`, `api-ms-win-core-winrt-string-l1-1-0.dll`) in `UnityPlayer.dll` and `UnityCrashHandler64.exe` to **`win7fix.dll`**.
- **`win7fix.dll` (`Subsystem 6.1`, SSE-free general-register x64 build):** Implements `WaitOnAddress` / `WakeByAddressSingle` / `WakeByAddressAll` via Windows 7 `SRWLOCK` + `CONDITION_VARIABLE`, WinRT `Ro*` + `HSTRING` shims, `CreateDXGIFactory2` $\rightarrow$ `dxgi.dll!CreateDXGIFactory1` / `CreateDXGIFactory` fallback, DPI helpers, and `SetThreadDescription`.
- **`icu.dll` (`Subsystem 6.1`):** Supplies `u_errorName` and `ucal_getTimeZoneIDForWindowsID` so Firebase x64 plugins initialize cleanly on Windows 7 without Windows 10's system `icu.dll`.

### 3. Gameplay & Low-Card Optimizations
- **Challenge Mode `Cheats` Unlocked:** Enables `WorldMode.AllowsCheats` across `Sandbox`, `Career`, and `Challenge` modes and unlocks the `Cheats` toggle in the Create World menu (`level0` & `Assembly-CSharp.dll`).
- **Zero-Overhead FXAA Off & Custom Low Resolutions:** Disables the `FXAA` camera component when `FXAA` is turned off (stopping per-frame offscreen `RenderTexture` blits) and preserves custom low-card resolutions (`640x480`, `800x600`) in `VideoSettingsPC.Apply`.
- **`-91.6%` Redundant Background Star Objects:** Reduces active `Star(Clone)` GameObjects from `1,276` to `107` in `level0` and `level3`, lowering idle CPU transform overhead.

---

## Repository Layout

- `SFS_Win7_FPS_Booster.exe` — Compiled native Rust Windows 7 x64 144-FPS booster & launcher
- `Spaceflight Simulator.exe` / `UnityPlayer.dll` / `Spaceflight Simulator_Data/` — Windows 7 x64-patched game runtime & optimized data
- `win7fix.dll` / `icu.dll` — Audited Windows 7 SP1 x64 compatibility shim DLLs
- `rust_fps_booster/` — Rust `#![no_std]` source crate for `SFS_Win7_FPS_Booster.exe`
- `windows7_fix/` — C shim sources (`win7fix.c`, `icu_win7.c`) and deterministic PE/asset patch scripts
- `.github/workflows/windows7-64bit.yml` — Automated CI build, PE/opcode audit, and GitHub Release publisher
