"""loops.py COUNT SEED FOLDER [proposals|atomics]: modules whose loops run every vector operation on changing values, and every kind of access to four memories. Functions of wasm-smith end long before they get to such an operation (see reached.py). Gives a line in base64 for each, for smith.mjs and referee/.
proposals: also relaxed vectors, arithmetic with 128 bits and memories with pages of one byte, which only wasmtime can judge. atomics: also the instructions of the proposal for threads, on shared memories and others."""
import base64, os, random, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
count, seed, folder, proposals, atomics = int(sys.argv[1]), int(sys.argv[2]), sys.argv[3], sys.argv[4:] == ["proposals"], sys.argv[4:] == ["atomics"]
INTS = ["i8x16", "i16x8", "i32x4", "i64x2"]
FLOATS = ["f32x4", "f64x2"]
LANES = {"i8x16": 16, "i16x8": 8, "i32x4": 4, "i64x2": 2, "f32x4": 4, "f64x2": 2}
SCALAR = {"i8x16": "i32", "i16x8": "i32", "i32x4": "i32", "i64x2": "i64", "f32x4": "f32", "f64x2": "f64"}
# By what they take: v two vectors, u one, s a vector and a shift, t three; and what they give.
binary, unary, shift, tested, three = [], [], [], [], []
for s in INTS:
    signs = ["_s", "_u"] if s != "i64x2" else ["_s"]
    binary += [f"{s}.{o}" for o in ["eq", "ne", "add", "sub"]] + [f"{s}.{o}{x}" for o in ["lt", "gt", "le", "ge"] for x in signs]
    unary += [f"{s}.abs", f"{s}.neg"]; shift += [f"{s}.shl", f"{s}.shr_s", f"{s}.shr_u"]; tested += [f"{s}.all_true", f"{s}.bitmask"]
    if s != "i64x2": binary += [f"{s}.{o}{x}" for o in ["min", "max"] for x in signs]
    if s != "i8x16": binary.append(f"{s}.mul")
for s in ["i8x16", "i16x8"]: binary += [f"{s}.{o}{x}" for o in ["add_sat", "sub_sat"] for x in ["_s", "_u"]] + [f"{s}.avgr_u"]
binary += ["i8x16.swizzle", "i16x8.q15mulr_sat_s", "i32x4.dot_i16x8_s", "v128.and", "v128.or", "v128.xor", "v128.andnot"]
unary += ["v128.not", "i8x16.popcnt"]; tested.append("v128.any_true"); three.append("v128.bitselect")
for a, b in zip(INTS[1:], INTS):
    for x in "su":
        if a != "i64x2": unary.append(f"{a}.extadd_pairwise_{b}_{x}"); binary.append(f"{b}.narrow_{a}_{x}")
        for h in ["low", "high"]: unary.append(f"{a}.extend_{h}_{b}_{x}"); binary.append(f"{a}.extmul_{h}_{b}_{x}")
for x in "su": unary += [f"i32x4.trunc_sat_f32x4_{x}", f"i32x4.trunc_sat_f64x2_{x}_zero"]
floatbinary = [f"{s}.{o}" for s in FLOATS for o in ["add", "sub", "mul", "div", "min", "max", "pmin", "pmax"]]
floatunary = [f"{s}.{o}" for s in FLOATS for o in ["abs", "neg", "sqrt", "ceil", "floor", "trunc", "nearest"]] + ["f32x4.convert_i32x4_s", "f32x4.convert_i32x4_u", "f64x2.convert_low_i32x4_s", "f64x2.convert_low_i32x4_u", "f32x4.demote_f64x2_zero", "f64x2.promote_low_f32x4"]
binary += [f"{s}.{o}" for s in FLOATS for o in ["eq", "ne", "lt", "gt", "le", "ge"]]
relaxed = {"v": ["i8x16.relaxed_swizzle", "i16x8.relaxed_q15mulr_s", "i16x8.relaxed_dot_i8x16_i7x16_s", "f32x4.relaxed_min", "f32x4.relaxed_max", "f64x2.relaxed_min", "f64x2.relaxed_max"],
    "u": ["i32x4.relaxed_trunc_f32x4_s", "i32x4.relaxed_trunc_f32x4_u", "i32x4.relaxed_trunc_f64x2_s_zero", "i32x4.relaxed_trunc_f64x2_u_zero"],
    "t": [f"{s}.relaxed_{o}" for s in FLOATS for o in ["madd", "nmadd"]] + [f"{s}.relaxed_laneselect" for s in INTS] + ["i32x4.relaxed_dot_i8x16_i7x16_add_s"]}
