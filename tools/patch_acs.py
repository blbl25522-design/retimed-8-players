# Source edits to the decompiled Assembly-CSharp for 8 local players.
import re, sys, pathlib, shutil

A = pathlib.Path(sys.argv[1])            # D:\RT8\src\acs
log = []

def rd(p): return (A / p).read_text(encoding="utf-8")
def wr(p, s): (A / p).write_text(s, encoding="utf-8")

def rep(path, pairs):
    s = rd(path)
    for a, b, n in pairs:
        c = s.count(a)
        assert c == n, (path, a, c, n)
        s = s.replace(a, b)
        log.append(f"{path}: {n} x {a[:70]!r}")
    wr(path, s)

# ---------------------------------------------------------------- LocalComponents
POOLS = {"Player": (5, 9), "PlayerHitboxPart": (56, 126), "DestructionPiece": (56, 126),
         "Bullet": (50, 90), "BulletRipple": (50, 90), "AmmunitionCrate": (4, 8)}
s = rd("LocalComponents.cs")
for a, b in [("TOTAL_ENTITY_COUNT = 533", "TOTAL_ENTITY_COUNT = 761"),
             ("new bool[533]", "new bool[761]"), ("new int[533]", "new int[761]"),
             ("new LocalRespawnableAmmunition[4]", "new LocalRespawnableAmmunition[8]"),
             ("new DestructionPieceReference[56]", "new DestructionPieceReference[126]"),
             ("new LocalBulletRipple[50]", "new LocalBulletRipple[90]"),
             ("new LocalSlowmotionCircle[35]", "new LocalSlowmotionCircle[39]"),
             ("new LocalBullet[50]", "new LocalBullet[90]"),
             ("LocalSlowmotionCircleComponents[5 + entity.Index]", "LocalSlowmotionCircleComponents[9 + entity.Index]"),
             ("LocalSlowmotionCircleComponents[15 + entity.Index]", "LocalSlowmotionCircleComponents[19 + entity.Index]"),
             ("LocalSlowmotionCircleComponents[25 + entity.Index]", "LocalSlowmotionCircleComponents[29 + entity.Index]")]:
    assert a in s, a
    s = s.replace(a, b)
for t in ["LocalPlayerAnimation", "LocalShots", "LocalQuickChat", "LocalPlayerDeath", "LocalPlayerSkin", "PlayerInstance"]:
    a = f"new {t}[5]"
    assert s.count(a) == 1, a
    s = s.replace(a, f"new {t}[9]")
names = "Player|Bullet|Teleporter|AmmunitionCrate|DestructionPiece|PlayerHitboxPart|BulletRipple|SlowmotionSoundEffect|SlowmotionParticleEffect|Decoil|Icicle|Flyer|Jumper|Bomb|Walker|EnemySpawner|SpecialLevelCollider|MovingPlatform|MovingPlatformCollider"
pool_re = re.compile(r"entities->(" + names + r")\(0\)")
ahead_re = re.compile(r"EntityTypes\.(" + names + r")\b")
lines = s.split("\n")
for i, line in enumerate(lines):
    if not re.search(r"for \(int \w+ = 0; \w+ < \d+;", line):
        continue
    cur = None
    for j in range(i - 1, max(-1, i - 3), -1):      # "X* ptr = entities->X(0);" just above
        m = pool_re.search(lines[j])
        if m: cur = m.group(1); break
    if cur is None:                                  # "EntityRef.Create(EntityTypes.X, i)" just below
        for j in range(i + 1, min(len(lines), i + 6)):
            m = ahead_re.search(lines[j])
            if m: cur = m.group(1); break
    if cur in POOLS:
        o, n = POOLS[cur]
        new = re.sub(r"(< )" + str(o) + r";", r"\g<1>" + str(n) + ";", line)
        if new != line:
            log.append(f"LocalComponents:{i+1} [{cur}] {line.strip()} -> {new.strip()}")
            lines[i] = new
s = "\n".join(lines)
wr("LocalComponents.cs", s)

# ---------------------------------------------------------------- mod entry point
rep("Game.cs", [("\tprivate void Awake()\n\t{\n\t\tPlayRoundSettings = new RoundSettings();",
                 "\tprivate void Awake()\n\t{\n\t\tRT8Mod.Init();\n\t\tPlayRoundSettings = new RoundSettings();", 1)])

# ---------------------------------------------------------------- per-player view arrays
rep("QuantumWorld.cs", [("deterministicSessionConfig.PlayerCount = 5;", "deterministicSessionConfig.PlayerCount = 9;", 1),
                        ("new float[5];", "new float[9];", 1),
                        ("new UsableInput[5];", "new UsableInput[9];", 1),
                        ("new bool[5];", "new bool[9];", 1)])
rep("QuantumWorld.cs", [("Settings.LevelMode == LevelMode.Local && frame != null && frame.Global->Round.State == Quantum.RoundState.Play",
                         "Settings.LevelMode == LevelMode.Local && !Settings.RandomInput && frame != null && frame.Global->Round.State == Quantum.RoundState.Play", 1)])
