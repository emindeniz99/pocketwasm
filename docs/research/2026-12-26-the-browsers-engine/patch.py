#!/usr/bin/env python3
"""patch.py SRC [every]: puts Browser.cs into a copy of src/WasmCore, and gives Memory and Instance the few lines that a memory in the browser needs. Fails when the core has changed there.
every: each module goes to the browser when the trial takes it, without a word from the game: for the official tests."""
from pathlib import Path
import shutil
import sys

src, here = Path(sys.argv[1]), Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent.parent.parent / "tools"))
import find_code  # noqa: E402

BEGIN, END = "#if WASM_COMPILED && UNITY_WEBGL && !UNITY_EDITOR\n", "\n#endif\n"


def put(name, *pairs):
    f = src / name
    text = f.read_text(encoding="utf-8")
    for old, new in pairs:
        text = find_code.replace(text, old, new)
    f.write_text(text, encoding="utf-8")


shutil.copy(here / "Browser.cs", src / "Browser.cs")
put("Store.cs", ("public long BytesUsed", "internal long BytesLeft { get { return limits.Bytes - taken; } }\ninternal bool IsFirst { get { return nesting <= 1; } }\npublic long BytesUsed"))
put("Memory.cs",
    ("public long Size { get; private set; }",
     BEGIN + "internal Browser Away;\nlong here;\npublic long Size { get { return Away != null ? Away.Pages() << 16 : here; } private set { here = value; } }\n#else\npublic long Size { get; private set; }" + END),
    ("internal void Copy(ReadOnlySpan<byte> from, long to)\n{", "internal void Copy(ReadOnlySpan<byte> from, long to)\n{\n" + BEGIN + "if (Away != null) { Away.Write(to, from); return; }" + END),
    ("long e = Check(at, length); if (length == 0) return default;", "long e = Check(at, length); if (length == 0) return default;\n" + BEGIN + "if (Away != null) { Store.Fits(length); var far = new byte[length]; Away.Read(e, far); return far; }" + END),
    ("long e = Check(at, 1); return (byte)Get(Words, e, 1);", "long e = Check(at, 1);\n" + BEGIN + "if (Away != null) { Span<byte> one = stackalloc byte[1]; Away.Read(e, one); return one[0]; }" + END + "return (byte)Get(Words, e, 1);"),
    ("long e = Check(at, 1); Set(Words, e, 1, value);", "long e = Check(at, 1);\n" + BEGIN + "if (Away != null) { Span<byte> one = stackalloc byte[1]; one[0] = value; Away.Write(e, one); return; }" + END + "Set(Words, e, 1, value);"),
    ("return (int)Get(Words, Check(at, 4), 4);", BEGIN + "if (Away != null) { Span<byte> four = stackalloc byte[4]; Away.Read(Check(at, 4), four); return four[0] | four[1] << 8 | four[2] << 16 | four[3] << 24; }" + END + "return (int)Get(Words, Check(at, 4), 4);"),
    ("Set(Words, Check(at, 4), 4, value);", BEGIN + "if (Away != null) { Span<byte> four = stackalloc byte[4]; four[0] = (byte)value; four[1] = (byte)(value >> 8); four[2] = (byte)(value >> 16); four[3] = (byte)(value >> 24); Away.Write(Check(at, 4), four); return; }" + END + "Set(Words, Check(at, 4), 4, value);"))
# The interpreter has no way to a memory in the browser.
put("Instance.cs", ("Main = Memory ?? store.NoMemory;", "Main = Memory ?? store.NoMemory;\n" + BEGIN + "if (Memory != null && Main.Away != null) Fail.Unlinkable(\"a memory in the browser\");" + END))
# The browser fills the memory and the tables itself.
put("Instance.cs",
    ("if (!one.Active || !begin) continue; int[] table", "if (!one.Active || !begin || Main.Is(this)) continue; int[] table"),
    ("if (!one.Active || !begin) continue; long to", "if (!one.Active || !begin || Main.Is(this)) continue; long to"))
put("Memory.cs", ("internal long Check(int at, int length)", BEGIN + "internal bool Is(Instance one) { return Away != null && Away.I == one; }\n#else\ninternal bool Is(Instance one) { return false; }" + END + "internal long Check(int at, int length)"))
if sys.argv[2:] == ["every"]:
    put("Module.cs", ("if (check) new Validator(this, work).Check();\n#endif", "if (check) new Validator(this, work).Check();\n#endif\nif (Browser.Use(this, out string why)) Browser.Took++; else Browser.Left++;"))
    put("Browser.cs", ("bool Strict;", "bool Strict = true;"), ("open[handle] = new WeakReference<Browser>(this);", "open[handle] = new WeakReference<Browser>(this);\nif (handle > 60) WasmWebClose(handle - 60);"))
