# ILSpy emits an explicit interface getter the C# compiler rejects; rewrite it as a property.
import sys, pathlib
p = pathlib.Path(sys.argv[1]) / "qsys" / "Quantum.Retimed.Systems.StoryMode" / "BombSystem.cs"
s = p.read_text(encoding="utf-8")
a = "\t[SpecialName]\n\tint ISignalOnCollisionStaticBomb.get_RuntimeIndex()\n\t{\n\t\treturn base.RuntimeIndex;\n\t}\n"
assert a in s, "BombSystem getter not found"
p.write_text(s.replace(a, "\tint ISignalOnCollisionStaticBomb.RuntimeIndex => base.RuntimeIndex;\n"), encoding="utf-8")
print("state fixes applied")
