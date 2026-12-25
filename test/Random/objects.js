// objects.js SEED COUNT PARTS: random modules with objects of garbage collection, for Program.cs, as make.js does it for the rest. PARTS: "simd exceptions" or nothing; damage: see make.js.
//
// Each module has some types of structures and arrays, parts of others among them, and functions that make objects, change them and let go of them. What a function returns is a number that depends on
// everything that can be reached from its variables, the globals and the table. In between it calls h.c, where the core collects and V8 does nothing: whoever loses an object, or keeps a wrong one, returns another number.
// Expressions are trees, but blocks in them do things too, so that an operand can be older than a change of the variable that it came from.
"use strict";
const { below, chance, pick, int, long, float, plainNaN, u, s, text, vec, section, bytes32, bytes64, f32bits, f64bits, show, give, reason, compiled, base64, COUNT, SIMD, EXCEPTIONS, DAMAGE, seed } = require("./make.js");
const I8 = 0x78, I16 = 0x77, I32 = 0x7F, I64 = 0x7E, F32 = 0x7D, F64 = 0x7C, V = 0x7B, FUNC = 0x70, EXTERN = 0x6F, ANY = 0x6E, EQ = 0x6D, I31 = 0x6C, STRUCT = 0x6B, ARRAY = 0x6A, EXN = 0x69;
const NUMBERS = [I32, I64, F32, F64, ...(SIMD ? [V] : [])], ABSTRACT = [ANY, EQ, I31, STRUCT, ARRAY];

// A type of a value: a number as above, or { to, nil }: a reference to an abstract type or to type "to" below 60 of the module, nil when it can be null.
const ref = (to, nil = true) => ({ to, nil }), isRef = t => typeof t === "object", concrete = t => isRef(t) && t.to < 60;
const code = t => !isRef(t) ? [t] : concrete(t) ? [t.nil ? 0x63 : 0x64, ...s(t.to)] : t.nil ? [t.to] : [0x64, t.to];
const heap = t => t.to < 60 ? s(t.to) : [t.to];
const unpacked = t => t === I8 || t === I16 ? I32 : t;

let types, functions, imports, globals;
const under = (a, b) => { for (let k = a; k !== undefined; k = types[k].super) if (k === b) return true; return false; };
function fits(a, b) {
	if (!isRef(a) || !isRef(b)) return a === b;
	if (a.nil && !b.nil) return false;
	if (a.to === b.to) return true;
	if (b.to < 60) return a.to < 60 && under(a.to, b.to);
	if ([FUNC, EXTERN, EXN].includes(b.to) || [FUNC, EXTERN, EXN].includes(a.to)) return false;
	return b.to === ANY || b.to === EQ && a.to !== ANY || a.to < 60 && b.to === (types[a.to].fields ? STRUCT : ARRAY);
}

function someReference(most) {
	const x = below(100);
	return x < 55 ? ref(below(most)) : x < 90 ? ref(pick(ABSTRACT)) : x < 96 ? ref(EXTERN) : ref(FUNC);
}
const someField = most => ({ t: chance(45) ? someReference(most) : pick([I8, I16, I32, I32, I64, F32, F64, ...(SIMD ? [V] : [])]), mutable: chance(80) });

function makeTypes() {
	types = [];
	const groups = [], count = 5 + below(8);
	while (types.length < count) {
		const n = chance(50) ? 1 : 1 + below(5), start = types.length;
		for (let i = 0; i < n; i++) {
			const me = types.length, over = types.map((t, k) => k).filter(k => !types[k].final && types[k].depth < 5), parent = chance(50) && over.length ? pick(over) : undefined;
			const t = { final: chance(20), super: parent, depth: parent === undefined ? 0 : types[parent].depth + 1 };
			if (parent === undefined ? chance(60) || me === 0 : types[parent].fields) {
				t.fields = (parent === undefined ? [] : types[parent].fields).map(f => !f.mutable && isRef(f.t) && f.t.to === ANY ? { t: ref(pick([ANY, EQ, STRUCT, below(me)])), mutable: false } : f);
				for (let k = below(chance(5) ? 40 : 5); k > 0; k--) t.fields.push(someField(start + n));
			} else t.element = parent === undefined ? someField(start + n) : types[parent].element;
			types.push(t);
		}
		groups.push(n);
	}
	// A refined field may name a type that comes later in the list of its own group only.
	const field = f => [...(isRef(f.t) ? code(f.t) : [f.t]), f.mutable ? 1 : 0];
	let at = 0;
	return groups.map(n => {
		const all = types.slice(at, at += n).map(t => [...(t.final && t.super === undefined ? [] : [t.final ? 0x4F : 0x50, ...(t.super === undefined ? [0] : [1, ...u(t.super)])]), ...(t.fields ? [0x5F, ...vec(t.fields.map(field))] : [0x5E, ...field(t.element)])]);
		return n === 1 && chance(50) ? all[0] : [0x4E, ...vec(all)];
	});
}

