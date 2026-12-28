//! Makes WebAssembly of runtime.wat, switching.wat and of the vectors, which this file writes: for each operation of SIMD a function with its number as the name. Of these a module gets those that it uses.
use std::fmt::Write;

fn main() {
    println!("cargo:rerun-if-changed=src/runtime.wat");
    println!("cargo:rerun-if-changed=src/switching.wat");
    println!("cargo:rerun-if-changed=build.rs");
    let to = std::path::PathBuf::from(std::env::var("OUT_DIR").unwrap());
    let mut wat = Wat(String::new());
    wat.all();
    let wat = format!("(module\n{})", wat.0);
    std::fs::write(to.join("vectors.wat"), &wat).unwrap();
    std::fs::write(to.join("vectors.wasm"), wat::parse_str(&wat).unwrap_or_else(|e| panic!("{e}"))).unwrap();
    for one in ["runtime", "switching"] { std::fs::write(to.join(format!("{one}.wasm")), wat::parse_file(format!("src/{one}.wat")).unwrap()).unwrap(); }
}

/// A vector is two numbers: a and b, c and d, e and f, the lower lanes first.
struct Wat(String);

fn i64(x: u64) -> String { format!("(i64.const {})", x as i64) }
fn get(x: &str) -> String { format!("(local.get ${x})") }
fn op(name: &str, x: &str, y: &str) -> String { format!("(i64.{name} {x} {y})") }
fn and(x: &str, y: &str) -> String { op("and", x, y) }
fn or(x: &str, y: &str) -> String { op("or", x, y) }
fn xor(x: &str, y: &str) -> String { op("xor", x, y) }
fn not(x: &str) -> String { xor(x, "(i64.const -1)") }
fn set(x: &str, to: &str) -> String { format!("(local.set ${x} {to})") }

/// The same number in each lane.
fn each(bits: u32, x: u64) -> u64 { (0..64 / bits).fold(0, |r, i| r | x << (i * bits)) }
fn ones(bits: u32) -> u64 { u64::MAX >> (64 - bits) }
fn high(bits: u32) -> u64 { each(bits, 1 << (bits - 1)) }

/// Lane i of a number, as 64 bits.
fn lane(x: &str, bits: u32, i: u32, signed: bool) -> String {
    let at = i * bits;
    if bits == 64 { return x.to_string() }
    if at + bits == 64 { return op(if signed { "shr_s" } else { "shr_u" }, x, &i64(at as u64)) }
    let moved = if at == 0 { x.to_string() } else { op("shr_u", x, &i64(at as u64)) };
    if signed { format!("(i64.extend{bits}_s {moved})") } else { and(&moved, &i64(ones(bits))) }
}
/// Lane i of a vector.
fn of(v: [&str; 2], bits: u32, i: u32, signed: bool) -> String { let n = 64 / bits; lane(&get(v[(i / n) as usize]), bits, i % n, signed) }
/// Half a vector of its lanes. clean: they have no bits above their own.
fn half(bits: u32, lanes: &[String], clean: bool) -> String {
    lanes.iter().enumerate().map(|(i, x)| {
        let last = i as u32 == 64 / bits - 1;
        let x = if clean || last { x.clone() } else { and(x, &i64(ones(bits))) };
        if i == 0 { x } else { op("shl", &x, &i64((i as u32 * bits) as u64)) }
    }).reduce(|a, b| or(&a, &b)).unwrap()
}

const A: [&str; 2] = ["a", "b"];
const C: [&str; 2] = ["c", "d"];
const E: [&str; 2] = ["e", "f"];

// Without a carry from lane to lane.
fn add(bits: u32, x: &str, y: &str) -> String {
    if bits == 64 { return op("add", x, y) }
    let h = i64(high(bits)); let l = i64(!high(bits));
    xor(&op("add", &and(x, &l), &and(y, &l)), &and(&xor(x, y), &h))
}
fn sub(bits: u32, x: &str, y: &str) -> String {
    if bits == 64 { return op("sub", x, y) }
    let h = i64(high(bits)); let l = i64(!high(bits));
    xor(&op("sub", &or(x, &h), &and(y, &l)), &and(&xor(x, &not(y)), &h))
}
/// All bits of a lane whose highest one is set in $u, which has no others.
fn spread(bits: u32) -> String { or(&op("sub", &get("u"), &op("shr_u", &get("u"), &i64(bits as u64 - 1))), &get("u")) }
/// Puts into $u the highest bit of each lane of $x that is 0.
fn zeros(bits: u32) -> String {
    let h = i64(high(bits)); let l = i64(!high(bits));
    set("u", &and(&not(&or(&op("add", &and(&get("x"), &l), &l), &get("x"))), &h))
}
/// The same where $x is below $y.
fn below(bits: u32, signed: bool) -> String {
    let h = i64(high(bits));
    let mut s = String::new();
    if signed { s += &set("x", &xor(&get("x"), &h)); s += &set("y", &xor(&get("y"), &h)) }
    s += &set("t", &sub(bits, &get("x"), &get("y")));
    s += &set("u", &and(&or(&and(&not(&get("x")), &get("y")), &and(&not(&xor(&get("x"), &get("y"))), &get("t"))), &h));
    s
}

