// make.js SEED COUNT PARTS: makes random WebAssembly modules, runs them in V8 and prints the modules with what V8 did, for Program.cs. The same SEED gives the same modules.
// PARTS: some of "simd tail exceptions memories atomics many", or nothing. memories: three of them, the last one with addresses of 64 bits. atomics: instructions of the proposal for threads, and shared memories. many: most functions have some 4,000 variables more than they use, so that the core cannot name all registers with 12 bits. And one of these for another kind of test:
//   where: beside any of these: a trap also says which functions it ended, and where each was.
//   alone: beside any of these: the two modules have nothing to do with each other, and export only what a browser below C# can give: numbers. test/Browser uses them.
//   operations: each plain operation with all pairs of edge values, each vector operation with COUNT vectors, each memory operation at the ends of the memory.
//   damage: COUNT modules with random damage, and whether V8 takes them.
//
// Two modules in a row belong together: the second one imports functions, globals and a table of the first one, and puts its own functions into that table.
//
// The code is made the way the core reads it: an instruction takes what lies on the operand stack or gets new operands, blocks take and leave several values, and code follows after jumps.
// Every operation that the core has can come up. V8 may choose the bits of a NaN, so a float becomes the plain NaN before its bits show: in memory, as whole numbers, in a vector.
// Loops and calls end because each takes one from the global "fuel".
"use strict";
const fs = require("fs");
let state = Number(process.argv[2]) || 1;
const COUNT = Number(process.argv[3]) || 10, PARTS = (process.argv[4] || "").split(/[ ,]+/);
const WHERE = PARTS.includes("where"); if (WHERE) Error.stackTraceLimit = Infinity;
const SIMD = PARTS.includes("simd"), TAIL = PARTS.includes("tail"), EXCEPTIONS = PARTS.includes("exceptions"), MEMORIES = PARTS.includes("memories"), ATOMICS = PARTS.includes("atomics"), MANY = PARTS.includes("many"), ALONE = PARTS.includes("alone");

function random() { // mulberry32
	state = (state + 0x6D2B79F5) | 0;
	let t = Math.imul(state ^ (state >>> 15), 1 | state);
	t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
	return (t ^ (t >>> 14)) >>> 0;
}
const below = n => random() % n, chance = percent => below(100) < percent, pick = a => a[below(a.length)];

const I32 = 0x7F, I64 = 0x7E, F32 = 0x7D, F64 = 0x7C, V = 0x7B, FUNC = 0x70, EXTERN = 0x6F, EXN = 0x69;
const NUMBERS = [I32, I64, F32, F64];
const someType = () => chance(40) ? I32 : SIMD && chance(20) ? V : chance(5) ? FUNC : pick(NUMBERS);

// ---- values
const buffer = new DataView(new ArrayBuffer(8));
const f32bits = x => { buffer.setFloat32(0, x); return buffer.getInt32(0); }, f64bits = x => { buffer.setFloat64(0, x); return buffer.getBigInt64(0); };
const f32of = x => { buffer.setInt32(0, x); return buffer.getFloat32(0); }, f64of = x => { buffer.setBigInt64(0, x); return buffer.getFloat64(0); };
const INTS = [0, 1, -1, 2, -2, 3, 7, 8, 15, 16, 31, 32, 33, 63, 64, 65, 127, 128, 255, 256, 32767, 32768, 65535, 65536, 0x7FFFFFFF, -0x80000000, -0x7FFFFFFF, 0x55555555, 0x12345678];
const LONGS = [...INTS.map(BigInt), 0xFFFFFFFFn, 0x100000000n, 0x7FFFFFFFFFFFFFFFn, -0x8000000000000000n, -0x7FFFFFFFFFFFFFFFn, 0x0123456789ABCDEFn, 0x20000000000001n, 0x7FFFFFBFFFFFFFFFn, -0x7FFFFF7FFFFFFFFFn, -0x7FFFFFFFFFFFFBFFn];
const FLOATS = [0, -0, 0.5, -0.5, 1, -1, 1.5, 2.5, -1.5, -2.5, 3.5, 0.1, 1e-45, -1e-45, 1.1754943508222875e-38, 3.4028234663852886e38, -3.4028234663852886e38, 5e-324, 1.7976931348623157e308, -1.7976931348623157e308,
	2147483647, 2147483648, -2147483648, -2147483649, 2147483520, 4294967295, 4294967296, 4294967040, 9223372036854775807, 9223371487098961920, -9223372036854775808, 18446744073709551615, 18446742974197923840, 127.5, 128, 255.5, 65535.5,
	8388607.5, 8388608.5, 4503599627370495.5, 1e10, -1e10, 1e30, NaN, Infinity, -Infinity, -0.9999999, 0.99999999, 2147483647.5, -2147483648.5];
const int = () => chance(70) ? pick(INTS) + (chance(10) ? below(5) - 2 : 0) | 0 : random() | 0;
const long = () => chance(70) ? pick(LONGS) : BigInt.asIntN(64, BigInt(random()) << 32n | BigInt(random()));
const float = () => chance(75) ? pick(FLOATS) : chance(50) ? (random() / 65536 - 32768) : f64of(long());
const plainNaN = x => x !== x ? NaN : x;

// ---- encoding
function u(n) { const r = []; n = BigInt(n); do { let b = Number(n & 127n); n >>= 7n; if (n) b |= 128; r.push(b); } while (n); return r; }
function s(n) { const r = []; n = BigInt(n); for (;;) { const b = Number(n & 127n); n >>= 7n; if (n === 0n && !(b & 64) || n === -1n && b & 64) { r.push(b); return r; } r.push(b | 128); } }
const text = t => { const b = [...Buffer.from(t)]; return [...u(b.length), ...b]; };
const vec = a => [...u(a.length), ...a.flat()];
const section = (id, body) => [id, ...u(body.length), ...body];
const bytes32 = x => { buffer.setInt32(0, x, true); return [0, 1, 2, 3].map(i => buffer.getUint8(i)); }, bytes64 = x => { buffer.setBigInt64(0, x, true); return [0, 1, 2, 3, 4, 5, 6, 7].map(i => buffer.getUint8(i)); };

