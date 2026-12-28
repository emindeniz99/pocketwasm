"""What WebAssembly 3.0 says of its numeric instructions, chapter 4.3, in the words of Z3. Written from the text of the standard and not from the core.

numeric(ctx, op, x, y) gives the result as bits, and ends in a trap as the standard does. Where the standard leaves the bits of a NaN open, right() says what is allowed."""
import z3
from il import Ended, RNE, RTN, RTP, RTZ, SORT, divide, is_nan, plain, quiet

I32, I64, F32, F64 = "i32", "i64", "f32", "f64"
BITS = {I32: 32, I64: 64, F32: 32, F64: 64}
OPS = {}


def of(first, names, takes, gives):
    for k, n in enumerate(names.split()):
        OPS[first + k] = (n, takes, gives)


INT = "clz ctz popcnt", "add sub mul div_s div_u rem_s rem_u and or xor shl shr_s shr_u rotl rotr"
FLOAT = "abs neg ceil floor trunc nearest sqrt", "add sub mul div min max copysign"
of(0x45, "eqz", [I32], I32)
of(0x46, "eq ne lt_s lt_u gt_s gt_u le_s le_u ge_s ge_u", [I32, I32], I32)
of(0x50, "eqz", [I64], I32)
of(0x51, "eq ne lt_s lt_u gt_s gt_u le_s le_u ge_s ge_u", [I64, I64], I32)
of(0x5B, "eq ne lt gt le ge", [F32, F32], I32)
of(0x61, "eq ne lt gt le ge", [F64, F64], I32)
for one, start in (I32, 0x67), (I64, 0x79):
    of(start, INT[0], [one], one)
    of(start + 3, INT[1], [one, one], one)
for one, start in (F32, 0x8B), (F64, 0x99):
    of(start, FLOAT[0], [one], one)
    of(start + 7, FLOAT[1], [one, one], one)
of(0xA7, "wrap", [I64], I32)
of(0xA8, "trunc_s trunc_u", [F32], I32)
of(0xAA, "trunc_s trunc_u", [F64], I32)
of(0xAC, "extend_s extend_u", [I32], I64)
of(0xAE, "trunc_s trunc_u", [F32], I64)
of(0xB0, "trunc_s trunc_u", [F64], I64)
of(0xB2, "convert_s convert_u", [I32], F32)
of(0xB4, "convert_s convert_u", [I64], F32)
of(0xB6, "demote", [F64], F32)
of(0xB7, "convert_s convert_u", [I32], F64)
of(0xB9, "convert_s convert_u", [I64], F64)
of(0xBB, "promote", [F32], F64)
of(0xBC, "reinterpret", [F32], I32)
of(0xBD, "reinterpret", [F64], I64)
of(0xBE, "reinterpret", [I32], F32)
of(0xBF, "reinterpret", [I64], F64)
of(0xC0, "extend8_s extend16_s", [I32], I32)
of(0xC2, "extend8_s extend16_s extend32_s", [I64], I64)
of(0x100, "trunc_sat_s trunc_sat_u", [F32], I32)
of(0x102, "trunc_sat_s trunc_sat_u", [F64], I32)
of(0x104, "trunc_sat_s trunc_sat_u", [F32], I64)
of(0x106, "trunc_sat_s trunc_sat_u", [F64], I64)


def title(op):
    n, takes, gives = OPS[op]
    return "%s.%s%s" % (takes[0] if gives == I32 and len(takes) == 2 or n == "eqz" else gives, n, "_" + takes[0] if takes[0] != gives and len(takes) == 1 and n != "eqz" else "")


def whole_part(ctx, name, x, w, gives):
    """trunc and trunc_sat: the number without its fraction, if the type has room for it."""
    s, n, isSigned = SORT[w], BITS[gives], name.endswith("_s")
    v = z3.fpBVToFP(x, s)
    t = z3.fpRoundToIntegral(RTZ, v)
    low, high = (-(1 << n - 1), 1 << n - 1) if isSigned else (0, 1 << n)
    below, above = z3.fpLT(t, z3.FPVal(low, s)), z3.fpGEQ(t, z3.FPVal(high, s))
    value = (z3.fpToSBV if isSigned else z3.fpToUBV)(RTZ, v, z3.BitVecSort(n))
    if "sat" in name:
        return z3.If(z3.fpIsNaN(v), z3.BitVecVal(0, n), z3.If(below, z3.BitVecVal(low, n), z3.If(above, z3.BitVecVal(high - 1, n), value)))
    if ctx.branch(z3.fpIsNaN(v)):
        raise Ended("Trap", "invalid conversion to integer")
    if ctx.branch(z3.Or(below, above)):
        raise Ended("Trap", "integer overflow")
    return value


def count(x, w, name):
    if name == "popcnt":
        # Added in pairs, which is the same sum and an easier question.
        parts = [z3.ZeroExt(w - 1, z3.Extract(k, k, x)) for k in range(w)]
        while len(parts) > 1:
            parts = [a + b for a, b in zip(parts[::2], parts[1::2])]
        return parts[0]
    r = z3.BitVecVal(w, w)
    # The last one that is asked is the one that counts: for clz the highest bit, for ctz the lowest.
    for k in range(w) if name == "clz" else range(w - 1, -1, -1):
        r = z3.If(z3.Extract(k, k, x) == 1, z3.BitVecVal(w - 1 - k if name == "clz" else k, w), r)
    return r


