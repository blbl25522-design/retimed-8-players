# Retimed 8 Players

An unofficial mod that raises **Retimed**'s local multiplayer from 4 to **8 players** (8 gamepads; the keyboard keeps working as before).

> This repository holds only the mod's own code: patch scripts, the mod class and the install scripts.
> It contains **no game files, no decompiled game code and no built DLLs**. You build the mod from your own copy of Retimed (Steam).

[العربية ↓](#بالعربي)

![8 players free-for-all](docs/ffa-8-players.png)

| Teams 4v4 | Character select (P5-P8 panel) |
|---|---|
| ![Teams 4v4](docs/teams-4v4.png) | ![Character select](docs/character-select.png) |
| **Player colours + numbers** | **8-player results** |
| ![Player colours](docs/player-colours.png) | ![Results](docs/results.png) |

## What it changes
- **Simulation (Photon Quantum):** 9 player slots instead of 5, and bigger entity pools for players, bullets and debris.
- **Input (Rewired):** 4 extra input players for pads 5–8. The keyboard keeps its slot.
- **Character select:** the 4 rooms work as before. When they are full, any extra pad presses **A** (✕ on PlayStation) to join as P5–P8. A panel in the bottom-right lists slots P5–P8 with each player's number, face and name.
  - **Left/Right** changes the character, **Up/Down** changes the skin, **B** leaves.
- **Player colours:** each player (1–8) has their own colour: a thin glow around the character's outline and a coloured dot with the player number above the head. In team mode the glow and the dot take the team colour; the number stays the player's own.
- **HUD and results:** 8 score panels and 8 result rows (free-for-all and 4v4 teams).
- **Spawns:** extra spawn spots beside each original spawn point, so 8 players don't stack.
- **Ammunition:** with more than 4 players each map gets extra ammo crates (up to 8, beside the spawn points) and crates refill a little faster. The maps themselves keep their size.
- **Round points:** spread proportionally over 8 places.

## Requirements
- Retimed on Steam (Windows).
- [.NET SDK 6 or newer](https://dotnet.microsoft.com/download)
- ILSpy command line: `dotnet tool install -g ilspycmd`
- Python 3

## Build and install
```powershell
git clone <this repo>
cd retimed-8-players
powershell -ExecutionPolicy Bypass -File build.ps1
powershell -ExecutionPolicy Bypass -File release\install.ps1
```
- `build.ps1` finds the game in your Steam libraries (or pass `-Game "path\to\Retimed\Windows"`). It decompiles the game's `quantum.state`, `quantum.systems` and `Assembly-CSharp` locally, applies `tools/patch_*.py`, recompiles them and writes the 3 DLLs to `release\files`.
- `install.ps1` backs up the original DLLs once (to `Retimed_Data\Managed\RT8_backup`), then copies the mod in.
- Uninstall: `powershell -ExecutionPolicy Bypass -File release\uninstall.ps1`, or use Steam's **Verify integrity of game files**.

## Notes
- **Online play** with people who don't have the mod won't work (the simulation size is different). Uninstall the mod before playing online.
- A **Steam update** replaces the DLLs: build and install again. If a patch script stops with an assertion, the game's code changed and the script needs updating.
- **Controllers:** Windows supports only 4 XInput (Xbox-style) pads. For 8 players use, for example, 4 Xbox + 4 PlayStation, or 8 PlayStation pads, with Steam Input **off** for PlayStation pads.
- Story mode is unchanged.

## Layout
| Path | What |
|---|---|
| `build.ps1` | decompile → patch → compile |
| `tools/patch_state.py` | Quantum simulation: player count, entity pools, round/score tables, spawn logic, extra ammo crates |
| `tools/spawn_method.cs.txt`, `tools/ammo_method.cs.txt` | replacement spawn search and the extra-crate placement |
| `tools/patch_acs.py` | game assembly: entry hook, view arrays, UI, character select guests |
| `tools/RT8Overlay.cs` | player colour glow + number above the head |
| `tools/RT8Mod.cs` | the mod class: Rewired players, guests P5–P8, HUD/end-screen layout, test driver |
| `tools/fix_acs.py`, `tools/UnsafeShim.cs`, `tools/*.csproj` | make the decompiled code compile again |
| `tools/lab/` | scripts for automated bot tests on a lab copy of the game (paths are examples) |
| `release/` | install / uninstall scripts |

Retimed belongs to its developers. This is a fan mod, not affiliated with them.

---

## بالعربي

مود غير رسمي يرفع اللعب المحلي في **Retimed** من 4 لاعبين إلى **8 لاعبين** (8 يدات تحكم، والكيبورد يشتغل مثل قبل).

> المستودع فيه كود المود فقط. **ما فيه أي ملفات من اللعبة ولا كود مفكوك ولا ملفات DLL جاهزة.** تبني المود بنفسك من نسختك من اللعبة على Steam.

### المتطلبات
- Retimed على Steam (ويندوز).
- .NET SDK إصدار 6 أو أحدث.
- أداة ILSpy: `dotnet tool install -g ilspycmd`
- Python 3

### البناء والتثبيت
```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
powershell -ExecutionPolicy Bypass -File release\install.ps1
```
- للإزالة: `powershell -ExecutionPolicy Bypass -File release\uninstall.ps1`، أو من Steam: Verify integrity of game files.

### طريقة اللعب
1. ادخل Play ← Local. الغرف الأربع للاعبين 1–4 مثل العادة.
2. لما تمتلئ الغرف، أي يد إضافية تضغط **A** (أو ✕ في يد سوني) تنضم كلاعب 5 إلى 8. مربع في أسفل يمين الشاشة يعرض خانات اللاعبين 5–8 برقم كل لاعب ووجه شخصيته واسمها.
3. **يمين/يسار** يغير الشخصية، **أعلى/أسفل** يغير الشكل، **B** خروج.
4. داخل المباراة لكل لاعب لون خاص: هالة خفيفة على حدود جسم الشخصية، ونقطة ملونة فوق رأسه برقمه. في مود الفرق تكون الهالة والنقطة بلون الفريق، والرقم يبقى رقم اللاعب.
5. إذا كان عدد اللاعبين أكثر من 4، تنضاف صناديق رصاص إضافية في كل ماب (حتى 8 صناديق جنب نقاط الظهور)، والصناديق تتعبأ أسرع شوي.

### ملاحظات
- **الأونلاين** مع لاعبين بدون المود ما يشتغل. أزل المود قبل اللعب أونلاين.
- بعد أي **تحديث من Steam** ابنِ المود وثبّته من جديد.
- **اليدات:** ويندوز يدعم 4 يدات إكس بوكس (XInput) فقط. استخدم مثلاً 4 إكس بوكس + 4 سوني، أو 8 سوني، وخلّ Steam Input مطفأ ليدات سوني.