// ---- operations: [bytes, takes, gives, what]
const PLAIN = [];
{
	const put = (first, count, takes, gives) => { for (let i = 0; i < count; i++) PLAIN.push([[first + i], takes, [gives], ""]); };
	put(0x45, 1, [I32], I32); put(0x46, 10, [I32, I32], I32); put(0x50, 1, [I64], I32); put(0x51, 10, [I64, I64], I32); put(0x5B, 6, [F32, F32], I32); put(0x61, 6, [F64, F64], I32);
	put(0x67, 3, [I32], I32); put(0x6A, 15, [I32, I32], I32); put(0x79, 3, [I64], I64); put(0x7C, 15, [I64, I64], I64);
	put(0x8B, 7, [F32], F32); put(0x92, 6, [F32, F32], F32); put(0x99, 7, [F64], F64); put(0xA0, 6, [F64, F64], F64);
	const conversions = [[I32, I64], [I32, F32], [I32, F32], [I32, F64], [I32, F64], [I64, I32], [I64, I32], [I64, F32], [I64, F32], [I64, F64], [I64, F64], [F32, I32], [F32, I32], [F32, I64], [F32, I64], [F32, F64],
		[F64, I32], [F64, I32], [F64, I64], [F64, I64], [F64, F32]];
	conversions.forEach(([gives, takes], i) => put(0xA7 + i, 1, [takes], gives));
	put(0xC0, 2, [I32], I32); put(0xC2, 3, [I64], I64);
	put(0xBE, 1, [I32], F32); put(0xBF, 1, [I64], F64);
	PLAIN.push([[0x98], [F32, F32], [F32], "nan"], [[0xA6], [F64, F64], [F64], "nan"], [[0xBC], [F32], [I32], "nan"], [[0xBD], [F64], [I64], "nan"]);
	[[I32, F32], [I32, F32], [I32, F64], [I32, F64], [I64, F32], [I64, F32], [I64, F64], [I64, F64]].forEach(([gives, takes], i) => PLAIN.push([[0xFC, i], [takes], [gives], ""]));
}
const MEMORY = [];
[[I32, 2], [I64, 3], [F32, 2], [F64, 3], [I32, 0], [I32, 0], [I32, 1], [I32, 1], [I64, 0], [I64, 0], [I64, 1], [I64, 1], [I64, 2], [I64, 2]].forEach(([t, log], i) => MEMORY.push([[0x28 + i], [], [t], log]));
[[I32, 2], [I64, 3], [F32, 2], [F64, 3], [I32, 0], [I32, 1], [I64, 0], [I64, 1], [I64, 2]].forEach(([t, log], i) => MEMORY.push([[0x36 + i], [t], [], log]));
// Atomic ones have true at the end, and are those of the seven forms: load, store, six that change, compare and exchange; then notify and wait, which here never has to wait.
const ATOMIC = [];
if (ATOMICS) {
	const forms = [[I32, 2], [I64, 3], [I32, 0], [I32, 1], [I64, 0], [I64, 1], [I64, 2]];
	for (let kind = 0; kind < 9; kind++) forms.forEach(([t, log], i) => ATOMIC.push([[0xFE, 0x10 + kind * 7 + i], kind === 0 ? [] : kind === 8 ? [t, t] : [t], kind === 1 ? [] : [t], log, 0, true]));
	ATOMIC.push([[0xFE, 0], [I32], [I32], 2, 0, true], [[0xFE, 1], [I32, "0"], [I32], 2, 0, true], [[0xFE, 2], [I64, "0"], [I32], 3, 0, true]);
}
const VECTORS = [];
if (SIMD) {
	const op = n => [0xFD, ...u(n)], add = (from, to, takes, gives, what) => { for (let n = from; n <= to; n++) VECTORS.push([op(n), takes, [gives], what || ""]); };
	[4, 3, 3, 3, 3, 3, 3, 0, 1, 2, 3].forEach((log, n) => MEMORY.push([op(n), [], [V], log])); MEMORY.push([op(11), [V], [], 4]);
	for (let k = 0; k < 4; k++) { MEMORY.push([op(84 + k), [V], [V], k, 16 >> k]); MEMORY.push([op(88 + k), [V], [], k, 16 >> k]); }
	MEMORY.push([op(92), [], [V], 2], [op(93), [], [V], 3]);
	VECTORS.push([op(13), [V, V], [V], "shuffle"], [op(14), [V, V], [V], ""]);
	add(15, 17, [I32], V); add(18, 18, [I64], V); add(19, 19, [F32], V, "nan"); add(20, 20, [F64], V, "nan");
	[[I32, 16], [I32, 16], 0, [I32, 8], [I32, 8], 0, [I32, 4], 0, [I64, 2], 0, [F32, 4], 0, [F64, 2]].forEach((x, i) => { if (x) VECTORS.push([op(21 + i), [V], [x[0]], "lane", x[1]]); });
	[[23, I32, 16], [26, I32, 8], [28, I32, 4], [30, I64, 2], [32, F32, 4], [34, F64, 2]].forEach(([n, t, count]) => VECTORS.push([op(n), [V, t], [V], "lane nan", count]));
	add(35, 76, [V, V], V); add(77, 77, [V], V); add(78, 81, [V, V], V); add(82, 82, [V, V, V], V); add(83, 83, [V], I32);
	add(94, 94, [V], V, "f32"); add(95, 95, [V], V, "f64"); add(96, 98, [V], V); add(99, 100, [V], I32); add(101, 102, [V, V], V); add(103, 106, [V], V, "f32"); add(107, 109, [V, I32], V); add(110, 115, [V, V], V);
	add(116, 117, [V], V, "f64"); add(118, 121, [V, V], V); add(122, 122, [V], V, "f64"); add(123, 123, [V, V], V); add(124, 129, [V], V); add(130, 130, [V, V], V); add(131, 132, [V], I32); add(133, 134, [V, V], V);
	add(135, 138, [V], V); add(139, 141, [V, I32], V); add(142, 147, [V, V], V); add(148, 148, [V], V, "f64"); add(149, 153, [V, V], V); add(155, 159, [V, V], V);
	add(160, 161, [V], V); add(163, 164, [V], I32); add(167, 170, [V], V); add(171, 173, [V, I32], V); add(174, 174, [V, V], V); add(177, 177, [V, V], V); add(181, 186, [V, V], V); add(188, 191, [V, V], V);
	add(192, 193, [V], V); add(195, 196, [V], I32); add(199, 202, [V], V); add(203, 205, [V, I32], V); add(206, 206, [V, V], V); add(209, 209, [V, V], V); add(213, 223, [V, V], V);
	add(224, 225, [V], V, "f32"); add(227, 227, [V], V, "f32"); add(228, 235, [V, V], V, "f32"); add(236, 237, [V], V, "f64"); add(239, 239, [V], V, "f64"); add(240, 247, [V, V], V, "f64");
	add(248, 249, [V], V); add(250, 251, [V], V, "f32"); add(252, 253, [V], V); add(254, 255, [V], V, "f64");
}

// ---- modules
let types, functions, globals, imported;
const typeAt = (takes, gives) => { let i = types.findIndex(t => t.join("|") === takes + "|" + gives); if (i < 0) { i = types.length; types.push([takes, gives]); } return i; };
const someTypes = n => Array.from({ length: below(n + 1) }, someType);
const PAGES = 1, MEMORY_MASK = 0xFFFF, FUEL = 0, TABLE = 12;
const GLOBAL_TYPES = [I32, I32, I64, F32, F64, FUNC];

