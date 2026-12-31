"""cells.py: reads what record.sh wrote, for the scripts beside it: the cells of each function, what each reads and writes, the blocks, and which registers are still read behind each cell."""
import collections
import re
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = (HERE.parents[2] / "src/PocketWasm/Operations.cs").read_text()
NUMBER = {k: int(v, 16) for k, v in re.findall(r"^\s+(\w+) = (0x[0-9A-F]+),", SOURCE, re.M)}
NAMES = {}
for k in ("Unreachable Br BrIf BrIfNot BrTable Return CallIndirect Call Select Copy CopyRange CopyTwo Const ConstHigh ConstLong GlobalGet GlobalSet GlobalGetAdd GlobalSetAdd AddShifted AddBr AddConst ShlConst ShrSConst ShrUConst AndConst UseMemory "
          "CallCopy GlobalMove GlobalSetReturn LoadSum LoadSumLong LoadSumByte LoadShifted LoadShiftedLong LoadShiftedShort LoadWord MemorySize MemoryGrow Rare CopyIn CopyOut TableGet TableSet ReturnCall ReturnCallIndirect CallRef ReturnCallRef GoOn").split():
    if k in NUMBER:
        NAMES[NUMBER[k]] = k
NAMES[0] = "Unreachable"
for i, c in enumerate("eq ne lt_s lt_u le_s le_u".split()):
    NAMES[NUMBER["BrIfCompare"] + i] = "Br_" + c
if "BrIfCompareLong" in NUMBER:
    for i, c in enumerate("eq ne lt_s lt_u le_s le_u and and_not i64.and i64.and_not andc andc_not long long_not".split()):
        NAMES[0xF0 + i] = "Br_64_" + c
for i, c in enumerate("eq ne lt_s lt_u ge_s ge_u".split()):
    NAMES[NUMBER["BrIfCompareConst"] + i] = "Br_" + c + "_const"
wat = """28 i32.load 29 i64.load 2A f32.load 2B f64.load 2C load8_s 2D load8_u 2E load16_s 2F load16_u 34 i64.load32_s 35 i64.load32_u 36 i32.store 37 i64.store 38 f32.store 39 f64.store 3A store8 3B store16 45 eqz 46 eq 47 ne 48 lt_s 49 lt_u 4C le_s 4D le_u
50 i64.eqz 51 i64.eq 52 i64.ne 53 i64.lt_s 54 i64.lt_u 57 i64.le_s 58 i64.le_u 5B f32.eq 5C f32.ne 5D f32.lt 5F f32.le 61 f64.eq 62 f64.ne 63 f64.lt 65 f64.le 67 clz 68 ctz 69 popcnt 6A add 6B sub 6C mul 6D div_s 6E div_u 6F rem_s 70 rem_u 71 and 72 or 73 xor 74 shl
75 shr_s 76 shr_u 77 rotl 78 rotr 79 i64.clz 7A i64.ctz 7C i64.add 7D i64.sub 7E i64.mul 83 i64.and 84 i64.or 85 i64.xor 86 i64.shl 87 i64.shr_s 88 i64.shr_u 92 f32.add 93 f32.sub 94 f32.mul 95 f32.div 99 f64.abs 9A f64.neg 9C f64.floor 9F f64.sqrt A0 f64.add A1 f64.sub
A2 f64.mul A3 f64.div AC extend_s AD extend_u B7 f64.from_s B8 f64.from_u BB promote B6 demote""".split()
for a, b in zip(wat[::2], wat[1::2]):
    NAMES.setdefault(int(a, 16), b)
for k in range(0x3C, 0x3F):
    NAMES.setdefault(k, "i64.store_%d" % k)
