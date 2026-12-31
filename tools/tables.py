#!/usr/bin/env python3
"""tables.py: prints the texts of src/PocketWasm/Operations.cs and Simd.cs: what each plain operation takes and gives, from the list of the standard."""
I32, I64, F32, F64 = range(4)
ops = {}


def put(first, count, takes, gives, two=False):
    for op in range(first, first + count):
        assert op not in ops
        ops[op] = takes | gives << 2 | two << 4


put(0x45, 1, I32, I32); put(0x46, 10, I32, I32, True); put(0x50, 1, I64, I32); put(0x51, 10, I64, I32, True)  # noqa: E702
put(0x5B, 6, F32, I32, True); put(0x61, 6, F64, I32, True)  # noqa: E702
for t, first, single, double in ((I32, 0x67, 3, 15), (I64, 0x79, 3, 15), (F32, 0x8B, 7, 7), (F64, 0x99, 7, 7)):
    put(first, single, t, t); put(first + single, double, t, t, True)  # noqa: E702
for op, (gives, takes) in enumerate([(I32, I64), (I32, F32), (I32, F32), (I32, F64), (I32, F64), (I64, I32), (I64, I32), (I64, F32), (I64, F32), (I64, F64), (I64, F64),
                                     (F32, I32), (F32, I32), (F32, I64), (F32, I64), (F32, F64), (F64, I32), (F64, I32), (F64, I64), (F64, I64), (F64, F32),
                                     (I32, F32), (I64, F64), (F32, I32), (F64, I64), (I32, I32), (I32, I32), (I64, I64), (I64, I64), (I64, I64)], 0xA7):
    put(op, 1, takes, gives)
assert sorted(ops) == list(range(0x45, 0xC5))
for i, (gives, takes) in enumerate([(I32, F32), (I32, F32), (I32, F64), (I32, F64), (I64, F32), (I64, F32), (I64, F64), (I64, F64)]):
    put(0xC5 + i, 1, takes, gives)
print("".join(chr(48 + ops[k]) for k in sorted(ops)))
print("".join(chr(48 + (t | log << 2)) for t, log in [
    (I32, 2), (I64, 3), (F32, 2), (F64, 3), (I32, 0), (I32, 0), (I32, 1), (I32, 1), (I64, 0), (I64, 0), (I64, 1), (I64, 1), (I64, 2), (I64, 2),
    (I32, 2), (I64, 3), (F32, 2), (F64, 3), (I32, 0), (I32, 1), (I64, 0), (I64, 1), (I64, 2)]))

# SIMD, a letter for each of the 256 operations: u, b, t: one, two, three vectors. s: a vector and a count. q: a vector, gives i32. p: a number for all lanes. e, r: one lane out, in.
# l, w: load and store. m, n: load and store of one lane. c: a constant. h: a shuffle. -: there is none.
simd = ["-"] * 256


def lanes(first, letters):
    for i, letter in enumerate(letters):
        if letter != "-":
            assert simd[first + i] == "-", first + i
            simd[first + i] = letter


lanes(0, "l" * 11 + "wchb" + "p" * 6 + "eereererererer" + "b" * 42 + "ubbbbtq" + "mmmmnnnn" + "ll" + "uu")
lanes(96, "uuuqqbb" + "uuuu" + "sssbbbbbb" + "uu" + "bbbb" + "ub" + "uuuu")
lanes(128, "uubqqbbuuuusssbbbbbbubbbbb-bbbbb")
lanes(160, "uu-qq--uuuusssb--b---bbbbbb-bbbb")
lanes(192, "uu-qq--uuuusssb--b---bbbbbbbbbbb")
lanes(224, "uu-ubbbbbbbb" * 2 + "u" * 8)
print("".join(simd))