function constant(t) {
	if (t === I32) return [0x41, ...s(int())];
	if (t === I64) return [0x42, ...s(long())];
	if (t === F32) return [0x43, ...bytes32(f32bits(plainNaN(Math.fround(float()))))];
	if (t === F64) return [0x44, ...bytes64(f64bits(plainNaN(float())))];
	if (t === V) return [0xFD, 12, ...(chance(50) ? [...bytes64(long()), ...bytes64(long())] : chance(50) ? [0, 1].flatMap(() => bytes64(f64bits(plainNaN(float())))) : [0, 1, 2, 3].flatMap(() => bytes32(f32bits(plainNaN(Math.fround(float()))))))];
	if (t === EXN) return [0xD0, EXN];
	return chance(70) && functions.length ? [0xD2, ...u(below(functions.length))] : [0xD0, t];
}

class Body {
	constructor(index) {
		const [takes, gives] = types[functions[index].type];
		this.index = index;
		this.scratch = {};
		this.locals = [...takes];
		// So many unused ones come behind the parameters. The edge of the window lies in the variables, or in the operands behind them.
		this.takes = takes.length;
		this.unused = MANY && chance(40) ? 4040 + below(60) : 0;
		for (let i = 2 + below(6); i > 0; i--) this.locals.push(someType());
		if (EXCEPTIONS && chance(50)) this.locals.push(EXN);
		for (const t of [I32, F32, F64, ...(SIMD ? [V] : [])]) { this.scratch[t] = this.locals.length; this.locals.push(t); }
		this.usable = this.locals.length - Object.keys(this.scratch).length;
		this.code = [];
		this.stack = [];
		this.labels = [{ types: gives, dead: false }];
		this.budget = 10 + below(80);
		this.takeFuel();
		this.fill(0);
		this.finish(gives, 0);
		this.code.push(0x0B);
		const groups = [...(this.unused ? [[...u(this.unused), I32]] : []), ...this.locals.slice(takes.length).map(t => [1, t])];
		const body = [...vec(groups), ...this.code];
		this.bytes = [...u(body.length), ...body];
	}
	local(i) { return u(i < this.takes ? i : i + this.unused); }
	put(...b) { for (const x of b) if (Array.isArray(x)) for (const y of x) this.code.push(y); else this.code.push(x); }
	// The stack of V8 has room for some 30 functions with 4,000 variables.
	takeFuel() { this.put(0x23, FUEL, 0x41, MANY ? 7 : 1, 0x6B, 0x24, FUEL, 0x23, FUEL, 0x41, 0, 0x48, 0x04, 0x40, 0x00, 0x0B); }