const HOST_COLLECT = 0, HOST_ECHO = 1, TABLE = 8;
class Body {
	constructor(f) {
		this.f = f;
		this.locals = [...f.takes];
		for (let i = 3 + below(5); i > 0; i--) this.locals.push(someReference(types.length));
		for (const t of NUMBERS) this.locals.push(t);
		this.locals.push(I32);
		this.usable = this.locals.length;
		this.labels = [];
		this.budget = 40 + below(120);
		const c = [];
		for (let i = 3 + below(8); i > 0; i--) c.push(...this.statement(4));
		// Everything that can be reached.
		c.push(0x41, 7);
		this.locals.slice(0, this.usable).forEach((t, i) => c.push(...this.mix(t, [0x20, ...u(i)], 5)));
		if (chance(40)) globals.forEach((t, i) => c.push(...this.mix(t, [0x23, ...u(i)], 4)));
		if (chance(40)) for (let i = 0; i < TABLE; i++) c.push(...this.mix(ref(ANY), [0x41, i, 0x25, 0], 3));
		c.push(0x0B);
		const body = [...vec(this.locals.slice(f.takes.length).map(t => [1, ...code(t)])), ...c];
		this.bytes = [...u(body.length), ...body];
	}
	// A new variable, for one use.
	temporary(t) { this.locals.push(t); return u(this.locals.length - 1); }
	// Mixes a value into the i32 on the stack.
	mix(t, value, depth) { return mixed(t, value, depth); }

	number(t, depth) {
		const same = []; for (let i = 0; i < this.usable; i++) if (this.locals[i] === t) same.push(i);
		if (this.budget-- <= 0 || depth <= 0 || chance(25)) {
			if (same.length && chance(60)) return [0x20, ...u(pick(same))];
			return t === I32 ? [0x41, ...s(int())] : t === I64 ? [0x42, ...s(long())] : t === F32 ? [0x43, ...bytes32(f32bits(plainNaN(Math.fround(float()))))] : t === F64 ? [0x44, ...bytes64(f64bits(plainNaN(float())))] : [0xFD, 12, ...bytes64(long()), ...bytes64(long())];
		}
		const x = below(100);
		if (t === I32 && x < 45) {
			switch (below(8)) {
				case 0: return [...this.number(I32, depth - 1), ...this.number(I32, depth - 1), pick([0x6A, 0x6B, 0x6C, 0x71, 0x72, 0x73, 0x46, 0x48])];
				case 1: return [...this.reference(someReference(types.length), depth - 1), 0xD1];
				case 2: return [...this.reference(ref(EQ), depth - 1), ...this.reference(ref(EQ), depth - 1), 0xD3];
				case 3: case 4: { const to = ref(chance(60) ? below(types.length) : pick(ABSTRACT), chance(50)); return [...this.reference(ref(ANY), depth - 1), 0xFB, to.nil ? 21 : 20, ...heap(to)]; }
				case 5: return [...(chance(95) ? this.sure(I31, depth - 1) : this.reference(ref(I31), depth - 1)), 0xFB, pick([29, 30])];
				case 6: return [...(chance(95) ? this.sure(ARRAY, depth - 1) : this.reference(ref(ARRAY), depth - 1)), 0xFB, 15];
				default: { const a = this.reference(ref(EQ), depth - 1), v = this.temporary(ref(EQ)); return [...a, 0x22, ...v, 0x20, ...v, 0xD3]; }
			}
		}
		if (x < 75) { const f = this.fieldOf(g => unpacked(g) === t, depth); if (f) return f; }
		if (x < 90) return [0x02, ...code(t), ...this.statement(depth - 1), ...this.number(t, depth - 1), 0x0B];
		return [...this.number(t, depth - 1), ...this.number(t, depth - 1), ...this.number(I32, depth - 1), 0x1B];
	}

