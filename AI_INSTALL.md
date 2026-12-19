# Instructions for an AI coding agent

> For people: the normal way is to double-click **Install.bat**. Use this file only if that fails (for example
> after a game update) and you have an AI agent that can run commands on your PC, such as a coding
> agent CLI. Open this folder in the agent and tell it: *"Follow AI_INSTALL.md and install the mod."*
> A chat in a browser cannot do it: it can't see your game files.

## Task
Build and install the Retimed 8 Players mod on this Windows PC from the user's own Steam copy of Retimed.
The repository holds only the mod's code. Never download game files or prebuilt DLLs from anywhere: the
mod must be built locally from the user's installed game.

## Steps
1. Close Retimed if it is running.
2. From this folder run `Install.bat` (or `powershell -ExecutionPolicy Bypass -File setup.ps1 [-Game "<path to Retimed\Windows>"]`).
   It downloads portable .NET SDK 8, ilspycmd 8.2.0.7535 and Python 3.12 into `.tools\`, then runs
   `build.ps1` (decompile → `tools\fix_*.py` → `tools\patch_*.py` → compile) and `release\install.ps1`.
3. If it succeeds, you are done. Tell the user to start the game: Play → Local; pads 5-8 press A / ✕ to join
   once the 4 rooms are full.

## If a patch step fails
`patch_state.py` / `patch_acs.py` stop with an `AssertionError` showing `(file, expected text, found count,
expected count)` when the game's code changed (Steam update). Then:
1. Open the decompiled file named in the error under `src\` and find the code the assertion expected.
2. Update the matching pattern in `tools\patch_*.py` (or `tools\fix_*.py`) so it matches the new code while
   making the same change. Keep the intent of each edit (comments in the scripts explain them).
3. Run `setup.ps1` again (`build.ps1 -Redecompile` forces a fresh decompile). Repeat until it builds.
4. If the build fails in `dotnet build`, read `build.log` and fix the patch script that produced the bad code,
   not the files in `src\` (they are regenerated on every run).

## Facts about the mod
- Game: Unity 2018.4 Mono, Photon Quantum (deterministic simulation in `quantum.state.dll` and
  `quantum.systems.dll`), Rewired input, UI in `Assembly-CSharp.dll`.
- Player slots go 5 → 9 (8 pads + keyboard); entity pools grow (players, hitbox parts, bullets, debris,
  ammo crates 4 → 8). Those are struct layouts, so the DLLs must be recompiled; runtime patching
  (BepInEx/Harmony) cannot do it.
- `tools/RT8Mod.cs` (guests P5-P8, Rewired players, HUD) and `tools/RT8Overlay.cs` (colour outline + head
  number) are copied into Assembly-CSharp.
- Original DLLs are backed up to `Retimed_Data\Managed\RT8_backup`; `Uninstall.bat` restores them.
- Online play needs the unmodded game.