	// One new operand.
	value(t) {
		const same = []; for (let i = 0; i < this.usable; i++) if (this.locals[i] === t) same.push(i);
		// What compilers write: a variable or a global plus a constant, the place in an array, a global that counts.
		if (t === I32 && same.length && chance(12)) {
			const wide = () => s(chance(70) ? below(300) - 100 : int()), one = () => chance(75) ? [0x20, ...this.local(pick(same))] : [0x23, FUEL];
			const shifted = [...one(), 0x41, ...s(chance(80) ? below(5) : int()), 0x74], parts = [shifted, one()]; if (chance(50)) parts.reverse();
			const g = []; for (let i = 1; i < globals.length; i++) if (globals[i] === I32) g.push(i);
			if (g.length && chance(30)) { const to = pick(g), from = chance(60) ? to : pick(g); this.put(0x23, u(from), 0x41, wide(), 0x6A, 0x24, u(to)); }
			this.put(...chance(50) ? [...parts, 0x6A] : [one(), 0x41, wide(), 0x6A]);
			this.stack.push(t); return;
		}
		// The variable that got a value last, as programs do.
		if (this.recent !== undefined && this.locals[this.recent] === t && chance(25)) { this.put(0x20, this.local(this.recent)); this.stack.push(t); return; }
		const globalsOf = []; for (let i = 1; i < globals.length; i++) if (globals[i] === t) globalsOf.push(i);
		if (same.length && chance(65)) this.put(0x20, this.local(pick(same)));
		else if (globalsOf.length && chance(30)) this.put(0x23, u(pick(globalsOf)));
		else this.put(constant(t));
		this.stack.push(t);
	}
	// These types on top of the stack: what is there when it fits, or new ones.
	need(wanted, base) {
		const n = this.stack.length - wanted.length;
		if (wanted.length === 0) return;
		if (n >= base && wanted.every((t, i) => this.stack[n + i] === t) && chance(80)) return;
		if (this.stack.length > base && this.stack[this.stack.length - 1] === wanted[0] && chance(80)) { for (const t of wanted.slice(1)) this.value(t); return; }
		for (const t of wanted) this.value(t);
	}
	pop(n) { this.stack.length -= n; }
	// Half of the conditions are what programs have there: a comparison of a variable with another one or a constant, which often got its value just before.
	condition(base) {
		const same = []; for (let i = 0; i < this.usable; i++) if (this.locals[i] === I32) same.push(i);
		if (!same.length || chance(50)) return this.need([I32], base);
		const one = () => { const i = pick(same); if (chance(25)) { this.put(constant(I32), 0x21, this.local(i)); this.recent = i; } return i; };
		const a = one(), b = one(), last = this.locals[this.recent] === I32 ? this.recent : a, constantly = chance(35);
		if (chance(15)) this.put(0x20, this.local(a), 0x41, s(pick([1, -1, 4, 100])), 0x6A, 0x21, this.local(this.recent = a));
		const operands = [[0x20, ...this.local(chance(60) ? last : a)], constantly ? constant(I32) : [0x20, ...this.local(b)]]; if (chance(50)) operands.reverse();
		this.put(...operands, chance(15) ? [0x1A, 0x45] : 0x46 + below(10));
		this.stack.push(I32);
	}
	// Makes the topmost operand the plain NaN if it is one.
	plain(t) {
		if (t !== F32 && t !== F64) return;
		const x = this.local(this.scratch[t]);
		this.put(0x22, x, t === F32 ? [0x43, 0, 0, 0xC0, 0x7F] : [0x44, 0, 0, 0, 0, 0, 0, 0xF8, 0x7F], 0x20, x, 0x20, x, t === F32 ? 0x5B : 0x61, 0x1B);
	}
	plainLanes(t) {
		const x = this.local(this.scratch[V]), one = t === "f32" ? [0, 0, 0xC0, 0x7F] : [0, 0, 0, 0, 0, 0, 0xF8, 0x7F];
		this.put(0x22, x, 0xFD, 12, ...Array(16 / one.length).fill(one), 0x20, x, 0x20, x, 0xFD, t === "f32" ? 65 : 71, 0xFD, 82);
	}
	// Mixes the topmost operand into a global, so that a wrong one shows at the end.
	sink(t) {
		if (t === F32 || t === F64) { this.plain(t); this.put(t === F32 ? 0xBC : 0xBD); }
		if (t === FUNC || t === EXN) this.put(0xD1);
		if (t === V) {
			const x = this.local(this.scratch[V]);
			this.put(0x22, x, 0xFD, 29, 0, 0x42, 13, 0x89, 0x20, x, 0xFD, 29, 1, 0x7C);
		}
		if (t === I64 || t === F64 || t === V) this.put(0x23, 3, 0x42, 5, 0x89, 0x85, 0x24, 3); else this.put(0x23, 1, 0x41, 5, 0x77, 0x73, 0x24, 1);
	}
	// The stack above base becomes these types.
	finish(wanted, base) {
		const n = this.stack.length - wanted.length;
		if (n >= base && wanted.every((t, i) => this.stack[n + i] === t) && n === base) return;
		while (this.stack.length > base) { if (chance(92)) this.sink(this.stack[this.stack.length - 1]); else this.put(0x1A); this.pop(1); }
		for (const t of wanted) this.value(t);
	}
	plainOperation([code, takes, gives, what, lanes], base) {
		this.need(takes, base);
		if (what === "nan" || what === "lane nan") this.plain(takes[takes.length - 1]);
		this.put(code);
		if (what === "shuffle") this.put(Array.from({ length: 16 }, () => below(32)));
		if (what.startsWith("lane")) this.put(below(lanes));
		this.pop(takes.length); this.stack.push(...gives);
		if (what === "f32" || what === "f64") this.plainLanes(what);
	}
	// Which memory: mostly the first one.
	memory() { return MEMORIES && chance(50) ? 1 + below(2) : 0; }
	address(base, memory = 0) {
		this.need([memory === 2 ? I64 : I32], base);
		if (memory === 2) { if (chance(97)) this.put(0x42, s(MEMORY_MASK), 0x83); else if (chance(50)) this.put(0x42, s(65536 - 20 + below(24)), 0x84); return; }
		if (chance(97)) this.put(0x41, s(MEMORY_MASK), 0x71);
		else if (chance(50)) this.put(0x41, s(65536 - 20 + below(24)), 0x72);
	}
	atomicOperation([code, takes, gives, log], base) {
		if (chance(5)) return this.put(0xFE, 3, 0);
		const memory = this.memory(), size = 1 << log;
		this.address(base, memory);
		if (chance(97)) this.put(memory === 2 ? [0x42, s(-size), 0x83] : [0x41, s(-size), 0x71]);
		// What a compare expects is there now and then: mostly there is 0.
		takes.forEach((t, i) => { if (t === "0") this.put(0x42, 0); else if (takes.length === 2 && i === 0 && chance(50)) this.put(t === I32 ? 0x41 : 0x42, 0); else { this.value(t); this.pop(1); } });
		this.put(code, log + (memory ? 64 : 0), memory || [], u(chance(97) ? ((chance(90) ? below(20) : chance(80) ? below(65536) : random()) & -size) >>> 0 : below(20)));
		this.pop(1); this.stack.push(...gives);
	}
	memoryOperation([code, takes, gives, log, lanes], base) {
		if (ATOMICS && chance(60)) return this.atomicOperation(pick(ATOMIC), base);
		const memory = this.memory();
		this.address(base, memory);
		for (const t of takes) { this.value(t); if (gives.length === 0) this.plain(t); }
		this.put(code, below(log + 1) + (memory ? 64 : 0), memory || [], u(chance(90) ? below(20) : chance(80) ? below(65536) : random()));
		if (lanes) this.put(below(lanes));
		this.pop(1 + takes.length); this.stack.push(...gives);
	}
	blockType(takes, gives) { return takes.length === 0 && gives.length < 2 ? [gives.length ? gives[0] : 0x40] : s(typeAt(takes, gives)); }
	block(base) {
		const kind = pick(EXCEPTIONS ? [0x02, 0x03, 0x04, 0x1F] : [0x02, 0x03, 0x04]);
		if (kind === 0x04) this.condition(base);
		if (kind === 0x04) this.pop(1);
		const k = Math.min(this.stack.length - base, chance(60) ? 0 : below(4)), takes = this.stack.slice(this.stack.length - k);
		const gives = kind === 0x04 && chance(40) ? takes : chance(40) ? [] : someTypes(3);
		if (kind === 0x1F && k === 0 && this.labels.length < 7 && chance(75)) return this.tryIn(base, gives);
		// The condition is on top of the parameters.
		this.put(kind, this.blockType(takes, gives));
		if (kind === 0x1F) {
			const clauses = [];
			for (let i = below(4); i > 0; i--) {
				const reference = below(2), label = below(this.labels.length), tag = below(TAGS.length), all = chance(30);
				const given = [...(all ? [] : TAGS[tag]), ...(reference ? [EXN] : [])];
				if (String(given) === String(this.labels[this.labels.length - 1 - label].types)) clauses.push(all ? [2 + reference, ...u(label)] : [reference, tag, ...u(label)]);
			}
			this.put(vec(clauses));
		}
		const height = this.stack.length - k;
		this.labels.push({ types: kind === 0x03 ? takes : gives });
		if (kind === 0x03) this.takeFuel();
		this.fill(height);
		// Some more rounds: while the last bits of the fuel are not 0.
		if (kind === 0x03 && takes.length === 0 && chance(60)) this.put(0x23, FUEL, 0x41, pick([1, 3, 7]), 0x71, 0x0D, 0);
		this.finish(gives, height);
		if (kind === 0x04 && (String(takes) !== String(gives) || chance(60))) {
			this.put(0x05);
			this.pop(this.stack.length - height); this.stack.push(...takes);
			this.fill(height);
			this.finish(gives, height);
		}
		this.put(0x0B);
		this.labels.pop();
	}
	// A block that takes what a clause catches, around the block with the clause; twice one in the other now and then.
	tryIn(base, gives) {
		const tag = below(TAGS.length), reference = below(2), all = chance(25), given = [...(all ? [] : TAGS[tag]), ...(reference ? [EXN] : [])], height = this.stack.length;
		this.put(0x02, this.blockType([], given));
		this.labels.push({ types: given });
		const twice = chance(40);
		if (twice) { this.put(0x02, 0x40); this.labels.push({ types: [] }); this.put(0x1F, 0x40, vec([[2, 0]])); this.labels.push({ types: [] }); }
		this.put(0x1F, this.blockType([], gives), vec([all ? [2 + reference, twice ? 2 : 0] : [reference, tag, twice ? 2 : 0]]));
		this.labels.push({ types: gives });
		this.fill(height);
		if (chance(50)) { const t = below(TAGS.length); this.finish(TAGS[t], height); this.put(0x08, t); this.pop(this.stack.length - height); }
		this.finish(gives, height);
		this.put(0x0B); this.labels.pop();
		if (chance(15)) { this.put(0x08, 0); this.pop(this.stack.length - height); }
		this.finish([], height);
		if (twice) { this.put(0x0B); this.labels.pop(); this.put(0x0B); this.labels.pop(); }
		this.finish(given, height);
		this.put(0x0B); this.labels.pop();
	}
	afterJump(base) {
		this.pop(this.stack.length - base);
		if (chance(50)) this.budget = Math.min(this.budget, 3);
	}
	jump(base) {
		const depth = this.labels.length, label = below(depth), wanted = this.labels[depth - 1 - label].types;
		switch (below(TAIL ? 7 : 6)) {
			case 0: this.need(wanted, base); this.put(0x0C, u(label)); this.afterJump(base); break;
			case 1: case 2: case 3: this.need(wanted, base); this.condition(this.stack.length); this.pop(1); this.put(0x0D, u(label)); break;
			case 4: {
				const targets = []; for (let i = 0; i < depth; i++) if (String(this.labels[depth - 1 - i].types) === String(wanted)) targets.push(i);
				this.need([...wanted, I32], base); if (chance(80)) this.put(0x41, 7, 0x71);
				this.put(0x0E, vec(Array.from({ length: below(7) }, () => u(pick(targets)))), u(pick(targets))); this.afterJump(base);
				break;
			}
			case 5: if (chance(70)) { this.need(this.labels[0].types, base); this.put(0x0F); } else if (chance(20)) this.put(0x00); else break; this.afterJump(base); break;
			case 6: {
				const fits = functions.map((f, i) => i).filter(i => String(types[functions[i].type][1]) === String(this.labels[0].types));
				if (fits.length === 0) break;
				const target = pick(fits), type = functions[target].type;
				if (chance(50)) { this.need(types[type][0], base); this.put(0x12, u(target)); } else { this.need(types[type][0], base); this.put(0x41, u(functions[target].slot ?? 0), 0x13, u(type), 0); }
				this.afterJump(base);
				break;
			}
		}
	}
	call(base) {
		const target = below(functions.length), type = functions[target].type, [takes, gives] = types[type];
		this.need(takes, base);
		if (functions[target].host) this.plain(takes[takes.length - 1]);
		if (chance(60)) this.put(0x10, u(target));
		else { this.put(0x41, u(chance(90) ? functions[target].slot ?? 0 : below(TABLE + 2)), 0x11, u(type), 0); }
		this.pop(takes.length); this.stack.push(...gives);
	}
	rare(base) {
		if (MEMORIES && chance(40)) return this.memories(base);
		const three = (a, b, c) => { this.address(base); this.put(0x41, s(b), 0x41, s(c)); this.pop(1); };
		switch (below(EXCEPTIONS ? 15 : 12)) {
			case 0: this.put(0x3F, 0); this.stack.push(I32); break;
			case 1: this.put(0x41, chance(80) ? below(2) : 0x7F, 0x40, 0); this.stack.push(I32); break;
			case 2: three(0, below(256), chance(90) ? below(300) : 70000); this.put(0xFC, 11, 0); break;
			case 3: three(0, chance(80) ? below(65536) : 65536 - below(300), chance(90) ? below(300) : 70000); this.put(0xFC, 10, 0, 0); break;
			case 4: if (chance(80)) { three(0, below(20), below(40)); this.put(0xFC, 8, 1, 0); } else { three(0, 0, below(2)); this.put(0xFC, 8, 0, 0); } break;
			case 5: this.put(...(chance(50) ? [0xFC, 9, 1] : [0xFC, 13, 1])); break;
			case 6: this.put(0x41, below(TABLE + 1), 0x25, 0); this.stack.push(FUNC); break;
			case 7: this.put(0x41, below(TABLE + 1)); this.value(FUNC); this.pop(1); this.put(0x26, 1); break;
			case 8: this.put(0x41, below(TABLE), 0x41, below(TABLE), 0x41, below(6), 0xFC, 14, 1, 0); break;
			case 9: if (chance(80)) this.put(0x41, below(TABLE), 0x41, below(4), 0x41, below(4), 0xFC, 12, 1, 1); else this.put(0x41, 0, 0x41, 0, 0x41, below(2), 0xFC, 12, 2, 1); break;
			case 10: this.put(0xFC, 16, 1); this.stack.push(I32); break;
			case 11:
				if (chance(50)) { this.put(0x41, below(TABLE)); this.value(FUNC); this.pop(1); this.put(0x41, below(5), 0xFC, 17, 1); }
				else { this.value(FUNC); this.pop(1); this.put(0x41, below(3), 0xFC, 15, 1); this.stack.push(I32); }
				break;
			default: {
				const tag = below(TAGS.length);
				if (chance(20)) { this.need([EXN], base); this.put(0x0A); } else { this.need(TAGS[tag], base); this.put(0x08, tag); }
				this.afterJump(base);
			}
		}
	}
	// Operations on ranges of any memory, or from one to another.
	memories(base) {
		// V8 does not know a copy between 32 and 64 bits yet.
		const to = below(3), from = to === 2 ? 2 : below(2), wide = to === 2, few = () => chance(90) ? below(300) : chance(50) ? 70000 : 0, place = () => chance(80) ? below(65536) : 65536 - below(300);
		const number = (x, large) => this.put(large ? 0x42 : 0x41, s(x));
		switch (below(5)) {
			case 0: this.put(0x3F, to); this.stack.push(wide ? I64 : I32); break;
			case 1: number(chance(80) ? below(2) : -1, wide); this.put(0x40, to); this.stack.push(wide ? I64 : I32); break;
			case 2: this.address(base, to); number(below(256)); number(few(), wide); this.pop(1); this.put(0xFC, 11, to); break;
			case 3: this.address(base, to); number(place(), from === 2); number(few(), wide && from === 2); this.pop(1); this.put(0xFC, 10, to, from); break;
			default: this.address(base, to); number(below(20)); number(below(40)); this.pop(1); this.put(0xFC, 8, 1, to);
		}
	}
	set(base) {
		if (this.stack.length === base || chance(15)) { const t = chance(50) ? I32 : someType(); if (chance(50)) { this.put(constant(t)); this.stack.push(t); } else this.value(t); }
		const t = this.stack[this.stack.length - 1], same = [];
		for (let i = 0; i < this.usable; i++) if (this.locals[i] === t) same.push(i);
		const other = []; for (let i = 1; i < globals.length; i++) if (globals[i] === t) other.push(i);
		if (same.length && chance(85)) { const i = this.recent = pick(same); if (chance(50)) { this.put(0x21, this.local(i)); this.pop(1); } else this.put(0x22, this.local(i)); }
		else if (other.length) { this.plain(t); this.put(0x24, u(pick(other))); this.pop(1); }
		else if (chance(30)) { this.put(0x1A); this.pop(1); }
	}
	select(base) {
		const t = this.stack.length > base && chance(70) ? this.stack[this.stack.length - 1] : someType();
		this.need([t, t, I32], base);
		if (t <= FUNC || chance(30)) this.put(0x1C, 1, t); else this.put(0x1B);
		this.pop(2);
	}
	fill(base) {
		for (let n = 1 + below(14); n > 0 && this.budget > 0; n--) {
			this.budget--;
			const x = below(100);
			if (x < 15) this.value(someType());
			else if (x < 33) this.set(base);
			else if (x < 58) this.plainOperation(SIMD && chance(45) ? pick(VECTORS) : pick(PLAIN), base);
			else if (x < 68) this.memoryOperation(pick(MEMORY), base);
			else if (x < 80) { if (this.labels.length < 9) this.block(base); }
			else if (x < 88) this.jump(base);
			else if (x < 92) this.call(base);
			else if (x < 95) this.select(base);
			else if (x < 96) { this.need([FUNC], base); this.put(0xD1); this.pop(1); this.stack.push(I32); }
			else this.rare(base);
		}
	}
}

