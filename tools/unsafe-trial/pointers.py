#!/usr/bin/env python3
"""pointers.py FROM TO: a copy of the core FROM (src/PocketWasm) whose main loop uses pointers. For WASM_NO_PIECES: memory is one block."""
import re, shutil, sys
from pathlib import Path
a, b = Path(sys.argv[1]), Path(sys.argv[2])
b.mkdir(parents=True, exist_ok=True)
for f in a.glob("*.cs"): shutil.copy(f, b)
def edit(name, *pairs):
    t = (b/name).read_text()
    for old, new, *n in pairs:
        n = n[0] if n else 1
        assert t.count(old) == n, (name, t.count(old), old)
        t = t.replace(old, new)
    (b/name).write_text(t)
edit("Externs.cs", ("internal Ins[] Code;", "internal Ins[] Code; internal unsafe Ins* CodeAt;"))
edit("Compiler.cs", ("f.Code = made;", "f.Code = made; unsafe { f.CodeAt = (Ins*)Pins.At(made); }"))
edit("Store.cs", ("Stack = new long[limits.Registers];", "Stack = new long[limits.Registers]; unsafe { StackAt = (long*)Pins.At(Stack); }"), ("internal readonly long[] Stack;", "internal readonly long[] Stack; internal unsafe long* StackAt;"))
t = (b/"Memory.cs").read_text()
t = t.replace("internal int[] Words = NoWords.List;", "internal int[] Words = NoWords.List; internal unsafe byte* Bytes;")
t, n = re.subn(r"(\t\t\tSize = size;\n)", r"\1#if WASM_NO_PIECES\n\t\t\tunsafe { Bytes = (byte*)Pins.At(Words); }\n#endif\n", t); assert n == 1
(b/"Memory.cs").write_text(t)
(b/"Pins.cs").write_text("""using System; using System.Runtime.InteropServices;
namespace PocketWasm { static class Pins { // Never let go: a trial. .NET and Mono move arrays, il2cpp does not.
	internal static unsafe void* At(Array a) { return a.Length == 0 ? null : (void*)GCHandle.Alloc(a, GCHandleType.Pinned).AddrOfPinnedObject(); } } }
""")
t = (b/"Interpreter.cs").read_text()
i = t.index("\t\tvoid Run(Function to, int at)")
head, r = t[:i], t[i:]
def sub(old, new, n=1):
    global r
    assert r.count(old) == n, (r.count(old), old)
    r = r.replace(old, new)
sub("void Run(", "unsafe void Run(")
sub("long[] s = Stack, globals = Globals;", "long* basis = StackAt, s = basis; long[] globals = Globals;")
sub("Ins[] c;", "Ins* c;")
sub("var m = NoWords.List;", "byte* m = null; long end = 0; Memory one = null;")
sub("Array.Copy(s, fp + i.A, s, fp + i.D, i.B)", "Array.Copy(Stack, fp + i.A, Stack, fp + i.D, i.B)")
sub("fp + f.Frame > s.Length", "fp + f.Frame > Stack.Length")
sub("Objects(c, pc, fp, f)", "Objects(f.Code, pc, fp, f)")
sub("Simd(ref i, fp, m, ref c[pc])", "Simd(ref *i, fp, one.Words, ref c[pc])")
r = re.sub(r"m = (\(\(Memory\)f\.Home\.Items\[2\]\[i\.D\]\)|f\.Home\.Main)\.Words;", r"one = \1; m = one.Bytes; end = one.Size;", r)
r = r.replace("c = f.Code;", "c = f.CodeAt;")
r = re.sub(r"\bfp = (frames\[r \+ 2\]|at);", r"fp = \1; s = basis + fp;", r)
r = r.replace("s[fp + ", "s[").replace("s[fp]", "s[0]")
sub("ref Ins i = ref c[pc++];", "Ins* i = c + pc++;")
r = r.replace("ref i, ", "ref *i, ")
r = re.sub(r"\bi\.(Op|A|B|D)\b", r"i->\1", r)
# memory
j = r.index("\t\t\t\t\tcase 0x28: case 0x2A"); k = r.index("#if !WASM_NO_MEMORIES", j)
load = lambda codes, n, what: "\t\t\t\t\t%s { long e = (uint)s[i->A] + (long)(uint)i->B; if (e + %d > end) Outside(); s[i->D] = *(%s*)(m + e); } break;\n" % (" ".join("case 0x%X:" % c for c in codes), n, what)
store = lambda codes, n, what: "\t\t\t\t\t%s { long e = (uint)s[i->A] + (long)(uint)i->D; if (e + %d > end) Outside(); *(%s*)(m + e) = (%s)s[i->B]; } break;\n" % (" ".join("case 0x%X:" % c for c in codes), n, what, what)
r = r[:j] + load([0x28,0x2A,0x34],4,"int") + load([0x35],4,"uint") + load([0x29,0x2B],8,"long") + load([0x2C,0x30],1,"sbyte") + load([0x2D,0x31],1,"byte") + load([0x2E,0x32],2,"short") + load([0x2F,0x33],2,"ushort") + \
    store([0x36,0x38,0x3E],4,"int") + store([0x37,0x39],8,"long") + store([0x3A,0x3C],1,"byte") + store([0x3B,0x3D],2,"short") + r[k:]
head += "\t\t[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static void Outside() { Fail.Trap(\"out of bounds memory access\"); }\n\n"
(b/"Interpreter.cs").write_text(head + r)