impl Wat {
    fn function(&mut self, code: u32, p: &str, r: &str, body: &str) {
        let parameters: String = p.split(' ').filter(|x| !x.is_empty()).map(|x| { let (n, t) = x.split_once(':').unwrap_or((x, "i64")); format!("(param ${n} {t}) ") }).collect();
        writeln!(self.0, "(func (export \"{code}\") {parameters}(result {r}) (local $x i64) (local $y i64) (local $t i64) (local $u i64) (local $v i64) {body})").unwrap();
    }
    /// The same for both halves, whose numbers are in $x and $y.
    fn two(&mut self, code: u32, first: &str, r: &str) {
        let mut body = String::new();
        for i in 0..2 { body += &set("x", &get(A[i])); body += &set("y", &get(C[i])); body += first; body += r }
        self.function(code, "a b c d", "i64 i64", &body);
    }
    fn one(&mut self, code: u32, first: &str, r: &str) {
        let mut body = String::new();
        for x in A { body += &set("x", &get(x)); body += first; body += r }
        self.function(code, "a b", "i64 i64", &body);
    }
    /// Each lane by itself, f gives it.
    fn lanes(&mut self, code: u32, p: &str, bits: u32, clean: bool, f: impl Fn(u32) -> String) {
        let n = 64 / bits;
        let l: Vec<String> = (0..2 * n).map(f).collect();
        self.function(code, p, "i64 i64", &format!("{} {}", half(bits, &l[..n as usize], clean), half(bits, &l[n as usize..], clean)));
    }

    fn float(v: [&str; 2], bits: u32, i: u32) -> String {
        if bits == 64 { return format!("(f64.reinterpret_i64 {})", get(v[i as usize])) }
        let x = get(v[(i / 2) as usize]);
        format!("(f32.reinterpret_i32 (i32.wrap_i64 {}))", if i % 2 == 0 { x } else { op("shr_u", &x, "(i64.const 32)") })
    }
    fn back(bits: u32, x: &str) -> String { if bits == 64 { format!("(i64.reinterpret_f64 {x})") } else { format!("(i64.extend_i32_u (i32.reinterpret_f32 {x}))") } }