	// Reads a field or an element for which good is true, or null when no type has one.
	fieldOf(good, depth) {
		const places = [];
		types.forEach((t, k) => t.fields ? t.fields.forEach((f, i) => { if (good(f.t)) places.push([k, i, f.t]); }) : good(t.element.t) && places.push([k, -1, t.element.t]));
		if (!places.length) return null;
		const [k, i, t] = pick(places), sign = t === I8 || t === I16 ? 1 + below(2) : 0;
		const object = chance(96) ? this.sure(k, depth - 1) : this.reference(ref(k), depth - 1);
		return i >= 0 ? [...object, 0xFB, 2 + sign, ...u(k), ...u(i)] : [...this.element(k, object, depth), 0xFB, 11 + sign, ...u(k)];
	}
	// An array and one of its places; all arrays have one.
	element(k, object, depth) {
		const v = this.temporary(ref(k));
		return [...object, 0x22, ...v, ...this.number(I32, depth - 1), ...(chance(97) ? [0x20, ...v, 0xFB, 15, 0x70] : [])];
	}

	// A new object of type k, never null.
	make(k, depth) {
		const t = types[k];
		if (t.fields) return depth <= 0 || chance(15) ? [0xFB, 1, ...u(k)] : [...t.fields.flatMap(f => this.value(unpacked(f.t), depth - 1)), 0xFB, 0, ...u(k)];
		const e = unpacked(t.element.t), length = () => [...this.number(I32, depth - 1), 0x41, pick([7, 15, 3]), 0x71, 0x41, 1, 0x6A];
		switch (below(isRef(e) ? 3 : 4)) {
			case 0: return [...length(), 0xFB, 7, ...u(k)];
			case 1: return [...this.value(e, depth - 1), ...length(), 0xFB, 6, ...u(k)];
			case 3: return [0x41, below(8), 0x41, 1 + below(3), 0xFB, 9, ...u(k), 0];
			default: { const n = 1 + below(5); return [...Array.from({ length: n }, () => this.value(e, depth - 1)).flat(), 0xFB, 8, ...u(k), n]; }
		}
	}
	// A reference that is not null, to a type or an abstract one.
	sure(to, depth) {
		if (depth > 0 && chance(65)) {
			const t = ref(to, false);
			// What is there, or something new when that is null.
			if (chance(50)) return [0x02, ...code(t), ...this.reference(ref(to), depth - 1), 0xD6, 0, ...this.sure(to, depth - 2), 0x0B];
			if (to < 60) return [0x02, ...code(t), ...this.reference(ref(ANY), depth - 1), 0xFB, 24, 1, 0, ANY, ...heap(t), 0x1A, ...this.make(to, depth - 2), 0x0B];
		}
		if (to < 60) return this.make(to, depth - 1);
		const good = types.map((t, k) => k).filter(k => to === STRUCT ? types[k].fields : to === ARRAY ? !types[k].fields : true);
		if (to === I31 || !good.length && to !== STRUCT && to !== ARRAY || to !== STRUCT && to !== ARRAY && chance(30)) return [...this.number(I32, depth - 1), 0xFB, 28];
		return good.length ? this.make(pick(good), depth - 1) : [0x00];
	}
	value(t, depth) { return isRef(t) ? t.nil ? this.reference(t, depth) : this.sure(t.to, depth) : this.number(t, depth); }

