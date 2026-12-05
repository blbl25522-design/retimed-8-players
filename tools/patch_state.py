# Rewrites the decompiled quantum.state / quantum.systems sources for 8 local players.
# Run on a fresh copy of the decompiled sources (idempotent only on fresh copies).
import re, sys, os, pathlib

SRC = pathlib.Path(sys.argv[1])          # D:\RT8\src
OLDP, NEWP = 5, 9                        # player slots: 4 pads + keyboard -> 8 pads + keyboard

# pool -> (old, new)
POOLS_RESIZE = {
    "Player": (5, 9),
    "PlayerHitboxPart": (56, 126),       # 14 parts per player
    "DestructionPiece": (56, 126),
    "Bullet": (50, 90),
    "BulletRipple": (50, 90),
    "AmmunitionCrate": (4, 8),           # extra crates when more than 4 players
}
OLD_TOTAL = 533
NEW_TOTAL = OLD_TOTAL + sum(n - o for o, n in POOLS_RESIZE.values())

log = []

def rd(p): return p.read_text(encoding="utf-8")
def wr(p, s): p.write_text(s, encoding="utf-8")

def expand_fields(s, name, typ, old, new):
    """private T Name0; ... Name{old-1};  ->  ... Name{new-1};"""
    pat = re.compile(r"(\n(\t+)(private|public|internal) " + re.escape(typ) + r" " + name + str(old - 1) + r";\n)")
    m = pat.search(s)
    assert m, (name, typ)
    indent, vis = m.group(2), m.group(3)
    extra = "".join(f"\n{indent}{vis} {typ} {name}{i};\n" for i in range(old, new))
    log.append(f"fields {typ} {name}{old}..{name}{new-1}")
    return s[:m.end()] + extra + s[m.end():]

def sub_count(pattern, repl, s, expect=None, what=""):
    s2, n = re.subn(pattern, repl, s)
    log.append(f"{what}: {n} x {pattern!r}")
    if expect is not None:
        assert n == expect, (what, pattern, n, expect)
    return s2

def resize_file_all(path, field_specs, old, new, extra_subs=()):
    """For small per-player structs: expand X0..X4 fields and turn every bare literal `old`
    used as a bound into `new`."""
    p = SRC / path
    s = rd(p)
    for name, typ in field_specs:
        s = expand_fields(s, name, typ, old, new)
    for a, b in extra_subs:
        s = sub_count(a, b, s, what=path)
    # bounds / sizes:  < 5   [5]   => 5   , 5)   (PatchArrayAccessor)
    s = sub_count(r"(< |\[|=> |\"index\", )" + str(old) + r"\b(?!\.)", r"\g<1>" + str(new), s, what=path)
    wr(p, s)

Q = "qstate/Quantum/"

# ---- Constants
p = SRC / (Q + "Constants.cs"); s = rd(p)
s = sub_count(r"MAX_PLAYER_COUNT = 5;", "MAX_PLAYER_COUNT = 9;", s, 1, "Constants")
s = sub_count(r"MAX_PLAYABLE_TEAM_ID = 5;", "MAX_PLAYABLE_TEAM_ID = 9;", s, 1, "Constants")
s = sub_count(r"_ID = 35;", "_ID = 63;", s, 1, "Constants")
wr(p, s)

# ---- globals: inputs
resize_file_all(Q + "_globals_.cs", [("input", "Input"), ("LocalInputs", "LocalInput")], OLDP, NEWP)
# ---- per-player structs
resize_file_all(Q + "AchievementData.cs", [("Players", "PlayerAchievementData")], OLDP, NEWP)
resize_file_all(Q + "RoundEndData.cs", [("Players", "EntityRefPlayer")], OLDP, NEWP)
resize_file_all(Q + "CharacterSelection.cs", [], OLDP, NEWP)
resize_file_all(Q + "Round.cs", [], OLDP, NEWP,
                extra_subs=[(r"\b35\b", "63")])

# ---- score table index math
p = SRC / (Q + "RoundHelper.cs"); s = rd(p)
s = sub_count(r"\* 5 \+ teamID", "* 9 + teamID", s, 3, "RoundHelper")
wr(p, s)

# ---- input count + persistent round score table
p = SRC / (Q + "Input.cs"); s = rd(p)
s = sub_count(r"MAX_COUNT = 5;", "MAX_COUNT = 9;", s, 1, "Input")
wr(p, s)
p = SRC / "qstate/Quantum.Retimed.Assets/RoundSettings.cs"; s = rd(p)
s = sub_count(r"new int\[7, 5\]", "new int[7, 9]", s, 1, "RoundSettings")
wr(p, s)