# test hook: RandomInput normally skips the end screen; RT8_SHOWEND=1 keeps it for screenshots
rep("Level.cs", [("\t\tif (Settings.RandomInput)\n\t\t{\n\t\t\tGame.ChangeMainGameState(EGameState.MainMenu);",
                  "\t\tif (Settings.RandomInput && System.Environment.GetEnvironmentVariable(\"RT8_SHOWEND\") != \"1\")\n\t\t{\n\t\t\tGame.ChangeMainGameState(EGameState.MainMenu);", 1)])
rep("TimeSystem.cs", [("_cachedPlayerPositions = new Vector2[5];", "_cachedPlayerPositions = new Vector2[9];", 1)])
rep("PauseResume.cs", [("new PlayerState[5];", "new PlayerState[9];", 1)])

# ---------------------------------------------------------------- UI
rep("IngameUI.cs", [("ingameUI.GetComponent<Canvas>().worldCamera = camera;",
                     "RT8Mod.ExpandIngameUI(ingameUI);\n\t\tingameUI.GetComponent<Canvas>().worldCamera = camera;", 1)])
rep("Level.cs", [("Game.Assets.EndScreenTeamBackgrounds[num3 - 1]",
                  "Game.Assets.EndScreenTeamBackgrounds[Mathf.Clamp(num3, 1, Game.Assets.EndScreenTeamBackgrounds.Length) - 1]", 1)])

# ---------------------------------------------------------------- character select: guests P5..P8
rep("CharacterSelection.cs", [
    # fresh guest list each time character select opens
    ("\t\tGame.Current.LocalPlayers.Clear();\n\t\tGame.Current.References.Chat.Clear();",
     "\t\tGame.Current.LocalPlayers.Clear();\n\t\tRT8Mod.Guests.Clear();\n\t\tGame.Current.References.Chat.Clear();", 1),
    # rooms full -> join / cycle as a guest
    ("\t\t\t\t\telse\n\t\t\t\t\t{\n\t\t\t\t\t\tDebug.LogWarning(\"No free LocalID found\");\n\t\t\t\t\t}",
     "\t\t\t\t\telse\n\t\t\t\t\t{\n\t\t\t\t\t\tRT8Mod.AddOrCycleGuest(this, predicted, player2.id, TeamMode);\n\t\t\t\t\t}", 1),
    ("if (player2.GetButtonDown(7) && IsDevicePlayerFree(predicted, player2.id))",
     "if (RT8Mod.IsGuestDevice(player2.id))\n\t\t\t\t{\n\t\t\t\t\tif (player2.GetButtonDown(7))\n\t\t\t\t\t{\n\t\t\t\t\t\tRT8Mod.AddOrCycleGuest(this, predicted, player2.id, TeamMode);\n\t\t\t\t\t}\n\t\t\t\t\telse if (player2.GetButtonDown(10))\n\t\t\t\t\t{\n\t\t\t\t\t\tRT8Mod.RemoveGuest(player2.id, TeamMode);\n\t\t\t\t\t}\n\t\t\t\t\telse if (player2.GetButtonDown(9)) RT8Mod.StepGuest(this, predicted, player2.id, TeamMode, 1);\n\t\t\t\t\telse if (player2.GetNegativeButtonDown(9)) RT8Mod.StepGuest(this, predicted, player2.id, TeamMode, -1);\n\t\t\t\t\telse if (player2.GetButtonDown(13)) RT8Mod.StepGuest(this, predicted, player2.id, TeamMode, 4);\n\t\t\t\t\telse if (player2.GetNegativeButtonDown(13)) RT8Mod.StepGuest(this, predicted, player2.id, TeamMode, -4);\n\t\t\t\t}\n\t\t\t\telse if (player2.GetButtonDown(7) && IsDevicePlayerFree(predicted, player2.id))", 1),
    # hand guests to the match
    ("\t\t\tRoundSettings playRoundSettings = Game.Current.PlayRoundSettings;\n\t\t\tplayRoundSettings.NumberOfRoundsPlayed = 0;",
     "\t\t\tRT8Mod.AppendGuests(localPlayers, roundSettings);\n\t\t\tRoundSettings playRoundSettings = Game.Current.PlayRoundSettings;\n\t\t\tplayRoundSettings.NumberOfRoundsPlayed = 0;", 1),
])

shutil.copy(pathlib.Path(__file__).with_name("RT8Mod.cs"), A / "RT8Mod.cs")
shutil.copy(pathlib.Path(__file__).with_name("RT8Overlay.cs"), A / "RT8Overlay.cs")
# per-player aura + head number
rep("QuantumWorld.cs", [("\t\tDeathSystem.ApplyDeathPieces(current, LocalComponents);\n", "\t\tDeathSystem.ApplyDeathPieces(current, LocalComponents);\n\t\tRT8Overlay.Track(current, LocalComponents, Session.LocalPlayerIndices, MainCamera);\n", 1)])
# extra crates have no scene object: clone one
rep("QuantumWorld.cs", [("References.AmmunitionReferences[entityRef.Index];", "RT8Mod.AmmoReference(References, current, ptr4, entityRef.Index);", 1)])
print("\n".join(log))

# end screen (teams): each further teammate is shifted by TeamScoreHorizontalOffset; designed for 2v2.
rep("Level.cs", [("horizontalOffset += endScreenSettings.TeamScoreHorizontalOffset;",
                  "horizontalOffset += endScreenSettings.TeamScoreHorizontalOffset * ((players.Length > 4) ? 0.3f : 1f);", 1)])
print("\n".join(log[-1:]))