let TAGS;
const NAMES = i => i < HOSTS.length ? ["h", HOSTS[i][0]] : ["a", "f" + functions[i].number];
const HOSTS = [["i", I32], ["l", I64], ["f", F32], ["d", F64]];
// other: the module before, or null.
function make(other) {
	types = []; functions = []; globals = [I32, ...GLOBAL_TYPES, ...(SIMD ? [V] : [])];
	TAGS = [[], [I32], [F64, I64], SIMD && !ALONE ? [V, I32] : [I32, F32]];
	for (const [, t] of HOSTS) functions.push({ type: typeAt([t], [t]), host: true });
	if (other) other.functions.forEach(({ takes, gives, number }) => functions.push({ type: typeAt(takes, gives), imported: true, number }));
	const imports = functions.length, own = 2 + below(5);
	for (let i = 0; i < own; i++) functions.push({ type: typeAt(someTypes(4), someTypes(3)) });
	const slots = [];
	for (let i = 0; i < TABLE; i++) { const f = chance(80) ? below(functions.length) : -1; slots.push(f); if (f >= 0) functions[f].slot = i; }
	const bodies = functions.map((f, i) => i < imports ? null : new Body(i)).slice(imports);
	const tagTypes = TAGS.map(t => typeAt(t, []));
	const crosses = t => t !== V && t !== FUNC && t !== EXN;
	const visible = functions.map((f, i) => i).filter(i => i >= imports && types[functions[i].type].flat().every(crosses));
	const refs = i => i < 0 ? [0xD0, FUNC, 0x0B] : [0xD2, ...u(i), 0x0B];
	const data = Array.from({ length: 64 }, () => below(256));
	const b = [0, 0x61, 0x73, 0x6D, 1, 0, 0, 0,
		...section(1, vec(types.map(([p, r]) => [0x60, ...vec(p.map(t => [t])), ...vec(r.map(t => [t]))]))),
		// The first table is that of the module before. So are the fuel and the numbers that a wrong value shows in.
		...section(2, vec([...functions.slice(0, imports).map((f, i) => [...NAMES(i).flatMap(text), 0, ...u(f.type)]), ...(other ? [[...text("a"), ...text("t0"), 1, FUNC, 0, TABLE], ...[0, 1, 2, 3].map(i => [...text("a"), ...text("g" + i), 3, globals[i], 1])] : [])])),
		...section(3, vec(functions.slice(imports).map(f => u(f.type)))),
		...section(4, vec([...(other ? [] : [[FUNC, 0, TABLE]]), [FUNC, 1, TABLE, 20]])),
		...section(5, vec([[1, PAGES, 3], ...(MEMORIES ? [[1, PAGES, 3], [5, PAGES, 4]] : [])].map(([flag, ...rest]) => [ATOMICS && chance(70) ? flag | 2 : flag, ...rest]))),
		...(EXCEPTIONS ? section(13, vec(tagTypes.map(t => [0, ...u(t)]))) : []),
		...section(6, vec(globals.slice(other ? 4 : 0).map((t, i) => [t, 1, ...(t === FUNC ? refs(-1) : [...constant(t), 0x0B])]))),
		...section(7, vec([[...text("m"), 2, 0], ...(MEMORIES ? [[...text("m1"), 2, 1], [...text("m2"), 2, 2]] : []), ...(ALONE ? [] : [[...text("t0"), 1, 0], [...text("t1"), 1, 1]]), ...globals.flatMap((t, i) => crosses(t) ? [[...text("g" + i), 3, ...u(i)]] : []), ...functions.slice(imports).flatMap((f, i) => ALONE && !visible.includes(imports + i) ? [] : [[...text("f" + (imports + i)), 0, ...u(imports + i)]])])),
		// All functions stand in the first segment, so that ref.func may name them.
		...section(9, vec([[3, 0, ...vec(functions.map((f, i) => u(i)))], [5, FUNC, ...vec([0, 1, 2, 3].map(() => refs(chance(80) ? below(functions.length) : -1)))], [4, 0x41, 0, 0x0B, ...vec(slots.map(refs))]])),
		...section(12, [MEMORIES ? 3 : 2]),
		...section(10, vec(bodies.map(x => x.bytes))),
		...section(11, vec([[0, 0x41, ...s(below(60000)), 0x0B, ...vec(data.map(x => [x]))], [1, ...vec(data.slice(0, 32).map(x => [x]))], ...(MEMORIES ? [[2, 2, 0x42, ...s(below(60000)), 0x0B, ...vec(data.map(x => [x]))]] : [])]))];
	return { bytes: Uint8Array.from(b), visible, types, functions: functions.slice(imports).map((f, i) => ({ takes: types[f.type][0], gives: types[f.type][1], number: imports + i })), all: functions, globals };
}