STORES = set(range(0x36, 0x3F))
LOADS = set(range(0x28, 0x36))
JUMPS = {"Br", "BrIf", "BrIfNot", "AddBr"} | {v for v in NAMES.values() if v.startswith("Br_")}
ENDS = {"Br", "AddBr", "BrTable", "Return", "Unreachable", "GlobalSetReturn", "ReturnCall", "ReturnCallIndirect", "ReturnCallRef"}
ONE = set(range(0x45, 0x46)) | {0x50} | set(range(0x67, 0x6A)) | set(range(0x79, 0x7C)) | set(range(0x8B, 0x92)) | set(range(0x99, 0xA0)) | set(range(0xA7, 0xC5)) | set(range(0xE8, 0xF0))


class Cell:
    __slots__ = "at op name d a b e c hits size reads writes goes low".split()

    def __repr__(self):
        return "%s d%d a%d c%d" % (self.name, self.d, self.a, self.c)


def signed(x, bits):
    return x - (1 << bits) if x >> bits - 1 else x


class Function:
    """cells: by their place; the second cell of a longer operation is not there. reads and writes are sets of registers; low: all registers from there on, for a call."""

    def __init__(self, address, locals_, given, constants, lines):
        self.address, self.locals, self.given, self.constants = address, locals_, given, constants
        self.cells, self.targets = {}, set()
        words = [int(x.split()[1], 16) for x in lines]
        hits = [int(x.split()[0]) for x in lines]
        p = 0
        while p < len(words):
            w = words[p]
            c = Cell()
            c.at, c.op, c.hits, c.size, c.low = p, w & 255, hits[p], 1, None
            c.name = NAMES.get(c.op, "op%02x" % c.op)
            c.d, c.a, c.b, c.e, c.c = w >> 8 & 4095, w >> 20 & 4095, w >> 32 & 4095, w >> 44 & 4095, signed(w >> 32, 32)
            c.reads, c.writes, c.goes = set(), set(), []
            n = c.name
            if n in ("Br",):
                c.goes = [p + 1 + c.c]
            elif n in ("BrIf", "BrIfNot"):
                c.reads, c.goes = {c.a}, [p + 1 + c.c]
            elif n.endswith("_const") and n.startswith("Br_"):
                c.reads, c.goes = {c.a}, [p + 1 + signed(w >> 48, 16)]
            elif n.startswith("Br_64_andc"):
                c.reads, c.goes = {c.a}, [p + 1 + signed(w >> 48, 16)]
            elif n.startswith("Br_64_long"):
                c.reads, c.goes = {c.a}, [p + 1 + c.c]
            elif n.startswith("Br_"):
                c.reads, c.goes = {c.d, c.a}, [p + 1 + c.c]
            elif n == "AddBr":
                c.reads, c.writes, c.goes = {c.a}, {c.a}, [p + 1 + signed(w >> 48, 16)]
            elif n == "BrTable":
                c.reads = {c.a}
                c.goes = list(range(p + 1, p + 2 + c.c))
            elif n == "Return":
                c.reads = {c.a}
            elif n == "Call":
                c.low = (w & 0xFFFFFFFF) >> 8
            elif n == "CallCopy":
                c.reads, c.writes, c.low = {c.a}, {w >> 52 & 4095}, w >> 8 & 4095
            elif n == "GlobalSetReturn":
                c.reads = {c.a, w >> 48 & 4095}
            elif n == "CallIndirect":
                c.reads, c.low, c.size = {c.a}, words[p + 1] >> 32, 2
            elif n == "Select":
                c.reads, c.writes = {c.a, c.b, c.e}, {c.d}
            elif n == "CopyTwo":
                c.reads, c.writes = {c.a} | ({c.b} - {c.d}), {c.d, c.e}
            elif n == "CopyRange":
                c.reads, c.writes = set(range(c.a, c.a + c.c)), set(range(c.d, c.d + c.c))
            elif n in ("Const", "ConstHigh", "GlobalGet", "GlobalGetAdd", "GlobalMove", "MemorySize"):
                c.writes = {c.d}
            elif n == "ConstLong":
                c.writes, c.size = {c.d}, 2
            elif n in ("GlobalSet", "GlobalSetAdd"):
                c.reads = {c.a}
            elif n == "AddShifted" or n.startswith("LoadShifted"):
                c.reads, c.writes = {c.a, c.b}, {c.d}
            elif n in ("UseMemory", "Unreachable"):
                pass
            elif c.op in STORES:
                c.reads = {c.d, c.a}
            elif c.op in LOADS or c.op in ONE or n in ("Copy", "LoadSum", "LoadSumLong", "LoadSumByte", "LoadWord", "AddConst", "ShlConst", "ShrSConst", "ShrUConst", "AndConst", "MemoryGrow", "TableGet"):
                c.reads, c.writes = {c.a}, {c.d}
            elif n == "Rare":
                c.size, c.low = 2, 0
                c.name = "Rare_%x" % (w >> 8 & 0x7FF)
            elif 0x46 <= c.op <= 0xC4:
                c.reads, c.writes = {c.a, c.b}, {c.d}
            else:
                raise ValueError("%s %x" % (n, w))
            self.targets.update(c.goes)
            self.cells[p] = c
            p += c.size
        self.order = sorted(self.cells)

    def next(self, c):
        """The places where it can go on."""
        r = list(c.goes)
        if c.name not in ENDS and c.at + c.size in self.cells:
            r.append(c.at + c.size)
        return r

    def live(self):
        """For each cell the registers that somebody reads behind it before they are written."""
        top = 4096
        before, after = {p: 0 for p in self.order}, {p: 0 for p in self.order}
        masks = {}
        for p in self.order:
            c = self.cells[p]
            use, kill = 0, 0
            for x in c.reads:
                use |= 1 << x
            for x in c.writes:
                kill |= 1 << x
            if c.low is not None:
                high = (1 << top) - (1 << c.low)
                use, kill = use | high, kill | (high if not c.name.startswith("Rare") else 0)
            masks[p] = use, ~kill
        work = True
        while work:
            work = False
            for p in reversed(self.order):
                c = self.cells[p]
                out = 0
                for q in self.next(c):
                    out |= before.get(q, 0)
                use, keep = masks[p]
                new = use | out & keep
                if out != after[p] or new != before[p]:
                    after[p], before[p], work = out, new, True
        return after

    def blocks(self):
        """Lists of cells that run one behind the other, with no jump into the middle."""
        now = []
        for p in self.order:
            c = self.cells[p]
            if p in self.targets and now:
                yield now
                now = []
            now.append(c)
            if c.goes or c.name in ENDS or c.name.startswith("Call"):
                yield now
                now = []
        if now:
            yield now


def read(folder):
    """{group: {program: [Function]}}"""
    all_ = collections.OrderedDict()
    for file in sorted(Path(folder).glob("*.txt")):
        group, name, _ = file.name.split(".")
        functions, head, lines, globals_ = [], None, [], {}
        for line in file.read_text().splitlines() + ["FUNCTION 0 0 0 0"]:
            if line.startswith("GLOBAL"):
                _, number, changes, type_, value = line.split()
                globals_[int(number)] = (changes == "1", type_, int(value, 16))
            elif line.startswith("FUNCTION"):
                if head:
                    functions.append(Function(*head, lines))
                    functions[-1].globals = globals_
                head, lines = [int(x) for x in line.split()[1:]], []
            else:
                lines.append(line)
        all_.setdefault(group, collections.OrderedDict())[name] = functions
    return all_


def shares(programs, count):
    """The mean over the programs of what count(function) gives by key, in percent of all cells that ran."""
    total = collections.Counter()
    for functions in programs.values():
        one, all_ = collections.Counter(), 0
        for f in functions:
            all_ += sum(c.hits for c in f.cells.values())
            one.update(count(f))
        for k, v in one.items():
            total[k] += 100 * v / all_ / len(programs)
    return total