def number(ctx, op, x, y):
    """The result as a number of Z3, a term of bits or one of floating point, for floating point as IEEE 754 has it."""
    name, takes, gives = OPS[op]
    t, w, g = takes[0], BITS[takes[0]], BITS[gives]
    yes = lambda b: z3.If(b, z3.BitVecVal(1, 32), z3.BitVecVal(0, 32))
    if name == "reinterpret":
        return x
    if name == "wrap":
        return z3.Extract(31, 0, x)
    if name.startswith("extend"):
        n = {"extend_s": 32, "extend_u": 32}.get(name) or int(name[6:-2])
        return (z3.ZeroExt if name == "extend_u" else z3.SignExt)(g - n, z3.Extract(n - 1, 0, x) if n < w else x)
    if name.startswith("convert"):
        return (z3.fpSignedToFP if name == "convert_s" else z3.fpUnsignedToFP)(RNE, x, SORT[g])
    if name.startswith("trunc_"):
        return whole_part(ctx, name, x, w, gives)
    if t in (I32, I64):
        if name == "eqz":
            return yes(x == 0)
        if name in ("clz", "ctz", "popcnt"):
            return count(x, w, name)
        if name.startswith(("div", "rem")):
            if ctx.branch(y == 0):
                raise Ended("Trap", "integer divide by zero")
            if name == "div_s" and ctx.branch(z3.And(x == 1 << w - 1, y == -1)):
                raise Ended("Trap", "integer overflow")
            return divide(x, y, name[:3], name.endswith("_s"))
        k = y & w - 1 if y is not None else None
        r = {
            "eq": lambda: x == y, "ne": lambda: x != y, "lt_s": lambda: x < y, "lt_u": lambda: z3.ULT(x, y), "gt_s": lambda: x > y, "gt_u": lambda: z3.UGT(x, y),
            "le_s": lambda: x <= y, "le_u": lambda: z3.ULE(x, y), "ge_s": lambda: x >= y, "ge_u": lambda: z3.UGE(x, y),
            "add": lambda: x + y, "sub": lambda: x - y, "mul": lambda: x * y, "and": lambda: x & y, "or": lambda: x | y, "xor": lambda: x ^ y,
            "shl": lambda: x << k, "shr_s": lambda: x >> k, "shr_u": lambda: z3.LShR(x, k), "rotl": lambda: z3.RotateLeft(x, k), "rotr": lambda: z3.RotateRight(x, k),
        }[name]()
        return yes(r) if z3.is_bool(r) else r
    sign = z3.Extract(w - 1, w - 1, x)
    if name == "abs":
        return x & (1 << w - 1) - 1
    if name == "neg":
        return x ^ 1 << w - 1
    if name == "copysign":
        return z3.Concat(z3.Extract(w - 1, w - 1, y), z3.Extract(w - 2, 0, x))
    a, b = z3.fpBVToFP(x, SORT[w]), z3.fpBVToFP(y, SORT[w]) if y is not None else None
    if name in ("eq", "ne", "lt", "gt", "le", "ge"):
        return yes({"eq": lambda: z3.fpEQ(a, b), "ne": lambda: z3.Not(z3.fpEQ(a, b)), "lt": lambda: z3.fpLT(a, b), "gt": lambda: z3.fpGT(a, b), "le": lambda: z3.fpLEQ(a, b), "ge": lambda: z3.fpGEQ(a, b)}[name]())
    if name in ("min", "max"):
        # Of two zeros with other signs the smaller one is -0.
        either = z3.If(sign == 1, a, b) if name == "min" else z3.If(sign == 1, b, a)
        first = z3.fpLT(a, b) if name == "min" else z3.fpGT(a, b)
        return z3.If(z3.Or(z3.fpIsNaN(a), z3.fpIsNaN(b)), z3.fpNaN(SORT[w]), z3.If(z3.And(z3.fpIsZero(a), z3.fpIsZero(b)), either, z3.If(first, a, b)))
    return {
        "add": lambda: z3.fpAdd(RNE, a, b), "sub": lambda: z3.fpSub(RNE, a, b), "mul": lambda: z3.fpMul(RNE, a, b), "div": lambda: z3.fpDiv(RNE, a, b), "sqrt": lambda: z3.fpSqrt(RNE, a),
        "ceil": lambda: z3.fpRoundToIntegral(RTP, a), "floor": lambda: z3.fpRoundToIntegral(RTN, a), "trunc": lambda: z3.fpRoundToIntegral(RTZ, a), "nearest": lambda: z3.fpRoundToIntegral(RNE, a),
        "demote": lambda: z3.fpFPToFP(RNE, a, SORT[32]), "promote": lambda: z3.fpFPToFP(RNE, a, SORT[64]),
    }[name]()


def right(op, value, bits, given):
    """Whether these bits are a result that the standard allows. For a NaN that a calculation gives it wants a quiet one, and the canonical one when each NaN that went in was; the sign is free."""
    if not z3.is_fp(value):
        return bits == value
    w = bits.size()
    nan = z3.And(quiet(bits, w), z3.Implies(z3.And([z3.Or(z3.Not(is_nan(g, g.size())), plain(g, g.size())) for g in given]), plain(bits, w)))
    return z3.If(z3.fpIsNaN(value), nan, z3.fpBVToFP(bits, SORT[w]) == value)