// ---- running
const show = (t, x) => t === I32 ? String(x | 0) : t === I64 ? String(BigInt.asIntN(64, x)) : x !== x ? "nan" : t === F32 ? String(f32bits(x)) : String(f64bits(x));
const give = (t, bits) => t === I32 ? bits : t === I64 ? bits : t === F32 ? f32of(bits) : f64of(bits);
function reason(e) { const name = kind(e); return WHERE && name !== "stack" && name !== "exception" ? name + "@" + way(e) : name; }
// The calls of a trap: the number of each function and the offset in its file, the innermost first. Of more than 64 the first 40 and the last 24, as Trace.cs keeps them.
function way(e) { return [...String(e.stack).matchAll(/wasm-function\[(\d+)\]:0x([0-9a-f]+)/g)].map(m => m[1] + ":" + m[2]).flatMap((x, i, all) => all.length <= 64 || i < 40 || i >= all.length - 24 ? [x] : i === 40 ? ["..." + (all.length - 64)] : []).join(","); }
// An address can be unaligned and out of bounds too: which of them an engine names is its choice, so both are "memory". The official tests look at the words.
function kind(e) {
	if (typeof WebAssembly.Exception !== "undefined" && e instanceof WebAssembly.Exception) return "exception";
	const m = String(e.message);
	if (e instanceof RangeError) return "stack";
	for (const [part, name] of [["unreachable", "unreachable"], ["divide by zero", "zero"], ["remainder by zero", "zero"], ["divide result", "overflow"], ["float unrepresentable", "overflow"], ["memory access", "memory"],
		["function signature mismatch", "call"], ["table index is out of bounds", "table"], ["table access", "table"], ["element segment", "table"], ["dereferencing a null", "null"], ["illegal cast", "cast"], ["array element access", "array"], ["array index", "array"], ["array is too large", "?"], ["rethrowing null", "null"], ["data segment", "memory"], ["unaligned", "memory"], ["Atomics.wait cannot", "shared"]]) if (m.includes(part)) return name;
	return "?" + m;
}
function hash(words) { let h = 17; for (let i = 0; i < words.length; i++) h = Math.imul(h ^ words[i], 0x01000193) + (h >>> 15) | 0; return h; }