	// A reference of type t, which can be null.
	reference(t, depth) {
		const same = []; for (let i = 0; i < this.usable; i++) if (fits(this.locals[i], t)) same.push(i);
		if (this.budget-- <= 0 || depth <= 0 || chance(15)) return same.length && chance(85) ? [0x20, ...u(pick(same))] : [0xD0, ...heap(t)];
		if (t.to === FUNC) return chance(50) ? [0xD2, ...u(below(imports + functions.length))] : [0x02, FUNC, ...this.statement(depth - 1), 0xD0, FUNC, 0x0B];
		if (t.to === EXTERN) { const x = below(3); return x === 0 ? [...this.reference(ref(ANY), depth - 1), 0xFB, 27] : x === 1 ? [...this.reference(t, depth - 1), 0x10, HOST_ECHO] : (this.fieldOf(g => fits(g, t), depth) || [0xD0, EXTERN]); }
		const x = below(100);
		if (x < 30) return this.sure(t.to, depth);
		if (x < 50) { const f = this.fieldOf(g => fits(g, t), depth); if (f) return f; }
		if (x < 55) { const good = globals.map((g, i) => i).filter(i => fits(globals[i], t)); if (good.length) return [0x23, ...u(pick(good))]; }
		if (x < 60 && t.to === ANY) return chance(50) ? [...this.number(I32, depth - 1), 0x41, TABLE - 1, 0x71, 0x25, 0] : [...this.reference(ref(EXTERN), depth - 1), 0xFB, 26];
		if (x < 68) { const good = functions.filter(f => f.number > this.f.number && f.gives && fits(f.gives, t)); if (good.length && this.f.calls-- > 0) { const f = pick(good); return [...f.takes.flatMap(p => this.value(p, depth - 1)), 0x10, ...u(imports + f.number)]; } }
		if (x < 76) return [0x02, ...code(t), ...this.statement(depth - 1), ...this.reference(t, depth - 1), 0x0B];
		if (x < 82) return [...this.number(I32, depth - 1), 0x04, ...code(t), ...this.reference(t, depth - 1), 0x05, ...this.reference(t, depth - 1), 0x0B];
		if (x < 86) return [...this.reference(t, depth - 1), ...this.reference(t, depth - 1), ...this.number(I32, depth - 1), 0x1C, 1, ...code(t)];
		if (x < 92 && t.to !== ANY) {
			// A cast that jumps when it does not fit: what is left goes into a variable or away.
			const from = ref(ANY), other = this.temporary(from);
			return [0x02, ...code(t), 0x02, ...code(from), ...this.reference(from, depth - 1), 0xFB, 25, 3, 0, ANY, ...heap(t), 0x0C, 1, 0x0B, 0x21, ...other, ...this.reference(t, depth - 2), 0x0B];
		}
		if (x < 94 && t.to !== ANY) return [...this.reference(ref(ANY), depth - 1), 0xFB, chance(50) ? 23 : 22, ...heap(t)];
		// A value beside the reference on the way to the label.
		const n = this.temporary(I32), v = this.temporary(t);
		return [0x02, 0x40, 0x02, I32, ...this.number(I32, depth - 1), ...this.reference(t, depth - 1), 0xD5, 0, 0x21, ...v, 0x21, ...n, 0x0C, 1, 0x0B, 0x21, ...n, 0x0B, 0x20, ...v];
	}