    fn all(&mut self) {
        // Swizzle and splats.
        let mut body = String::new();
        for h in 0..2 {
            for i in 0..8 {
                body += &set("t", &of(C, 8, h * 8 + i, false));
                body += &set("u", &format!("(select (select {0} {1} (i64.lt_u {2} (i64.const 8))) (i64.const 0) (i64.lt_u {2} (i64.const 16)))", get("a"), get("b"), get("t")));
                let byte = and(&op("shr_u", &get("u"), &op("shl", &get("t"), "(i64.const 3)")), "(i64.const 255)");
                body += &set("x", &if i == 0 { byte } else { or(&get("x"), &op("shl", &byte, &i64(i as u64 * 8))) });
            }
            body += &get("x");
        }
        self.function(14, "a b c d", "i64 i64", &body);
        for (code, bits) in [(15, 8), (16, 16), (17, 32)] {
            self.function(code, "n0:i32", "i64 i64", &format!("(local.tee $x (i64.mul (i64.and (i64.extend_i32_u (local.get $n0)) {}) {})) (local.get $x)", i64(ones(bits)), i64(each(bits, 1))));
        }
        self.function(18, "a", "i64 i64", "(local.get $a) (local.get $a)");
        self.function(19, "p0:f32", "i64 i64", "(local.tee $x (i64.mul (i64.extend_i32_u (i32.reinterpret_f32 (local.get $p0))) (i64.const 4294967297))) (local.get $x)");
        self.function(20, "r0:f64", "i64 i64", "(local.tee $x (i64.reinterpret_f64 (local.get $r0))) (local.get $x)");

        // Comparisons of whole numbers.
        for (from, bits) in [(35, 8), (45, 16), (55, 32)] {
            let equal = set("x", &xor(&get("x"), &get("y"))) + &zeros(bits);
            let swap = "(local.set $v (local.get $x)) (local.set $x (local.get $y)) (local.set $y (local.get $v))";
            self.two(from, &equal, &spread(bits));
            self.two(from + 1, &equal, &not(&spread(bits)));
            for u in 0..2 {
                let less = below(bits, u == 0);
                self.two(from + 2 + u, &less, &spread(bits));
                self.two(from + 4 + u, &format!("{swap} {less}"), &spread(bits));
                self.two(from + 6 + u, &format!("{swap} {less}"), &not(&spread(bits)));
                self.two(from + 8 + u, &less, &not(&spread(bits)));
            }
        }
        for (code, name) in [(214, "eq"), (215, "ne"), (216, "lt_s"), (217, "gt_s"), (218, "le_s"), (219, "ge_s")] {
            self.two(code, "", &format!("(i64.sub (i64.const 0) (i64.extend_i32_u (i64.{name} (local.get $x) (local.get $y))))"));
        }
        for (from, bits) in [(65, 32), (71, 64)] {
            for (k, name) in ["eq", "ne", "lt", "gt", "le", "ge"].iter().enumerate() {
                self.lanes(from + k as u32, "a b c d", bits, false, |i| format!("(i64.sub (i64.const 0) (i64.extend_i32_u (f{bits}.{name} {} {})))", Self::float(A, bits, i), Self::float(C, bits, i)));
            }
        }
        self.function(82, "a b c d e f", "i64 i64", "(i64.xor (i64.and (i64.xor (local.get $a) (local.get $c)) (local.get $e)) (local.get $c)) (i64.xor (i64.and (i64.xor (local.get $b) (local.get $d)) (local.get $f)) (local.get $d))");
        self.function(83, "a b", "i32", "(i64.ne (i64.or (local.get $a) (local.get $b)) (i64.const 0))");

        // Whole numbers of 8, 16, 32 and 64 bits.
        for (bits, abs, neg, all_true, bitmask) in [(8, 96, 97, 99, 100), (16, 128, 129, 131, 132), (32, 160, 161, 163, 164), (64, 192, 193, 195, 196)] {
            let sign = if bits == 64 { "(local.set $t (i64.shr_s (local.get $x) (i64.const 63)))".to_string() } else { set("u", &and(&get("x"), &i64(high(bits)))) + &set("t", &spread(bits)) };
            self.one(abs, &sign, &if bits == 64 { "(i64.sub (i64.xor (local.get $x) (local.get $t)) (local.get $t))".to_string() } else { op("add", &xor(&get("x"), &get("t")), &and(&get("t"), &i64(each(bits, 1)))) });
            self.one(neg, "", &sub(bits, "(i64.const 0)", &get("x")));
            if bits == 64 {
                self.function(all_true, "a b", "i32", "(i32.and (i64.ne (local.get $a) (i64.const 0)) (i64.ne (local.get $b) (i64.const 0)))");
                self.function(bitmask, "a b", "i32", "(i32.wrap_i64 (i64.or (i64.shr_u (local.get $a) (i64.const 63)) (i64.shl (i64.shr_u (local.get $b) (i64.const 63)) (i64.const 1))))");
            } else {
                let z = zeros(bits);
                self.function(all_true, "a b", "i32", &format!("{}{z}{}{}{z}(i64.eqz (i64.or (local.get $t) (local.get $u)))", set("x", &get("a")), set("t", &get("u")), set("x", &get("b"))));
                // The product brings the bits of the lanes side by side to the top.
                let n = 64 / bits;
                let factor = (0..n).fold(0u64, |r, i| r | 1 << (64 - n + i - (i * bits + bits - 1)));
                let bitsof = |x: &str| op("shr_u", &op("mul", &and(&get(x), &i64(high(bits))), &i64(factor)), &i64(64 - n as u64));
                self.function(bitmask, "a b", "i32", &format!("(i32.wrap_i64 {})", or(&bitsof("a"), &op("shl", &bitsof("b"), &i64(n as u64)))));
            }
        }
        self.one(98, "(local.set $x (i64.sub (local.get $x) (i64.and (i64.shr_u (local.get $x) (i64.const 1)) (i64.const 0x5555555555555555)))) (local.set $x (i64.add (i64.and (local.get $x) (i64.const 0x3333333333333333)) (i64.and (i64.shr_u (local.get $x) (i64.const 2)) (i64.const 0x3333333333333333))))", "(i64.and (i64.add (local.get $x) (i64.shr_u (local.get $x) (i64.const 4))) (i64.const 0x0f0f0f0f0f0f0f0f))");
        for (bits, shl, plus, minus) in [(8, 107, 110, 113), (16, 139, 142, 145), (32, 171, 174, 177), (64, 203, 206, 209)] {
            let by = format!("(local.set $t (i64.extend_i32_u (i32.and (local.get $by) (i32.const {}))))", bits - 1);
            let part = |f: &dyn Fn(&str) -> String| format!("{by} {} {}", f("a"), f("b"));
            // Those bits of each lane that stay when all move to the right.
            let low = op("mul", &op("shr_u", &i64(ones(bits)), &get("t")), &i64(each(bits, 1)));
            let left = |x: &str| if bits == 64 { op("shl", &get(x), &get("t")) } else { op("shl", &and(&get(x), &low), &get("t")) };
            let right = |x: &str| if bits == 64 { op("shr_u", &get(x), &get("t")) } else { and(&op("shr_u", &get(x), &get("t")), &low) };
            let signed = |x: &str| if bits == 64 { op("shr_s", &get(x), &get("t")) } else {
                format!("{} {}", set("u", &and(&get(x), &i64(high(bits)))), or(&right(x), &op("shl", &op("sub", &get("u"), &op("shr_u", &get("u"), &get("t"))), "(i64.const 1)")))
            };
            self.function(shl, "a b by:i32", "i64 i64", &part(&left));
            self.function(shl + 1, "a b by:i32", "i64 i64", &part(&signed));
            self.function(shl + 2, "a b by:i32", "i64 i64", &part(&right));
            self.two(plus, "", &add(bits, &get("x"), &get("y")));
            self.two(minus, "", &sub(bits, &get("x"), &get("y")));
        }
        for (bits, plus, minus, min, average) in [(8, 111, 114, 118, 123), (16, 143, 146, 150, 155), (32, 0, 0, 182, 0)] {
            let h = i64(high(bits));
            let choose = |x: &str, y: &str| format!("{} {}", set("v", &spread(bits)), or(&and(&get(x), &get("v")), &and(&get(y), &not(&get("v")))));
            for u in 0..2 {
                // $x and $y have another highest bit after a comparison with signs, and so have what is chosen.
                let less = below(bits, u == 0);
                let fix = |r: String| if u == 0 { format!("{r} {h} i64.xor") } else { r };
                self.two(min + u, &less, &fix(choose("x", "y")));
                self.two(min + 2 + u, &less, &fix(choose("y", "x")));
            }
            if bits == 32 { continue }
            let most = |over: &str| format!("{} {} {}", set("u", &and(over, &h)), set("v", &spread(bits)),
                or(&and(&get("t"), &not(&get("v"))), &and(&get("v"), &op("add", &op("shr_u", &and(&get("x"), &h), &i64(bits as u64 - 1)), &i64(!high(bits))))));
            self.two(plus, &set("t", &add(bits, &get("x"), &get("y"))), &most(&and(&xor(&get("x"), &get("t")), &xor(&get("y"), &get("t")))));
            self.two(minus, &set("t", &sub(bits, &get("x"), &get("y"))), &most(&and(&xor(&get("x"), &get("y")), &xor(&get("x"), &get("t")))));
            let carry = set("t", &add(bits, &get("x"), &get("y"))) + &set("u", &and(&or(&and(&get("x"), &get("y")), &and(&or(&get("x"), &get("y")), &not(&get("t")))), &h));
            self.two(plus + 1, &carry, &or(&get("t"), &spread(bits)));
            self.two(minus + 1, &below(bits, false), &and(&get("t"), &not(&spread(bits))));
            self.two(average, "", &op("sub", &or(&get("x"), &get("y")), &op("shr_u", &and(&xor(&get("x"), &get("y")), &i64(each(bits, ones(bits) - 1))), "(i64.const 1)")));
        }
        self.lanes(149, "a b c d", 16, false, |i| op("mul", &of(A, 16, i, false), &of(C, 16, i, false)));
        self.lanes(181, "a b c d", 32, false, |i| if i % 2 == 0 { op("mul", &get(A[i as usize / 2]), &get(C[i as usize / 2])) } else { op("mul", &of(A, 32, i, false), &of(C, 32, i, false)) });
        self.two(213, "", "(i64.mul (local.get $x) (local.get $y))");
        let clamp = |x: String, from: i64, to: i64| format!("(call $clamp {x} (i64.const {from}) (i64.const {to}))");
        writeln!(self.0, "(func $clamp (param $x i64) (param $from i64) (param $to i64) (result i64) (local.set $x (select (local.get $from) (local.get $x) (i64.lt_s (local.get $x) (local.get $from)))) (select (local.get $to) (local.get $x) (i64.gt_s (local.get $x) (local.get $to))))").unwrap();
        for (code, bits) in [(101, 8), (133, 16)] {
            let n = 64 / bits;
            for u in 0..2 {
                let (from, to) = if u == 0 { (-(1i64 << (bits - 1)), (1i64 << (bits - 1)) - 1) } else { (0, (1i64 << bits) - 1) };
                self.lanes(code + u, "a b c d", bits, false, |i| clamp(of(if i < n { A } else { C }, bits * 2, i % n, true), from, to));
            }
        }
        self.lanes(130, "a b c d", 16, false, |i| format!("(call $q15 {} {})", of(A, 16, i, true), of(C, 16, i, true)));
        writeln!(self.0, "(func $q15 (param $x i64) (param $y i64) (result i64) (local.set $x (i64.shr_s (i64.add (i64.mul (local.get $x) (local.get $y)) (i64.const 0x4000)) (i64.const 15))) (select (i64.const 32767) (local.get $x) (i64.gt_s (local.get $x) (i64.const 32767))))").unwrap();
        // Wider lanes of narrow ones.
        for (bits, extend, extmul, pairs) in [(16, 135, 156, 124), (32, 167, 188, 126), (64, 199, 220, 0)] {
            let n = 128 / bits;
            for k in 0..4u32 {
                let (up, signed) = (k % 2 * n, k < 2);
                self.lanes(extend + k, "a b", bits, !signed, |i| of(A, bits / 2, up + i, signed));
                self.lanes(extmul + k, "a b c d", bits, !signed, |i| op("mul", &of(A, bits / 2, up + i, signed), &of(C, bits / 2, up + i, signed)));
            }
            if pairs > 0 { for u in 0..2 { self.lanes(pairs + u, "a b", bits, u == 1, |i| op("add", &of(A, bits / 2, 2 * i, u == 0), &of(A, bits / 2, 2 * i + 1, u == 0))) } }
        }
        self.lanes(186, "a b c d", 32, false, |i| op("add", &op("mul", &of(A, 16, 2 * i, true), &of(C, 16, 2 * i, true)), &op("mul", &of(A, 16, 2 * i + 1, true), &of(C, 16, 2 * i + 1, true))));

        // Fractions.
        for (bits, list) in [(32, [103, 104, 105, 106, 227]), (64, [116, 117, 122, 148, 239])] {
            for (code, name) in list.into_iter().zip(["ceil", "floor", "trunc", "nearest", "sqrt"]) { self.lanes(code, "a b", bits, true, |i| Self::back(bits, &format!("(f{bits}.{name} {})", Self::float(A, bits, i)))) }
            let from = if bits == 32 { 224 } else { 236 };
            self.one(from, "", &and(&get("x"), &i64(!high(bits))));
            self.one(from + 1, "", &xor(&get("x"), &i64(high(bits))));
            for (k, name) in ["add", "sub", "mul", "div", "min", "max"].iter().enumerate() { self.lanes(from + 4 + k as u32, "a b c d", bits, true, |i| Self::back(bits, &format!("(f{bits}.{name} {} {})", Self::float(A, bits, i), Self::float(C, bits, i)))) }
            for k in 0..2 { self.lanes(from + 10 + k, "a b c d", bits, true, |i| {
                let (x, y) = (Self::float(A, bits, i), Self::float(C, bits, i));
                format!("(select {} {} (f{bits}.lt {} {}))", of(C, bits, i, false), of(A, bits, i, false), if k == 0 { &y } else { &x }, if k == 0 { &x } else { &y })
            }) }
        }
        for u in 0..2 {
            let s = ["s", "u"][u as usize];
            self.lanes(248 + u, "a b", 32, true, |i| format!("(i64.extend_i32_u (i32.trunc_sat_f32_{s} {}))", Self::float(A, 32, i)));
            self.lanes(250 + u, "a b", 32, true, |i| Self::back(32, &format!("(f32.convert_i32_{s} (i32.wrap_i64 {}))", of(A, 32, i, false))));
            self.lanes(252 + u, "a b", 32, true, |i| if i > 1 { "(i64.const 0)".to_string() } else { format!("(i64.extend_i32_u (i32.trunc_sat_f64_{s} {}))", Self::float(A, 64, i)) });
            self.lanes(254 + u, "a b", 64, true, |i| Self::back(64, &format!("(f64.convert_i32_{s} (i32.wrap_i64 {}))", of(A, 32, i, false))));
        }
        self.lanes(94, "a b", 32, true, |i| if i > 1 { "(i64.const 0)".to_string() } else { Self::back(32, &format!("(f32.demote_f64 {})", Self::float(A, 64, i))) });
        self.lanes(95, "a b", 64, true, |i| Self::back(64, &format!("(f64.promote_f32 {})", Self::float(A, 32, i))));

        // The six relaxed operations that are like no other one, as the core has them: it rounds twice.
        for (bits, codes) in [(32, [162, 165]), (64, [166, 175])] {
            for (k, code) in codes.into_iter().enumerate() {
                self.lanes(code, "a b c d e f", bits, true, |i| {
                    let m = format!("(f{bits}.mul {} {})", Self::float(A, bits, i), Self::float(C, bits, i));
                    Self::back(bits, &format!("(f{bits}.add {} {})", if k == 0 { m } else { format!("(f{bits}.neg {m})") }, Self::float(E, bits, i)))
                });
            }
        }
        // Whether n bytes from a place on are in a memory, and wide arithmetic.
        writeln!(self.0, "(func (export \"part\") (param $at i64) (param $n i64) (param $limit i64) (if (i64.gt_u (local.get $n) (local.get $limit)) (then (unreachable))) (if (i64.gt_u (local.get $at) (i64.sub (local.get $limit) (local.get $n))) (then (unreachable))))
(func (export \"add128\") (param $a i64) (param $b i64) (param $c i64) (param $d i64) (result i64 i64) (local.tee $c (i64.add (local.get $a) (local.get $c))) (i64.add (i64.add (local.get $b) (local.get $d)) (i64.extend_i32_u (i64.lt_u (local.get $c) (local.get $a)))))
(func (export \"sub128\") (param $a i64) (param $b i64) (param $c i64) (param $d i64) (result i64 i64) (i64.sub (local.get $a) (local.get $c)) (i64.sub (i64.sub (local.get $b) (local.get $d)) (i64.extend_i32_u (i64.lt_u (local.get $a) (local.get $c)))))
(func $wide (export \"mul_wide_u\") (param $a i64) (param $b i64) (result i64 i64) (local $x i64) (local $y i64) (local $m i64) (local $n i64)
  (local.set $x (i64.and (local.get $a) (i64.const 0xffffffff))) (local.set $y (i64.and (local.get $b) (i64.const 0xffffffff)))
  (local.set $m (i64.add (i64.mul (i64.shr_u (local.get $a) (i64.const 32)) (local.get $y)) (i64.shr_u (i64.mul (local.get $x) (local.get $y)) (i64.const 32))))
  (local.set $n (i64.add (i64.mul (local.get $x) (i64.shr_u (local.get $b) (i64.const 32))) (i64.and (local.get $m) (i64.const 0xffffffff))))
  (i64.mul (local.get $a) (local.get $b))
  (i64.add (i64.add (i64.mul (i64.shr_u (local.get $a) (i64.const 32)) (i64.shr_u (local.get $b) (i64.const 32))) (i64.shr_u (local.get $m) (i64.const 32))) (i64.shr_u (local.get $n) (i64.const 32))))
(func (export \"mul_wide_s\") (param $a i64) (param $b i64) (result i64 i64) (local $h i64)
  (call $wide (local.get $a) (local.get $b)) (local.set $h)
  (i64.sub (i64.sub (local.get $h) (i64.and (i64.shr_s (local.get $a) (i64.const 63)) (local.get $b))) (i64.and (i64.shr_s (local.get $b) (i64.const 63)) (local.get $a))))").unwrap();
        let two = |i: u32| op("add", &op("mul", &of(A, 8, i, true), &of(C, 8, i, true)), &op("mul", &of(A, 8, i + 1, true), &of(C, 8, i + 1, true)));
        self.lanes(176, "a b c d", 16, false, |i| two(2 * i));
        self.lanes(178, "a b c d e f", 32, false, |i| op("add", &of(E, 32, i, false), &op("add", &format!("(i64.extend16_s {})", two(4 * i)), &format!("(i64.extend16_s {})", two(4 * i + 2)))));
    }
}