const out = [], log = [], h = {};
HOSTS.forEach(([name, t]) => { h[name] = x => { log.push(name + show(t, x)); return t === I64 ? BigInt.asIntN(64, x * 3n + 1n) : t === I32 ? Math.imul(x, 3) + 1 : t === F32 ? Math.fround(x / 2) : x / 2; }; });
const base64 = b => Buffer.from(b).toString("base64");

function compiled(b, seed) {
	try { return new WebAssembly.Module(b); }
	catch (e) { console.error("seed " + seed + ": V8 refuses it: " + e.message); if (process.env.KEEP) fs.writeFileSync(process.env.KEEP, b); process.exitCode = 1; return null; }
}

function programs() {
	const crosses = t => t !== V && t !== FUNC && t !== EXN;
	for (let n = 0; n < COUNT; n += 2) {
		const seed = state, a = make(null), b = make(ALONE ? null : a), pair = [];
		for (const m of [a, b]) {
			const module = compiled(m.bytes, seed);
			if (!module) break;
			const e = new WebAssembly.Instance(module, pair.length && !ALONE ? { h, a: pair[0].e } : { h }).exports;
			pair.push({ m, e });
		}
		if (pair.length < 2) continue;
		// Functions by the module and the number that they have there.
		const number = new Map();
		pair.forEach(({ m, e }, k) => m.functions.forEach(f => number.set(e["f" + f.number], "ab"[k] + f.number)));
		out.push("M\t" + seed + "\t" + base64(a.bytes) + "\t" + base64(b.bytes));
		for (let i = 24; i > 0; i--) {
			const k = below(2), { m, e } = pair[k];
			if (m.visible.length === 0) continue;
			const f = pick(m.visible), { takes, gives } = m.functions.find(x => x.number === f), bits = takes.map(t => t === I32 ? int() : t === I64 ? long() : t === F32 ? f32bits(plainNaN(Math.fround(float()))) : f64bits(plainNaN(float())));
			log.length = 0;
			e.g0.value = 300;
			let r;
			try { r = e["f" + f](...bits.map((x, j) => give(takes[j], x))); r = gives.length === 0 ? "" : gives.length === 1 ? show(gives[0], r) : r.map((x, j) => show(gives[j], x)).join(" "); }
			catch (x) { r = reason(x); }
			// Everything that can be seen: the log, the globals, the memories, the tables (which functions are in them, and where nothing is).
			const globalsNow = pair.map(({ m, e }) => m.globals.flatMap((t, j) => crosses(t) ? [show(t, e["g" + j].value)] : []).join(" ")).join("/");
			const tables = ALONE ? "" : [a, b].flatMap((_, j) => [pair[j].e.t0, pair[j].e.t1]).map(t => Array.from({ length: t.length }, (_, j) => t.get(j) === null ? "-" : number.get(t.get(j)) || "?").join(" ")).join("/");
			out.push(["C", "ab"[k] + f, bits.join(" "), r, log.length + ":" + hash(Int32Array.from(Buffer.from(log.join(",")))), globalsNow, pair.map(({ e }) => [e.m, e.m1, e.m2].filter(m => m).map(m => m.buffer.byteLength / 65536 + ":" + hash(new Int32Array(m.buffer))).join(" ")).join("/"), tables].join("\t"));
		}
	}
}

