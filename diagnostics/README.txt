SFS startup diagnosis for the existing 1.6.00.16 Windows build

1. Extract all files in this ZIP directly into the same folder as
   Spaceflight Simulator.exe. Do not put them inside Mods or Custom_Assets.
2. Double-click Diagnose_SFS_Win7.cmd. It checks files and attempts to load
   the bundled Mono DLL in a separate PowerShell process. It does not repair
   files, delete saves, run the game, or need administrator rights.
3. Send SFS-Diagnostics.txt to the support agent after reviewing it for
   personal information. The game path can include your Windows username.
4. Optionally double-click Run_SFS_With_Log.cmd to try starting the game
   directly with Unity logging enabled. Send SFS-Player.log if it was created,
   after reviewing it; it can contain personal and system information.

If files are MISSING or DIFFERENT, first extract the original full game ZIP to
a new short folder such as C:\SFS, preserving all folders, then try again.
Never copy random Mono DLLs into Windows system folders or replace them with
DLLs from another game. Back up saves before changing your game installation.

A successful DLL load in PowerShell does not prove the game will run. Windows 7
is not officially supported by this Unity version; this tool helps identify the
actual cause and does not claim to fix every startup failure.