# ---- entities + Frame: pool-aware literal rewrite
POOL_NAMES = sorted(re.findall(r'PatchArrayAccessor\("(\w+)0", "index", \d+\)', rd(SRC / (Q + "_entities_.cs"))),
                    key=len, reverse=True)
pool_re = re.compile(r"\b(" + "|".join(POOL_NAMES) + r")(?=\*|\(|Header\b|0\b|Size\b|Iterator\b| \w+\d*;)")

def pool_aware(path):
    p = SRC / path
    lines = rd(p).split("\n")
    cur = None
    for i, line in enumerate(lines):
        refs = pool_re.findall(line)
        if refs:
            cur = refs[-1]
        if cur in POOLS_RESIZE:
            o, n = POOLS_RESIZE[cur]
            new = line
            new = re.sub(r"(< |\[|=> |\"index\", |Count == )" + str(o) + r"\b(?!\.)", r"\g<1>" + str(n), new)
            new = re.sub(r"(int num\d* = )" + str(o - 1) + r";", r"\g<1>" + str(n - 1) + ";", new)
            if new != line:
                log.append(f"{path}:{i+1} [{cur}] {line.strip()}  ->  {new.strip()}")
                lines[i] = new
        lines[i] = lines[i].replace(f"Alloc({OLD_TOTAL})", f"Alloc({NEW_TOTAL})").replace(f"new EntityFilter[{OLD_TOTAL}]", f"new EntityFilter[{NEW_TOTAL}]")
    wr(p, "\n".join(lines))

p = SRC / (Q + "_entities_.cs"); s = rd(p)
for name, (o, n) in POOLS_RESIZE.items():
    s = expand_fields(s, name, name, o, n)
wr(p, s)
pool_aware(Q + "_entities_.cs")
pool_aware(Q + "Frame.cs")

# Alloc(533) anywhere else
for f in (SRC).rglob("*.cs"):
    t = rd(f)
    if f"({OLD_TOTAL})" in t or f" {OLD_TOTAL};" in t:
        t2 = t.replace(f"Alloc({OLD_TOTAL})", f"Alloc({NEW_TOTAL})").replace(f"new EntityFilter[{OLD_TOTAL}]", f"new EntityFilter[{NEW_TOTAL}]")
        if t2 != t:
            log.append(f"Alloc total in {f}")
            wr(f, t2)

print("\n".join(log))
print("NEW_TOTAL", NEW_TOTAL)

# ================= quantum.systems =================
S = "qsys/Quantum.Retimed.Systems/"
log.clear()
p = SRC / (S + "PlayerSystem_ApplyAccelerations.cs"); s = rd(p)
s = sub_count(r"new Constraint\[5\]", "new Constraint[9]", s, 1, "ApplyAcc")
s = sub_count(r"new Player\*\[5\]\[\]", "new Player*[9][]", s, 1, "ApplyAcc")
s = sub_count(r"i < 5;", "i < 9;", s, 2, "ApplyAcc")
wr(p, s)

p = SRC / (S + "RoundSystem.cs"); s = rd(p)
s = sub_count(r"KillCaps = new int\[5\] \{ 6, 6, 6, 10, 15 \}",
              "KillCaps = new int[10] { 6, 6, 6, 10, 15, 15, 15, 15, 15, 15 }", s, 1, "Round")
s = sub_count(r"KillExperienceMultiplier = new int\[5\] \{ 3, 3, 3, 2, 1 \}",
              "KillExperienceMultiplier = new int[10] { 3, 3, 3, 2, 1, 1, 1, 1, 1, 1 }", s, 1, "Round")
s = sub_count(r"ChampionshipExpericneMultiplier = new int\[5\] \{ 15, 15, 15, 5, 3 \}",
              "ChampionshipExpericneMultiplier = new int[10] { 15, 15, 15, 5, 3, 3, 3, 3, 3, 3 }", s, 1, "Round")
s = sub_count(r"for \(int (l|m|n) = 0; \1 < 5; \1\+\+\)", r"for (int \1 = 0; \1 < 9; \1++)", s, 3, "Round team loops")
s = sub_count(r"for \(int i = 0; i <= 5; i\+\+\)", "for (int i = 0; i <= 9; i++)", s, 1, "Round kill loop")
s = sub_count(r"ArrayUtil\.CreateMinusOneArray\(5\)", "ArrayUtil.CreateMinusOneArray(9)", s, 1, "Round ranks by team")
wr(p, s)