	statement(depth) {
		if (this.budget-- <= 0 || depth <= 0) return chance(50) ? [0x10, HOST_COLLECT] : [];
		const x = below(100);
		if (x < 30) { const i = below(this.usable); return [...this.value(this.locals[i], depth - 1), 0x21, ...u(i)]; }
		if (x < 55) {
			const places = [];
			types.forEach((t, k) => t.fields ? t.fields.forEach((f, i) => { if (f.mutable) places.push([k, i, f.t]); }) : t.element.mutable && places.push([k, -1, t.element.t]));
			if (places.length) {
				const [k, i, t] = pick(places), object = this.sure(k, depth - 1), value = this.value(unpacked(t), depth - 1);
				if (i >= 0) return [...object, ...value, 0xFB, 5, ...u(k), ...u(i)];
				if (chance(60)) return [...this.element(k, object, depth), ...value, 0xFB, 14, ...u(k)];
				const v = this.temporary(ref(k)), length = [0x20, ...v, 0xFB, 15];
				// All of it, or from the second element on, over itself or from another array.
				if (chance(50)) return [...object, 0x22, ...v, 0x41, 0, ...value, ...length, 0xFB, 16, ...u(k)];
				if (chance(60)) return [...object, 0x22, ...v, ...(chance(50) ? [0x41, 1, 0x20, ...v, 0x41, 0] : [0x41, 0, 0x20, ...v, 0x41, 1]), ...length, 0x41, 1, 0x6B, 0xFB, 17, ...u(k), ...u(k)];
				if (!isRef(t)) return [...object, 0x41, 0, 0x41, below(8), 0x41, 1, 0xFB, 18, ...u(k), 0];
			}
		}
		if (x < 62) { const i = below(globals.length); return [...this.reference(globals[i], depth - 1), 0x24, ...u(i)]; }
		if (x < 68) return [0x41, below(TABLE), ...this.reference(ref(ANY), depth - 1), 0x26, 0];
		if (x < 78) return [0x10, HOST_COLLECT];
		if (x < 84) { const good = types.map((t, k) => k).filter(k => !types[k].fields); if (good.length) return [0x41, ...s(below(chance(10) ? 50000 : 3000)), 0xFB, 7, ...u(pick(good)), 0x1A]; }
		if (x < 90) return [...this.number(I32, depth - 1), 0x04, 0x40, ...this.statement(depth - 1), 0x05, ...this.statement(depth - 1), 0x0B];
		if (x < 96) { const i = this.temporary(I32); return [0x41, 1 + below(4), 0x21, ...i, 0x03, 0x40, ...this.statement(depth - 1), ...this.statement(depth - 1), 0x20, ...i, 0x41, 1, 0x6B, 0x22, ...i, 0x0D, 0, 0x0B]; }
		if (EXCEPTIONS) {
			// What is thrown lies in a variable of its own while more objects come and go.
			const t = ref(ANY), v = this.temporary(ref(EXN));
			return [0x02, ...s(types.length + CAUGHT), 0x1F, 0x40, 1, 1, 0, 0, ...this.statement(depth - 1), ...this.reference(t, depth - 1), ...this.number(I32, depth - 1), 0x08, 0, 0x0B, 0x00, 0x0B, 0x21, ...v, 0x1A, 0x21, ...this.temporary(t), ...(chance(50) ? this.again(v, depth) : [])];
		}
		return [];
	}
	// Throws what was caught once more, and catches it.
	again(v, depth) {
		const t = this.temporary(ref(ANY));
		return [0x02, ...s(types.length + THROWN), 0x1F, 0x40, 1, 0, 0, 0, ...this.statement(depth - 1), 0x20, ...v, 0x0A, 0x0B, 0x00, 0x0B, 0x1A, 0x21, ...t, ...this.mixInto(t)];
	}
	mixInto(t) { const i = this.locals.indexOf(I32); return [0x20, ...u(i), ...mixed(ref(ANY), [0x20, ...t], 3), 0x21, ...u(i)]; }
}
// The types of functions stand behind the others: that of hash first, then what is caught with a reference to the exception and without, then those of the functions.
const HASH = 0, CAUGHT = 1, THROWN = 2, TAG = 3, COLLECT = 4, ECHO = 5, FIRST = 6;

// The i32 on the stack times a prime, and the value into it.
function mixed(t, value, depth) {
	const start = [0x41, ...s(0x01000193), 0x6C], call = [0x41, depth, 0x10, ...u(imports + functions.length), 0x6A];
	if (isRef(t)) return t.to === FUNC || t.to === EXN ? [...start, ...value, 0xD1, 0x6A] : t.to === EXTERN ? [...start, ...value, 0xFB, 26, ...call] : [...start, ...value, ...call];
	const wide = [0x42, 32, 0x88, 0xA7, 0x73];
	if (t === I64) return [...start, ...value, 0xA7, 0x6A, ...value, ...wide];
	if (t === F32) return [...start, ...value, 0xBC, 0x6A];
	if (t === F64) return [...start, ...value, 0xBD, 0xA7, 0x6A, ...value, 0xBD, ...wide];
	if (t === V) return [0, 1, 2, 3].reduce((c, lane) => [...c, ...start, ...value, 0xFD, 27, lane, 0x6A], []);
	return [...start, ...value, 0x6A];
}