// One module with a function for each operation. O: a call with numbers. V: a call that reads its vectors at 0, 16 and 32 and leaves its result at 48. E: a call that reads or writes near an end of the memory.
function operations() {
	const list = [...PLAIN.map(o => [o, "O"]), ...VECTORS.map(o => [o, "V"]), ...MEMORY.map(o => [o, "E"]), ...ATOMIC.map(o => [o, "E"]), ...ATOMIC.filter(o => o[1].length === 2).map(o => [o, "E", true])], immediates = [];
	types = []; functions = [];
	const bodies = list.map(([[code, takes, gives, what, lanes, atomic], kind, right]) => {
		// what: "nan" is about the bits of a NaN, which are the same as long as nobody computes with it.
		const extra = [];
		if (typeof what === "string" && what === "shuffle") for (let i = 0; i < 16; i++) extra.push(below(32));
		if (kind === "V" && what.startsWith("lane")) extra.push(below(lanes));
		const c = [];
		if (kind === "O") {
			functions.push({ type: typeAt(takes, gives) });
			takes.forEach((t, i) => c.push(0x20, i)); c.push(...code);
		} else if (kind === "V") {
			// Numbers beside vectors come as parameters.
			const numbers = takes.filter(t => t !== V), scalar = gives[0] !== V;
			functions.push({ type: typeAt(numbers, scalar ? gives : []) });
			if (!scalar) c.push(0x41, 48);
			let v = 0, x = 0;
			for (const t of takes) if (t === V) c.push(0x41, v++ * 16, 0xFD, 0, 4, 0); else c.push(0x20, x++);
			c.push(...code, ...extra);
			if (!scalar) c.push(0xFD, 11, 4, 0);
		} else {
			const vector = takes[0] === V, reads = gives[0] === V;
			functions.push({ type: typeAt([I32], !reads && gives.length ? gives : []) });
			if (reads) c.push(0x41, 48);
			c.push(0x20, 0);
			// right: what a compare expects is there.
			if (atomic) takes.forEach((t, i) => c.push(...(t === "0" ? [0x42, 0] : right && i === 0 ? [0x20, 0, code[1] === 1 ? 0x28 : code[1] === 2 ? 0x29 : [0x28, 0x29, 0x2D, 0x2F, 0x31, 0x33, 0x35][(code[1] - 0x10) % 7], 0, 0] : t === I32 ? [0x41, ...s(0x81828384 + i | 0)] : [0x42, ...s(-0x7172737475767778n + BigInt(i))])));
			else if (vector) c.push(0x41, 16, 0xFD, 0, 4, 0); else if (takes.length) c.push(...(takes[0] === I32 ? [0x41, ...s(0x81828384 | 0)] : takes[0] === I64 ? [0x42, ...s(-0x7172737475767778n)] : takes[0] === F32 ? [0x43, 1, 2, 3, 0x44] : [0x44, 1, 2, 3, 4, 5, 6, 7, 0x48]));
			c.push(...code, atomic ? what : 0, 0);
			if (lanes) c.push(below(lanes));
			if (reads) c.push(0xFD, 11, 4, 0);
		}
		const body = [0, ...c, 0x0B];
		return [...u(body.length), ...body];
	});
	const b = [0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, ...section(1, vec(types.map(([p, r]) => [0x60, ...vec(p.map(t => [t])), ...vec(r.map(t => [t]))]))), ...section(3, vec(functions.map(f => u(f.type)))), ...section(5, vec([ATOMICS ? [3, 1, 1] : [0, 1]])),
		...section(7, vec([[...text("m"), 2, 0], ...functions.map((f, i) => [...text("f" + i), 0, ...u(i)])])), ...section(10, vec(bodies))];
	const module = compiled(Uint8Array.from(b), 0);
	if (!module) return;
	const e = new WebAssembly.Instance(module).exports, bytes = new Uint8Array(e.m.buffer), hex = (from, n) => Buffer.from(bytes.slice(from, from + n)).toString("hex");
	out.push("M\t0\t" + base64(b));
	const call = (i, t, bits) => { try { const r = e["f" + i](...bits.map((x, k) => give(t[0][k], x))); return t[1].length ? show(t[1][0], r) : ""; } catch (x) { return reason(x); } };
	const edges = { [I32]: INTS, [I64]: LONGS, [F32]: [...new Set(FLOATS.map(x => f32bits(Math.fround(x))))], [F64]: FLOATS.map(f64bits) };
	const vector = () => { const kind = below(5); return Buffer.from(kind === 0 ? [long(), long()].flatMap(bytes64) : kind === 1 ? [0, 1, 2, 3].flatMap(() => bytes32(int())) : kind === 2 ? [0, 1, 2, 3].flatMap(() => bytes32(f32bits(plainNaN(Math.fround(float()))))) : kind === 3 ? [0, 1].flatMap(() => bytes64(f64bits(plainNaN(float())))) : Array.from({ length: 16 }, () => pick([0, 1, 2, 15, 16, 127, 128, 129, 254, 255, below(256)]))); };
	list.forEach(([[, takes, gives, what], kind], i) => {
		const t = types[functions[i].type];
		if (kind === "O") {
			for (const x of edges[takes[0]]) for (const y of takes.length > 1 ? edges[takes[1]] : [0]) { const bits = takes.length > 1 ? [x, y] : [x]; out.push(["O", i, bits.join(" "), call(i, t, bits)].join("\t")); }
		} else if (kind === "V") {
			for (let n = 0; n < COUNT; n++) {
				bytes.fill(0, 0, 64);
				const given = [0, 1, 2].map(vector); given.forEach((v, k) => bytes.set(v, k * 16));
				// V8 may choose the bits of a NaN that it computes: the lanes that are one read as "nan".
				const bits = t[0].map(x => pick(edges[x])), r = call(i, t, bits);
				let to = hex(48, 16);
				if (what === "f32" || what === "f64") { const d = new DataView(e.m.buffer, 48), size = what === "f32" ? 4 : 8; to = Array.from({ length: 16 / size }, (_, k) => { const x = size === 4 ? d.getFloat32(k * 4, true) : d.getFloat64(k * 8, true); return x !== x ? "nan" : hex(48 + k * size, size); }).join(" "); }
				out.push(["V", i, bits.join(" "), r, Buffer.concat(given).toString("hex"), what.startsWith("f") ? what : "", to].join("\t"));
			}
		} else {
			for (const at of [0, 1, 2, 3, 4, 5, 6, 7, ...Array.from({ length: 24 }, (_, k) => 65536 - 20 + k), -1, -8]) {
				for (let k = 0; k < 64; k++) { bytes[k] = k * 37 + 129; bytes[65472 + k] = k * 73 + 200; }
				out.push(["E", i, at, call(i, t, [at]), hex(0, 64) + hex(65472, 64)].join("\t"));
			}
		}
	});
}

function damage() {
	for (let n = 0; n < COUNT;) {
		const m = make(null);
		for (let k = 0; k < 20 && n < COUNT; k++, n++) {
			const b = Uint8Array.from(m.bytes);
			for (let i = chance(70) ? 1 : 2; i > 0; i--) { const at = 8 + below(b.length - 8); b[at] = chance(40) ? b[at] ^ 1 << below(8) : chance(50) ? below(256) : pick([0, 1, 0x0B, 0x40, 0x7F, 0x7E, 0x7D, 0x7C, 0x1A, 0x41, 0x20, 0x0F]); }
			// "?" when this V8 does not know what the module uses: tables of 64 bits, a copy between 32 and 64 bits.
			let verdict = 1;
			try { new WebAssembly.Module(b); } catch (e) { verdict = /table elements limits flags|memories of different type/.test(e.message) ? "?" : 0; }
			out.push("D\t" + n + "\t" + base64(b) + "\t" + verdict);
		}
	}
}

if (require.main !== module) module.exports = { below, chance, pick, int, long, float, plainNaN, u, s, text, vec, section, bytes32, bytes64, f32bits, f64bits, show, give, reason, compiled, base64, COUNT, SIMD, EXCEPTIONS, DAMAGE: PARTS.includes("damage"), seed: () => state };
else {
	if (PARTS.includes("operations")) operations(); else if (PARTS.includes("damage")) damage(); else programs();
	process.stdout.write(out.join("\n") + "\n");
}
