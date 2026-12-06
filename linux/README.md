# Linux installer (experimental)

This installs the **Windows x64** experimental Spaceflight Simulator 1.6.00.16 community package and launches it through **Wine**. It is a compatibility wrapper, not a native Linux build. The game has not been verified on Linux/Wine, so startup, graphics, audio, controllers, and multiplayer may not work correctly.

## Requirements

- x86-64 Linux (not ARM Linux)
- 64-bit Wine installed by your distribution
- `bash`, `python3`, and `curl` (or supply an already downloaded ZIP with `--archive`)
- Enough disk space for the download and extracted game files

The installer does not use `sudo`, install Wine, or modify system packages. Install Wine using your distribution's official instructions first. On Debian/Ubuntu-based systems, package availability can vary by release and architecture; verify that the `wine` or `wine64` command is available with `command -v wine || command -v wine64`.

The release ZIP contains a named outer folder (`Spaceflight Simulator 1.6.00.16 (Win7 x64)`). The installer detects the game files inside that folder automatically; you do not need to extract or rearrange the ZIP yourself.

## Install

From the repository's `linux` directory:

```bash
chmod +x install.sh
./install.sh
```

By default, files go under `~/.local/share/sfs-community/Spaceflight-Simulator-1.6.00.16/`. The installer adds an application-menu entry when possible. To use a downloaded release ZIP instead:

```bash
./install.sh --archive "$HOME/Downloads/SFS-1.6.00.16-Experimental-Play-Update.zip"
```

Choose a different install directory or skip the menu entry:

```bash
./install.sh --prefix "$HOME/Games/SFS" --no-desktop
```

Launch manually with:

```bash
"$HOME/.local/share/sfs-community/Spaceflight-Simulator-1.6.00.16/launch.sh"
```

The launcher creates a separate Wine prefix at `~/.local/share/sfs-community/wineprefix` by default. You can override it with `WINEPREFIX=/some/path`. To select a non-default Wine executable, set `SFS_WINE=/path/to/wine`.

## Limitations

- The package is a Windows Unity x64 build. There is no Linux-native game executable or source project in this repository.
- `SFS_Win7_FPS_Booster.exe` is Windows-only; the installer launches the game executable directly through Wine.
- The NEW WORLD dedicated server is also a Windows executable and is not launched by this wrapper.
- No Wine/Proton compatibility claim is made until tested on the specific distro, GPU, and driver. This installer only extracts the release and creates a launcher.
- Back up worlds before testing. Do not assume saves are portable between Wine and Windows.

If the game fails, run the generated `launch.sh` from a terminal to see Wine output. Please report your distro, Wine version, GPU/driver, and the last error lines when asking for help.