// hash(anyref, depth): a number for an object and what it refers to. Variables: 2 the result, 3 a place in an array, then one for each type.
function hash() {
	const c = [0x20, 0, 0xD1, 0x20, 1, 0x45, 0x72, 0x04, 0x40, 0x20, 0, 0xD1, 0x0F, 0x0B, 0x20, 1, 0x41, 1, 0x6B, 0x21, 1];
	c.push(0x20, 0, 0xFB, 20, I31, 0x04, 0x40, 0x20, 0, 0xFB, 23, I31, 0xFB, 29, 0x41, 3, 0x6A, 0x0F, 0x0B);
	for (let k = types.length - 1; k >= 0; k--) {
		const t = types[k], v = u(4 + k), me = [0x20, ...v];
		// Jumps over this part unless the object is of the type.
		c.push(0x02, 0x40, 0x02, ANY, 0x20, 0, 0xFB, 25, 1, 0, ANY, ...s(k), 0x21, ...v, 0x41, ...s(k + 11), 0x21, 2);
		const read = f => (f.t === I8 || f.t === I16 ? 1 : 0), inner = (type, value) => mixedInHash(type, value);
		if (t.fields) t.fields.forEach((f, i) => c.push(0x20, 2, ...inner(unpacked(f.t), [...me, 0xFB, 2 + read(f), ...u(k), ...u(i)]), 0x21, 2));
		else c.push(0x20, 2, 0x41, 31, 0x6C, ...me, 0xFB, 15, 0x6A, 0x21, 2, 0x41, 0, 0x21, 3, 0x03, 0x40, 0x20, 2, ...inner(unpacked(t.element.t), [...me, 0x20, 3, 0xFB, 11 + read(t.element), ...u(k)]), 0x21, 2,
			0x20, 3, 0x41, 1, 0x6A, 0x22, 3, ...me, 0xFB, 15, 0x49, 0x20, 3, 0x41, 16, 0x49, 0x71, 0x0D, 0, 0x0B);
		c.push(0x20, 2, 0x0F, 0x0B, 0x1A, 0x0B);
	}
	c.push(0x41, 5, 0x0B);
	const body = [...vec([[1, I32], [1, I32], ...types.map((_, k) => [1, 0x63, ...s(k)])]), ...c];
	return [...u(body.length), ...body];
}
// As mixed, but the depth is that of the function.
function mixedInHash(t, value) {
	if (!isRef(t) || t.to === FUNC || t.to === EXN) return mixed(t, value, 0);
	return [0x41, ...s(0x01000193), 0x6C, ...value, ...(t.to === EXTERN ? [0xFB, 26] : []), 0x20, 1, 0x10, ...u(imports + functions.length), 0x6A];
}