p = SRC / "qsys/QuantumGame.cs"; s = rd(p)
s = sub_count(r"PlayerCount > 5\)", "PlayerCount > 9)", s, 1, "QuantumGame")
s = sub_count(r"1-\{5\}", "1-{9}", s, 1, "QuantumGame")
wr(p, s)
print("\n".join(log))

# ---- rank -> points tables only have entries for up to 4/5 ranks: clamp
p = SRC / "qsys/Quantum.Retimed.Systems/RoundSystem.cs"; s = rd(p)
s = sub_count(r"roundEndPoints\[num11\]", "roundEndPoints[Math.Max(0, Math.Min(num11, roundEndPoints.Length - 1))]", s, 1, "Round points clamp")
s = sub_count(r"roundEndPoints\[num18\]", "roundEndPoints[Math.Max(0, Math.Min(num18, roundEndPoints.Length - 1))]", s, 1, "Round xp clamp")
if "using System;" not in s:
    s = "using System;\n" + s
wr(p, s)
print("\n".join(log[-2:]))

# ---- spawn: extra candidates beside each spawn point so 8 players do not stack
p = SRC / "qsys/Quantum.Retimed.Systems/PlayerSystem.cs"; s = rd(p)
a = s.index("\tpublic unsafe static FPVector2 GetBestSpawnPosition(Frame f, int teamID)")
b = s.index("return fPVector + RootToCenter;\n\t}", a) + len("return fPVector + RootToCenter;\n\t}")
s = s[:a] + (pathlib.Path(__file__).with_name("spawn_method.cs.txt").read_text(encoding="utf-8").rstrip("\n")) + s[b:]
wr(p, s)
log.append("PlayerSystem.GetBestSpawnPosition replaced")

# ---- rank -> points: spread ranks proportionally when there are more players than table entries
p = SRC / "qsys/Quantum.Retimed.Systems/RoundSystem.cs"; s = rd(p)
s = sub_count(r"roundEndPoints\[Math\.Max\(0, Math\.Min\(num11, roundEndPoints\.Length - 1\)\)\]",
              "roundEndPoints[RT8Rank(num11, array.Length, roundEndPoints.Length, 0)]", s, 1, "Round points spread")
s = sub_count(r"int num18 = array3\[player\.TeamID\.ID\] \+ num17;",
              "int num18 = (array.Length > roundEndPoints.Length) ? RT8Rank(array3[player.TeamID.ID], array.Length, roundEndPoints.Length, 0) : (array3[player.TeamID.ID] + num17);", s, 1, "Round xp spread")
s = s.replace("\tpublic unsafe static void EndRound(Frame f, int mostKills, int roundScoreOfWinningTeam, bool victory)",
              "\tprivate static int RT8Rank(int rank, int count, int len, int unused)\n\t{\n\t\tif (len <= 0) return 0;\n\t\tif (count <= len) return Math.Max(0, Math.Min(rank, len - 1));\n\t\treturn Math.Max(0, Math.Min(len - 1, (rank * (len - 1) + (count - 1) / 2) / (count - 1)));\n\t}\n\n\tpublic unsafe static void EndRound(Frame f, int mostKills, int roundScoreOfWinningTeam, bool victory)", 1)
wr(p, s)
print("\n".join(log[-3:]))

# ---- ammunition: more crates (beside spawn points) and a respawn table that goes past 4 players
p = SRC / "qsys/Quantum.Retimed.Systems/AmmunitionSystem.cs"; s = rd(p)
s = sub_count(r"AmmunitionSpawnDurations = new FP\[5\] \{ 22, 22, 22, 20, 15 \}",
              "AmmunitionSpawnDurations = new FP[10] { 22, 22, 22, 20, 15, 15, 14, 13, 12, 12 }", s, 1, "Ammo durations")
s = sub_count(r"\t\tFP time = f\.Global->Time\.Time;\n\t\tModifier modifier = f\.Global->Modifier;",
              "\t\tRT8ExtraCrates(f);\n\t\tFP time = f.Global->Time.Time;\n\t\tModifier modifier = f.Global->Modifier;", s, 1, "Ammo extra hook")
i = s.rindex("\tpublic unsafe static FP AmmunitionSpawnDuration(Frame f)")
s = s[:i] + pathlib.Path(__file__).with_name("ammo_method.cs.txt").read_text(encoding="utf-8").rstrip("\n") + "\n\n" + s[i:]
if "using Quantum.Core;" not in s:
    s = "using Quantum.Core;\n" + s
wr(p, s)
print("\n".join(log[-2:]))