LOADS = {"i32.load": 4, "i64.load": 8, "f32.load": 4, "f64.load": 8, **{f"i32.load{n}_{x}": n // 8 for n in (8, 16) for x in "su"}, **{f"i64.load{n}_{x}": n // 8 for n in (8, 16, 32) for x in "su"}}
STORES = {"i32.store": 4, "i64.store": 8, "f32.store": 4, "f64.store": 8, "i32.store8": 1, "i32.store16": 2, "i64.store8": 1, "i64.store16": 2, "i64.store32": 4}
VLOADS = {"v128.load": 16, **{f"v128.load{n}_{x}": 8 for n in ("8x8", "16x4", "32x2") for x in "su"}, **{f"v128.load{n}_splat": n // 8 for n in (8, 16, 32, 64)}, "v128.load32_zero": 4, "v128.load64_zero": 8}
ATOMICS = {"i32": [("", 4), ("8", 1), ("16", 2)], "i64": [("", 8), ("8", 1), ("16", 2), ("32", 4)]}
EDGES = [0, 1, -1, 2, 7, 127, 128, 255, 256, 32767, 32768, 65535, 65536, 2147483647, -2147483648, 0x55555555, 0x7F7F7F7F, -0x7F7F7F80, 0x7F800000, 0x7FC00000, -0x800000, 0x3F800000, 0x4F000000, 0x00800000, 0x43300000, 0x41E00000]


def module(number):
    r = random.Random(seed * 1000003 + number)
    some = lambda a, b: r.randrange(a, b + 1)
    # Memories: addresses of 32 and 64 bits, and pages of one byte. size: bytes that are surely there.
    memories = [(False, 65536, "1 3")]
    for _ in range(some(1, 3)):
        wide = r.random() < .5
        if proposals and r.random() < .7: n = some(40, 70000); memories.append((wide, n, f"{n} {n + 3000} (pagesize 1)"))
        else: n = some(1, 2); memories.append((wide, n * 65536, f"{n} {n + 1}" + (" shared" if atomics and r.random() < .6 else "")))
    r.shuffle(memories)
    out = ["(module"]
    for i, (wide, _, text) in enumerate(memories): out.append(f'(memory $m{i} (export "m{i}") {"i64 " if wide else ""}{text})')
    out.append('(data $d "%s")' % "".join("\\%02x" % some(0, 255) for _ in range(64)))
    for i, (wide, size, _) in enumerate(memories): out.append('(data (memory $m%d) (%s.const %d) "%s")' % (i, "i64" if wide else "i32", some(0, size - 32), "".join("\\%02x" % some(0, 255) for _ in range(32))))
    out.append('(global $s (mut i32) (i32.const 1)) (global $acc (export "acc") (mut i32) (i32.const 0))')
    out.append("(func $rnd (result i32) (global.set $s (i32.add (i32.mul (global.get $s) (i32.const 1103515245)) (i32.const 12345))) (i32.xor (global.get $s) (i32.shr_u (global.get $s) (i32.const 15))))")
    out.append("(func $note (param i32) (global.set $acc (i32.add (i32.mul (global.get $acc) (i32.const 31)) (local.get 0))))")
    out.append("(func $look (param v128) (call $note (i32x4.extract_lane 0 (local.get 0))) (call $note (i32x4.extract_lane 1 (local.get 0))) (call $note (i32x4.extract_lane 2 (local.get 0))) (call $note (i32x4.extract_lane 3 (local.get 0))))")
    # Every edge value has a place in a table of the code, chosen while it runs.
    out.append("(func $edge (result i32) (local i32) (local.set 0 (i32.rem_u (call $rnd) (i32.const %d)))" % (len(EDGES) + 6))
    for i, x in enumerate(EDGES): out.append(f"(if (i32.eq (local.get 0) (i32.const {i})) (then (return (i32.const {x}))))")
    out.append("(call $rnd))")
    # The bits of a NaN are each engine's own, so every result with floats loses them.
    out.append("(func $f32x4 (param v128) (result v128) (v128.bitselect (local.get 0) (v128.const i32x4 0x7fc00000 0x7fc00000 0x7fc00000 0x7fc00000) (f32x4.eq (local.get 0) (local.get 0))))")
    out.append("(func $f64x2 (param v128) (result v128) (v128.bitselect (local.get 0) (v128.const i64x2 0x7ff8000000000000 0x7ff8000000000000) (f64x2.eq (local.get 0) (local.get 0))))")
    out.append("(func $f32 (param f32) (result f32) (if (result f32) (f32.eq (local.get 0) (local.get 0)) (then (local.get 0)) (else (f32.const nan))))")
    out.append("(func $f64 (param f64) (result f64) (if (result f64) (f64.eq (local.get 0) (local.get 0)) (then (local.get 0)) (else (f64.const nan))))")

    def clean(name, text):
        shape = name.split(".")[0]
        return f"(call ${shape} {text})" if shape in FLOATS and ("relaxed_lane" not in name) else text
    def place(m, bytes_):
        """An address and an offset where so many bytes fit, now and then one that is just too far."""
        wide, size, _ = memories[m]
        offset = r.choice([0, 0, 1, 4, some(0, min(size - 32, 60000)), some(0, min(size - 32, 60000))])
        room = max(size - offset - bytes_, 0) + 1
        at = f"(i32.rem_u (call $rnd) (i32.const {room}))" if r.random() < .9985 else f"(i32.const {r.choice([room, room + 1, room + 5000, -1])})"
        if wide: at = f"(i64.extend_i32_u {at})"
        align = r.choice([a for a in (1, 2, 4, 8, 16) if a <= bytes_])
        return f"offset={offset}" if offset else "", f"align={align}", at
    def atomic(t, d):
        """An atomic instruction that gives a number of type t."""
        m = some(0, len(memories) - 1); wide, size, text = memories[m]
        if t == "i32" and r.random() < .2:
            # The time is 0: a call that nobody can wake may not wait.
            o, at = whole(m, 8)
            if "shared" not in text or r.random() < .3: return f"(memory.atomic.notify $m{m} {whole(m, 4)[0]} {whole(m, 4)[1]} (call $edge))"
            return f"(memory.atomic.wait32 $m{m} {o} {at} {r.choice(['(call $edge)', f'(i32.load $m{m} {at_(m, 4)})', '(i32.const 0)'])} (i64.const 0))" if r.random() < .5 else f"(memory.atomic.wait64 $m{m} {o} {at} {number_('i64', 0)} (i64.const 0))"
        part, bytes_ = r.choice(ATOMICS[t]); o, at = whole(m, bytes_); u = "_u" if part else ""
        k = r.random()
        if k < .25: return f"({t}.atomic.load{part}{u} $m{m} {o} {at})"
        # What is expected is any number, or what stands there with other bits above, which must not count.
        if k < .5: return f"({t}.atomic.rmw{part}.cmpxchg{u} $m{m} {o} (local.tee $a{int(wide)} {at}) {r.choice([number_(t, 0), f'({t}.or ({t}.shl {number_(t, 0)} ({t}.const {bytes_ * 8 % (32 if t == 'i32' else 64)})) ({t}.atomic.load{part}{u} $m{m} {o} (local.get $a{int(wide)})))'] if part else [number_(t, 0), f'({t}.atomic.load $m{m} {o} (local.get $a{int(wide)}))'])} {number_(t, d - 1)})"
        return f"({t}.atomic.rmw{part}.{r.choice(['add', 'sub', 'and', 'or', 'xor', 'xchg'])}{u} $m{m} {o} {at} {number_(t, d - 1)})"
    def whole(m, bytes_):
        """An offset and an address whose sum is a multiple of so many bytes, but for a few."""
        wide, size, _ = memories[m]; offset = r.choice([0, 0, bytes_, some(0, 2000) * bytes_, some(0, 30)]); most = (size - offset) // bytes_ - 1
        at = f"(i32.sub (i32.mul (i32.rem_u (call $rnd) (i32.const {most})) (i32.const {bytes_})) (i32.const {offset % bytes_ - bytes_ if offset % bytes_ else 0}))"
        at = at if r.random() < .9985 else f"(i32.const {r.choice([1, 2, size - offset, -4096 * bytes_ - offset % bytes_])})"
        return f"offset={offset}" if offset else "", f"(i64.extend_i32_u {at})" if wide else at
    def vector(d):
        k = r.random()
        if d <= 0 or k < .12: return r.choice([f"(local.get $v{some(0, 3)})"] * 3 + ["(i32x4.splat (call $edge))", "(i32x4.replace_lane %d (local.get $v0) (call $edge))" % some(0, 3)])
        if k < .4: return f"({r.choice(binary)} {vector(d - 1)} {vector(d - 1)})"
        if k < .5: o = r.choice(floatbinary); return clean(o, f"({o} {vector(d - 1)} {vector(d - 1)})")
        if k < .6: return f"({r.choice(unary)} {vector(d - 1)})"
        if k < .67: o = r.choice(floatunary); return clean(o, f"({o} {vector(d - 1)})")
        if k < .72: return f"({r.choice(shift)} {vector(d - 1)} {number_('i32', d - 1)})"
        if k < .75: return f"(i8x16.shuffle {' '.join(str(some(0, 31)) for _ in range(16))} {vector(d - 1)} {vector(d - 1)})"
        if k < .78: return f"(v128.bitselect {vector(d - 1)} {vector(d - 1)} {vector(d - 1)})"
        if k < .83: s = r.choice(list(LANES)); return f"({s}.replace_lane {some(0, LANES[s] - 1)} {vector(d - 1)} {number_(SCALAR[s], d - 1)})"
        if k < .86: s = r.choice(list(LANES)); return f"({s}.splat {number_(SCALAR[s], d - 1)})"
        if k < .92 or not proposals:
            m = some(0, len(memories) - 1)
            if r.random() < .3: n = r.choice([8, 16, 32, 64]); o, a, at = place(m, n // 8); return f"(v128.load{n}_lane $m{m} {o} {a} {some(0, 128 // n - 1)} {at} {vector(d - 1)})"
            n = r.choice(list(VLOADS)); o, a, at = place(m, VLOADS[n]); return f"({n} $m{m} {o} {a} {at})"
        k = r.choice("vut"); o = r.choice(relaxed[k])
        # A lane selects by one bit or by all: only where all bits of a lane are the same every engine does the same.
        if "laneselect" in o: s = o.split(".")[0]; return f"({o} {vector(d - 1)} {vector(d - 1)} ({s}.gt_s {vector(d - 1)} {vector(d - 1)}))"
        x = [vector(d - 1) for _ in range({"v": 2, "u": 1, "t": 3}[k])]
        # Where an engine may choose, the operands are such that every choice gives the same: the core rounds twice in madd and sums with 16 bits in dot, as the standard has it for engines that are to be predictable, wasmtime once and with 32.
        if "madd" in o: x = [f"({'f32x4.convert_i32x4_s' if o[1] == '3' else 'f64x2.convert_low_i32x4_s'} (i32x4.extend_low_i16x8_s (i16x8.extend_low_i8x16_s {y})))" for y in x]
        if "_dot_" in o: x[1] = f"(v128.and {x[1]} (i8x16.splat (i32.const 127)))"
        return clean(o, f"({o} {' '.join(x)})")
    def number_(t, d):
        k = r.random()
        if atomics and t[0] == "i" and d > 0 and r.random() < .3: return atomic(t, d)
        if d > 0 and k < .25:
            n = r.choice([x for x in LOADS if x.startswith(t)]); m = some(0, len(memories) - 1); o, a, at = place(m, LOADS[n])
            return f"(call ${t} ({n} $m{m} {o} {a} {at}))" if t[0] == "f" else f"({n} $m{m} {o} {a} {at})"
        if t == "i32":
            if d <= 0 or k < .4: return "(call $edge)"
            if k < .6: return f"({r.choice(tested)} {vector(d - 1)})"
            if k < .8: s = r.choice(["i8x16", "i16x8"]); return f"({s}.extract_lane_{r.choice('su')} {some(0, LANES[s] - 1)} {vector(d - 1)})"
            return f"(i32x4.extract_lane {some(0, 3)} {vector(d - 1)})"
        if t == "i64":
            if d > 0 and k < .5: return f"(i64x2.extract_lane {some(0, 1)} {vector(d - 1)})"
            if d > 0 and k < .7 or not proposals or d <= 0: return r.choice(["(i64.extend_i32_s (call $edge))", "(i64.or (i64.shl (i64.extend_i32_u (call $edge)) (i64.const 32)) (i64.extend_i32_u (call $edge)))", "(local.get $w)"])
            x = [number_("i64", d - 1) for _ in range(4)]
            if r.random() < .5: return f"({r.choice(['i64.add128', 'i64.sub128'])} {' '.join(x)}) (local.set $w)"
            return f"({r.choice(['i64.mul_wide_s', 'i64.mul_wide_u'])} {' '.join(x[:2])}) (local.set $w)"
        shape = "f32x4" if t == "f32" else "f64x2"
        if d > 0 and k < .7: return f"(call ${t} ({shape}.extract_lane {some(0, LANES[shape] - 1)} {vector(d - 1)}))"
        return f"(call $f32 (f32.reinterpret_i32 (call $edge)))" if t == "f32" else "(f64.convert_i32_s (call $edge))"
    def one():
        k = r.random()
        if k < .5: return f"(local.set $v{some(0, 3)} {vector(3)})"
        if k < .6: return f"(local.set $w {number_('i64', 3)})"
        if k < .66: return f"(call $note {number_('i32', 3)})"
        m = some(0, len(memories) - 1); wide, size, _ = memories[m]; c = "i64" if wide else "i32"
        if atomics and r.random() < .3:
            if r.random() < .1: return "(atomic.fence)"
            t = r.choice(["i32", "i64"]); part, bytes_ = r.choice(ATOMICS[t]); o, at = whole(m, bytes_); return f"({t}.atomic.store{part} $m{m} {o} {at} {number_(t, 2)})"
        if k < .8:
            if r.random() < .4: o, a, at = place(m, 16); return f"(v128.store $m{m} {o} {a} {at} {vector(2)})"
            if r.random() < .5: n = r.choice([8, 16, 32, 64]); o, a, at = place(m, n // 8); return f"(v128.store{n}_lane $m{m} {o} {a} {some(0, 128 // n - 1)} {at} {vector(2)})"
            n = r.choice(list(STORES)); o, a, at = place(m, STORES[n]); return f"({n} $m{m} {o} {a} {at} {number_(n[:3], 2)})"
        length = some(0, 39)
        if k < .87:
            m2 = some(0, len(memories) - 1); wide2, size2, _ = memories[m2]
            return f"(memory.copy $m{m} $m{m2} {at_(m, length)} {at_(m2, length)} ({'i64' if wide and wide2 else 'i32'}.const {length}))"
        if k < .91: return f"(memory.fill $m{m} {at_(m, length)} (call $edge) ({c}.const {length}))"
        if k < .95: n = some(0, 60); return f"(memory.init $m{m} $d {at_(m, 64 - n)} (i32.const {n}) (i32.const {some(0, 64 - n)}))"
        x = f"(memory.size $m{m})" if r.random() < .7 else f"(memory.grow $m{m} ({c}.const {some(0, 1) if '(pagesize' not in memories[m][2] else some(0, 40)}))"
        return f"(call $note {'(i32.wrap_i64 ' + x + ')' if wide else x})"
    def at_(m, length):
        x = f"(i32.rem_u (call $rnd) (i32.const {memories[m][1] - length + 1}))"
        return f"(i64.extend_i32_u {x})" if memories[m][0] else x
    for i in range(10):
        text = " ".join(one() for _ in range(some(6, 14)))
        out.append(f"""(func (export "f{i}") (param i32 i32) (result i32) (local $n i32) (local $w i64) (local $a0 i32) (local $a1 i64) (local $v0 v128) (local $v1 v128) (local $v2 v128) (local $v3 v128)
  (global.set $s (i32.xor (local.get 0) (i32.mul (local.get 1) (i32.const 7919)))) (global.set $acc (i32.const 0)) (local.set $v0 (i32x4.splat (call $rnd))) (local.set $v2 (i16x8.splat (call $edge)))
  (loop $l {text} (call $look (local.get $v{some(0, 3)})) (call $note (i32.wrap_i64 (local.get $w))) (br_if $l (i32.lt_u (local.tee $n (i32.add (local.get $n) (i32.const 1))) (i32.const 40)))) (call $look (local.get $v0)) (call $look (local.get $v1)) (call $look (local.get $v2)) (call $look (local.get $v3)) (global.get $acc))""")
    file = os.path.join(folder, f"loops{number}.wasm")
    p = subprocess.run(["wasm-tools", "parse", "-", "-o", file], input="\n".join(out) + ")", text=True, capture_output=True)
    if p.returncode: sys.exit(p.stderr[:600])
    return base64.b64encode(open(file, "rb").read()).decode()


with ThreadPoolExecutor(3) as pool:
    for line in pool.map(module, range(count)): print(line, "", ";".join(["ii:i"] * 10), sep="\t")