function make() {
	const groups = makeTypes();
	imports = 2;
	globals = Array.from({ length: 2 + below(4) }, () => { for (;;) { const t = someReference(types.length); if (t.to !== FUNC) return t; } });
	functions = Array.from({ length: 3 + below(4) }, (_, number) => ({ number, takes: Array.from({ length: below(4) }, () => chance(50) ? pick([I32, I64, F32, F64]) : someReference(types.length)), gives: null, calls: 3 }));
	// The first ones are for C#: numbers in, the hash out. The others give a reference.
	const visible = 2;
	functions.forEach((f, i) => { if (i < visible) f.takes = f.takes.filter(t => !isRef(t)); else { do f.gives = someReference(types.length); while (f.gives.to === FUNC); } });
	const bodies = functions.map(f => new Body(f)), ends = functions.map(f => f.gives);
	// A body ends with the hash; one that gives a reference puts the hash into a global and then gives a variable, or null.
	bodies.forEach((b, i) => {
		if (!ends[i]) return;
		const same = b.locals.map((t, k) => k).filter(k => k < b.usable && fits(b.locals[k], ends[i]));
		// The length at the start is in LEB128.
		let at = 0; while (b.bytes[at] & 128) at++;
		const body = [...b.bytes.slice(at + 1, -1), 0x24, ...u(globals.length), ...(same.length ? [0x20, ...u(same[below(same.length)])] : [0xD0, ...heap(ends[i])]), 0x0B];
		b.bytes = [...u(body.length), ...body];
	});
	const n = types.length, fn = (takes, gives) => [0x60, ...vec(takes.map(code)), ...vec(gives.map(code))];
	return Uint8Array.from([0, 0x61, 0x73, 0x6D, 1, 0, 0, 0,
		...section(1, vec([...groups, fn([ref(ANY), I32], [I32]), fn([], [ref(ANY), I32, ref(EXN, false)].slice(0, EXCEPTIONS ? 3 : 2)), fn([], [ref(ANY), I32]), fn([ref(ANY), I32], []), fn([], []), fn([ref(EXTERN)], [ref(EXTERN)]), ...functions.map(f => fn(f.takes, [f.gives || I32]))])),
		...section(2, vec([[...text("h"), ...text("c"), 0, ...u(n + COLLECT)], [...text("h"), ...text("e"), 0, ...u(n + ECHO)]])),
		...section(3, vec([...functions.map((_, i) => u(n + FIRST + i)), u(n + HASH)])),
		...section(4, vec([[ANY, 0, TABLE]])),
		...(EXCEPTIONS ? section(13, vec([[0, ...u(n + TAG)]])) : []),
		...section(6, vec([...globals.map(t => [...code(t), 1, ...(concrete(t) && types[t.to].fields && chance(60) ? [0xFB, 1, ...u(t.to)] : t.to === ANY && chance(50) ? [0x41, ...s(below(1000)), 0xFB, 28] : [0xD0, ...heap(t)]), 0x0B]), [I32, 1, 0x41, 0, 0x0B]])),
		...section(7, vec([...functions.slice(0, visible).map((f, i) => [...text("f" + i), 0, ...u(imports + i)])])),
		...section(9, vec([[3, 0, ...vec(Array.from({ length: imports + functions.length }, (_, i) => u(i)))]])),
		...section(12, [1]),
		...section(10, vec([...bodies.map(b => b.bytes), hash()])),
		...section(11, vec([[1, ...vec(Array.from({ length: 64 }, () => [below(128)]))]]))]);
}

const out = [];
const known = {}, h = { c() {}, e: x => x === null ? known : x };
for (let n = 0; n < COUNT; n++) {
	const start = seed(), b = make();
	if (DAMAGE) {
		for (let k = 0; k < 20 && n < COUNT; k++, n++) {
			const d = Uint8Array.from(b);
			for (let i = chance(70) ? 1 : 2; i > 0; i--) { const at = 8 + below(chance(40) ? Math.min(300, d.length - 8) : d.length - 8); d[at] = chance(40) ? d[at] ^ 1 << below(8) : chance(50) ? below(256) : pick([0, 1, 0x0B, 0x40, 0x7F, 0x63, 0x64, 0x6E, 0x6D, 0x6B, 0x6A, 0x70, 0xFB, 0x1A, 0x20]); }
			out.push("D\t" + n + "\t" + base64(d) + "\t" + (WebAssembly.validate(d) ? 1 : 0));
		}
		continue;
	}
	const module = compiled(b, start);
	if (!module) continue;
	const e = new WebAssembly.Instance(module, { h }).exports;
	out.push("G\t" + start + "\t" + base64(b));
	for (let i = 6; i > 0; i--) {
		const k = below(2), takes = functions[k].takes, bits = takes.map(t => t === I32 ? int() : t === I64 ? long() : t === F32 ? f32bits(plainNaN(Math.fround(float()))) : f64bits(plainNaN(float())));
		let r;
		try { r = show(I32, e["f" + k](...bits.map((x, j) => give(takes[j], x)))); } catch (x) { r = reason(x); }
		out.push(["H", "f" + k, bits.join(" "), r].join("\t"));
	}
}
process.stdout.write(out.join("\n") + "\n");
