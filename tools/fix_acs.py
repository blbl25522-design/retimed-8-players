# Makes ILSpy's Assembly-CSharp output compile (C# 11 constructs unavailable on Unity's mscorlib).
import sys, pathlib
base = pathlib.Path(sys.argv[1])

def fix(fn, pairs):
    p = base / fn
    s = p.read_text(encoding="utf-8")
    for a, b in pairs:
        # depending on how ILSpy resolves the framework it may already emit the compatible form
        if a not in s and "[^1]" in a:
            continue
        assert a in s, (fn, a)
        s = s.replace(a, b)
    p.write_text(s, encoding="utf-8")

fix("TerrainColliderAsset.cs", [("public TerrainCollider Settings;", "public Quantum.TerrainCollider Settings;")])
fix("TerrainColliderAssetExt.cs", [("GetUnityAsset(this TerrainCollider data)", "GetUnityAsset(this Quantum.TerrainCollider data)")])
fix("CharacterColliderMessurment.cs", [("points[^1]", "points[points.Length - 1]")])
fix("IntersectLineTriangleTest.cs", [("points[^1]", "points[points.Length - 1]")])
fix("NetworkingPeer.cs", [("cachedParemeters[^1]", "cachedParemeters[cachedParemeters.Length - 1]"),
                          ("array3[^1]", "array3[array3.Length - 1]")])
fix("CharacterSelection.cs", [(
    "if (((World?.QuantumGame?.Frames?.Verified)?.Global->CharacterSelection.State ?? SelectionState.Committed) != SelectionState.Committed",
    "Frame __v = World?.QuantumGame?.Frames?.Verified;\n\t\tif ((__v != null ? __v.Global->CharacterSelection.State : SelectionState.Committed) != SelectionState.Committed")])
print("acs fixes applied")
