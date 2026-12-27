// Values between a component and host/ConvertedComponent.cs, for tasks.c, which includes this. What a type is stands here and not in the app: this file walks along the types, and C# reads and writes a list of values that say what they are.
//
// A value is a byte that says what it is, then 8 bytes, the lowest first, then what belongs to it:
//   BOOL 0 or 1. S8 to F64 a number as it stands in a register. CHAR a letter. From C# each whole number is S64.
//   STRING its length, then UTF-8.
//   LIST how many, then each one: also for records, tuples and maps.
//   NUMBERS + one of S8 to F64: how many, then their bytes, as they stand in memory.
//   VARIANT which case, then its name or NOTHING, then its value or NOTHING. From C# the name counts when it is there.
//   OWN, BORROW which thing, and in the upper half the resource. The same + OF_GAME for objects of the game. STREAM its number.
//   NOTHING. From C# also OTHER, for whatever C# itself has to look at: see object().
enum { NOTHING_ = ERROR, OTHER = 30, OF_GAME = 4, NUMBERS = 64 };

// Writes what C# has for the last give() to this place.
static void take(u32 at) { gameAsk(TAKE, at, 0, 0, 0); }
// Something of C#. The value with this number, as they come in what C# says from 0 on, in the place of a resource: gives which one, or -1 when it is none. SAYS: it is wrong, and what the component wants stands at `kind`, `how` >> 4 bytes. CALLS: the number for a call of C#. NEW: the number for a stream or a future (kind) from a component.
static long long object(u32 which, u32 kind, u32 how) { return gameAsk(OBJECT, which, how, kind, 0); }
enum { GIVES_ITS = 0, LENDS_ITS, GIVES, LENDS, STREAMS, SAYS, CALLS, NEW };
// tells() about a stream: these bits, and what was read.
enum { CLOSED = 1, FAILED = 2, GONE = 4 };

// ---- to the game

// spare: the last list that was done with, for the next one.
static u8 *out, *spareList; static u32 outN, outRoom, spareRoom;
static void done(u32 at, u32 room) { if (spareList) { drop_((void *)at, room); return; } spareList = (u8 *)at; spareRoom = room; }
static u8 *more(u32 n) {
	if (n > outRoom - outN) {
		if (n > 1u << 26 || outN > 1u << 26) trap();
		if (!out && n <= spareRoom) { out = spareList; outRoom = spareRoom; spareList = 0; spareRoom = 0; outN = n; return out; }
		u32 room = outRoom * 2 > outN + n ? outRoom * 2 : outN + n + 200;
		u8 *all = make(room);
		__builtin_memcpy(all, out, outN);
		drop_(out, outRoom);
		out = all; outRoom = room;
	}
	outN += n;
	return out + outN - n;
}
static void say(u32 what, u64 x) { u8 *p = more(9); *p = what; __builtin_memcpy(p + 1, &x, 8); }
static u32 here(void) { return base(world()->memory); }
static void sayName(const Type *t, u32 k) { const u32 *n = (const u32 *)t->names + k * 2; if (!t->names) { say(NOTHING_, 0); return; } say(STRING, n[1]); __builtin_memcpy(more(n[1]), (const void *)n[0], n[1]); }

static void sayText(Place a) {
	u32 from = load(&a, 4), encoding = a.side->encoding, wide = encoding ? 2 : 1;
	Place second = part(a, 4, 1);
	u32 n = load(&second, 4), size = 0;
	if (encoding == 2 && n >> 31) { encoding = 1; n &= 0x7FFFFFFF; }
	if (n >> 27) trap();
	u32 bytes = encoding == 1 ? n * 2 : n;
	within(a.side->memory, from, bytes, wide);
	u32 first = base(a.side->memory) + from, end = first + bytes;
	for (u32 at = first; at < end;) {
		if (encoding == 0 && end - at >= 8 && !(load64(at) & 0x8080808080808080)) { at += 8; size += 8; } else if (encoding == 0 && load8(at) < 0x80) { at++; size++; } else size += bytesOf(0, letter(encoding, &at, end));
	}
	say(STRING, size);
	u32 to = here() + (u32)more(size);
	if (encoding == 0) copyBytes(to, first, size); else for (u32 at = first; at < end;) to = storeLetter(0, to, letter(encoding, &at, end));
}

// A place as three numbers is faster than as a struct, which stands in memory.
#define ALL(p) (p).side, (p).at, (p).registers
static void lift(const Type *t, const Side *side, u32 at, u64 *registers, Frame *f);
static void liftMany(const Type *t, Place a, u32 n, Frame *f) {
	if (!t || !isNumber(t->kind)) {
		say(LIST, n);
		for (; n; n--) if (t) { lift(t, ALL(a), f); a = part(a, t->size, t->registers); } else say(NOTHING_, 0);
		return;
	}
	say(NUMBERS + t->kind, n);
	u8 *to = more(n * t->size);
	if (!a.registers) copyBytes(here() + (u32)to, base(a.side->memory) + a.at, n * t->size);
	else for (; n; n--, to += t->size) __builtin_memcpy(to, a.registers++, t->size);
}
static int isShort(const Type *t) { return t->kind == OPTION && t->of[1].type->kind != OPTION; }
static void attach(End *e, u32 number) {
	if (number >= gamesN) {
		u32 n = number + 8; End **all = make(n * 4);
		__builtin_memset(all, 0, n * 4); __builtin_memcpy(all, games, gamesN * 4);
		drop_(games, gamesN * 4);
		games = all; gamesN = n;
	}
	games[number] = e; e->number = number; e->owner = 0;
}
// It is no longer the game's.
static void detach(End *e) { games[e->number] = 0; tells(e->number, GONE, 0); e->number = 0; }

static void lift(const Type *t, const Side *side, u32 at, u64 *registers, Frame *f) {
	Place a = {side, at, registers};
	switch (t->kind) {
	case BOOL: say(BOOL, load(&a, 1) != 0 ); break;
	case CHAR: { u32 c = load(&a, 4); if (!isLetter(c)) trap(); say(CHAR, c); break; }
	case STRING: sayText(a); break;
	case LIST: case MAP: {
		const Type *one = t->of[0].type; Place second = part(a, 4, 1);
		u32 from = load(&a, 4), n = load(&second, 4); u64 bytes = (u64)n * one->size;
		if (bytes >> 26 || n >> 26) trap();
		within(a.side->memory, from, bytes, one->align);
		liftMany(one, (Place){a.side, from, 0}, n, f);
		break;
	}
	case FIXED: liftMany(t->of[0].type, a, t->count, f); break;
	case RECORD: case TUPLE: { say(LIST, t->count); u32 n = 0; for (u32 i = 0; i < t->count; i++) { const Type *one = t->of[i].type; Place p = part(a, t->of[i].at, n); lift(one, ALL(p), f); n += one->registers; } break; }
	case FLAGS: say(U32, (u32)load(&a, t->size) & (~0u >> (32 - t->count))); break;
	case OWN: case BORROW: {
		Inst *from = inst(a.side->inst); u32 k = load(&a, 4), of = world()->of[t->count - 1].game;
		Handle *h = handle(from, k, t->count); u32 thing = h->thing;
		if (t->kind == OWN) { if (h->lentTo || h->lends) trap(); removeHandle(&from->handles, k); }
		else { h->lends++; Loan *l = make(sizeof(Loan)); *l = (Loan){f->loans, from, k}; f->loans = l; }
		say(t->kind + (of ? OF_GAME : 0), thing | (u64)(of ? of : t->count) << 32);
		break;
	}
	case STREAM: case FUTURE: {
		u32 i = a.side->inst, k = load(&a, 4); End *e = held(i, k, END);
		if (!e->isReader || e->isFuture != (t->kind == FUTURE) || e->id != t->count) trap();
		takeAway(i, k, e);
		attach(e, object(0, t->kind == FUTURE, NEW));
		if (!e->other) tells(e->number, CLOSED, 0);
		say(STREAM, e->number);
		break;
	}
	case VARIANT: case ENUM: case OPTION: case RESULT: {
		u32 k = load(&a, t->selector);
		if (k >= t->count) trap();
		const Type *one = t->kind == ENUM ? 0 : t->of[k].type;
		if (!isShort(t)) { say(VARIANT, k); sayName(t, k); }
		a = part(a, t->valueAt, 1);
		if (one) lift(one, ALL(a), f); else say(NOTHING_, 0);
		break;
	}
	default: say(t->kind, load(&a, t->size));
	}
}

// ---- from the game. C# writes these lists itself, so nothing here takes them for wrong. What does not fit the type is wrong, and then lower() gives 1.

static u8 *in, *got; static u32 gotRoom, tag, which; static u64 its;
static void fetch(u32 n) { if (n > gotRoom) { drop_(got, gotRoom); got = make(gotRoom = n + 100); } in = got; which = ~0u; take(here() + (u32)got); }
static void head(void) { tag = *in; __builtin_memcpy(&its, in + 1, 8); in += 9; which++; }
static u32 sizeOf(u32 kind) { return "\0\1\1\2\2\4\4\10\10\4\10"[kind]; }
static u32 no(const char *wants) { u32 n = 0; while (wants[n]) n++; object(which, here() + (u32)wants, SAYS | n << 4); return 1; }
// Over the rest of a value whose head was read.
static void skip(void) {
	if (tag == STRING) in += its;
	else if (tag > NUMBERS) in += its * sizeOf(tag - NUMBERS);
	else if (tag == LIST || tag == VARIANT) for (u64 n = tag == LIST ? its : 2; n; n--) { head(); skip(); }
}
int memcmp(const void *a, const void *b, unsigned long n) { const u8 *x = a, *y = b; for (; n; n--, x++, y++) if (*x != *y) return 1; return 0; }
// Which of the names of a type stands there, or ~0.
static u32 named(const Type *t) {
	const u8 *text = in; const u32 *all = (const u32 *)t->names;
	in += its;
	for (u32 i = 0; i < t->count; i++) if (all && all[i * 2 + 1] == its && !memcmp((const void *)all[i * 2], text, its)) return i;
	return ~0u;
}

static void lowerText(Place b) {
	const Side *s = b.side; u32 n = its, encoding = s->encoding, units = n, small = 1, to, said;
	if (encoding) {
		units = 0;
		for (u32 at = here() + (u32)in, end = at + n; at < end;) { u32 c = letter(0, &at, end); units += bytesOf(1, c) / 2; if (c > 0xFF) small = 0; }
		if (encoding == 2 && !small) encoding = 1;
	}
	said = units | (s->encoding == 2 && !small) << 31;
	u32 bytes = encoding == 1 ? units * 2 : units;
	to = allocate(s, 0, 0, s->encoding ? 2 : 1, bytes);
	u32 at = here() + (u32)in, end = at + n, o = base(s->memory) + to;
	if (!encoding) copyBytes(o, at, n); else while (at < end) o = storeLetter(encoding, o, letter(0, &at, end));
	in += n;
	store(&b, 4, to);
	b = part(b, 4, 1);
	store(&b, 4, said);
}

static u32 lower(const Type *t, const Side *side, u32 at, u64 *registers, Frame *f);
#define lowerNext(t, b, f) (head(), lower(t, ALL(b), f))
// The head of the list was read.
static u32 lowerMany(const Type *t, Place b, u32 n, Frame *f) {
	if (tag == LIST) { for (; n; n--) { if (lowerNext(t, b, f)) return 1; b = part(b, t->size, t->registers); } return 0; }
	u32 kind = tag - NUMBERS, size = sizeOf(kind); const u8 *from = in;
	in += n * size;
	if (!b.registers && isNumber(t->kind)) {
		if (size != t->size || (kind >= F32) != (t->kind >= F32)) return no("a list of other numbers");
		copyBytes(base(b.side->memory) + b.at, here() + (u32)from, n * size);
		return 0;
	}
	for (; n; n--, from += size) {
		its = 0;
		__builtin_memcpy(&its, from, size);
		tag = kind >= F32 ? kind : S64;
		// Each second one has a sign.
		if (tag == S64 && kind & 1) its = (long long)(its << (64 - size * 8)) >> (64 - size * 8);
		if (lower(t, ALL(b), f)) return 1;
		b = part(b, t->size, t->registers);
	}
	return 0;
}

static u32 lowerThing(const Type *t, Place b, Frame *f) {
	u32 me = which, of = world()->of[t->count - 1].game; Inst *to = inst(b.side->inst);
	skip();
	long long it = object(me, of ? of : t->count, (t->kind == BORROW) | (of ? GIVES : 0));
	if (it < 0) return 1;
	u32 thing = it;
	// The component that defines it sees its own number, not a handle.
	if (t->kind == BORROW && !of && world()->of[t->count - 1].home == b.side->inst) { store(&b, 4, thing); return 0; }
	f->borrows += t->kind == BORROW;
	store(&b, 4, addHandle(&to->handles, t->count, thing, t->kind == BORROW ? f : 0));
	return 0;
}
static u32 lowerStream(const Type *t, Place b) {
	u32 me = which, i = b.side->inst;
	skip();
	long long number = object(me, 0, STREAMS);
	if (number < 0) return 1;
	End *e = (u32)number < gamesN ? games[number] : 0;
	// That the game closed the other end already is no reason: whoever reads it hears of it.
	if (!e || !e->isReader || e->isFuture != (t->kind == FUTURE) || e->id != t->count || e->state != IDLE) { which = me; return no("a stream or future of another type, or one that is free,"); }
	detach(e);
	dropBlocks(e);
	e->owner = i + 1;
	store(&b, 4, e->w.index = hold(i, END, e));
	return 0;
}

static u32 lower(const Type *t, const Side *side, u32 at, u64 *registers, Frame *f) {
	Place b = {side, at, registers};
	switch (t->kind) {
	case BOOL: if (tag != BOOL) return no("a bool"); store(&b, 1, its); return 0;
	case F32: { union { float x; u32 bits; } a; union { u64 bits; double x; } d = {its}; if (tag == F32) a.bits = its; else if (tag == F64) a.x = d.x; else if (tag == S64) a.x = (long long)its; else return no("a number"); store(&b, 4, a.bits); return 0; }
	case F64: { union { u32 bits; float x; } a = {its}; union { double x; u64 bits; } d; if (tag == F64) d.bits = its; else if (tag == F32) d.x = a.x; else if (tag == S64) d.x = (long long)its; else return no("a number"); store(&b, 8, d.bits); return 0; }
	case CHAR: if (tag != S64 || its >> 32 || !isLetter(its)) return no("a character"); store(&b, 4, its); return 0;
	case STRING: if (tag != STRING) return no("a string"); lowerText(b); return 0;
	case LIST: case MAP: {
		const Type *one = t->of[0].type; u32 n = its, was = tag; u64 bytes = its * one->size;
		if (tag != LIST && tag < NUMBERS) return no("an array");
		if (its >> 26 || bytes >> 26) return no("less than 64 MB");
		u32 to = allocate(b.side, 0, 0, one->align, bytes);
		tag = was;
		if (lowerMany(one, (Place){b.side, to, 0}, n, f)) return 1;
		store(&b, 4, to);
		b = part(b, 4, 1);
		store(&b, 4, n);
		return 0;
	}
	case FIXED: if (tag != LIST && tag < NUMBERS || its != t->count) return no("a list of another length"); return lowerMany(t->of[0].type, b, its, f);
	case RECORD: case TUPLE: {
		if (tag == NOTHING_) its = 0; else if (tag != LIST) return no("an object[]");
		if (its != t->count) return no("another number of values");
		u32 n = 0;
		for (u32 i = 0; i < t->count; i++) { const Type *one = t->of[i].type; Place p = part(b, t->of[i].at, n); if (lowerNext(one, p, f)) return 1; n += one->registers; }
		return 0;
	}
	case FLAGS: {
		u64 bits = its;
		if (tag == LIST) for (bits = 0; its--;) { u64 left = its; head(); u32 k = tag == STRING ? named(t) : ~0u; if (k == ~0u) return no("names of its flags"); bits |= 1ull << k; its = left; }
		else if (tag != S64) return no("a whole number");
		if (bits >> t->count) return no("only the flags that it has");
		store(&b, t->size, bits);
		return 0;
	}
	case OWN: case BORROW: return lowerThing(t, b, f);
	case STREAM: case FUTURE: return lowerStream(t, b);
	case VARIANT: case ENUM: case OPTION: case RESULT: {
		u32 k = its, isCase = tag == VARIANT, me = which;
		if (isShort(t)) k = tag != NOTHING_;
		else if (isCase) { head(); if (tag == STRING) k = named(t); }
		else if (tag != S64) return no("a Case");
		else if (its >> 32) k = ~0u;
		if (k >= t->count) { which = me; return no("one of its cases"); }
		// What the other cases would use is 0.
		if (b.registers) for (u32 i = 1; i < t->registers; i++) b.registers[i] = 0;
		store(&b, t->selector, k);
		const Type *one = t->kind == ENUM ? 0 : t->of[k].type; b = part(b, t->valueAt, 1);
		if (isShort(t)) return k ? lower(one, ALL(b), f) : 0;
		if (isCase) head(); else tag = NOTHING_;
		if (one) return lower(one, ALL(b), f);
		skip();
		return 0;
	}
	default: {
		// Whole numbers. Each second kind has a sign.
		if (tag != S64) return no("a whole number");
		long long x = its; u32 bits = t->size * 8 - (t->kind & 1);
		if (t->size < 8 && x >> bits && (x >> bits != -1 || !(t->kind & 1))) return no("a number that is not too large");
		store(&b, t->size, x);
		return 0;
	}
	}
}

// ---- calls of the game

EXPORT(takes) u32 takes(Frame *f) {
	const Call *c = f->call; const Type *p = c->params;
	long long n = gives(f->number, 0);
	if (n < 0) return 0;
	fetch(n);
	Place b = {&c->to, 0, f->slots};
	if (p->registers > 16) { f->slots[0] = b.at = allocate(&c->to, 0, 0, p->align, p->size); b.registers = 0; }
	if (!lowerNext(p, b, f)) return 1;
	tells(f->number, WRONG, 0);
	return 0;
}
// Its list stays until tellGame, which may come after the component let go of what is in it. results: how much room it has.
EXPORT(says) u64 says(Frame *f, const Side *of, u64 *given) {
	const Type *r = f->call->result; int inMemory = r->registers > (f->call->flags & TO_ASYNC ? 16 : 1);
	if (inMemory) within(of->memory, *given, r->size, r->align);
	lift(r, of, *given, inMemory ? 0 : given, f);
	u64 all = (u32)out | (u64)outN << 32; f->results = outRoom;
	out = 0; outN = outRoom = 0;
	return all;
}
// A call that runs where C# begins it, of a component without async functions: without a task, for it only ends.
EXPORT(direct) void direct(const Call *c, u32 number) {
	Frame *f = make(sizeof *f); u32 kept = contextNow;
	*f = (Frame){.call = c, .number = number};
	contextNow = 0;
	if (takes(f)) {
		contextNow = 0;
		((void (*)(u64 *))c->run)(f->slots);
		u64 all = c->result ? says(f, &c->to, f->slots) : 0;
		if (f->borrows) trap();
		if (c->after) { Inst *i = inst(c->to.inst); i->cannotLeave = 1; callAfter(c->after, c->result, f->slots[0]); i->cannotLeave = 0; }
		tells(number, DONE_, all ? all + here() : 0);
		if (all) done(all, f->results);
	}
	contextNow = kept;
	drop_(f, sizeof *f);
}

// ---- calls of functions of the game. most: how many registers the caller has.

static __attribute__((noinline)) void sayArguments(Frame *f, u32 most) {
	const Call *c = f->call; const Type *p = c->params; int isLong = p->registers > most;
	f->results = f->slots[isLong ? 1 : p->registers];
	if (isLong) within(c->from.memory, f->slots[0], p->size, p->align);
	lift(p, &c->from, f->slots[0], isLong ? 0 : f->slots, f);
}
static __attribute__((noinline)) void takeAnswer(Frame *f, u32 most) {
	const Call *c = f->call; const Type *r = c->result; int inMemory = most == 4 || r->registers > 1;
	fetch(gives(f->number, 0));
	if (inMemory) within(c->from.memory, f->results, r->size, r->align);
	// C# throws then, for this is a mistake of the game.
	head();
	if (lower(r, &c->from, f->results, inMemory ? 0 : f->slots, f)) tells(f->number, WRONG, 0);
}
// It may stand still in the middle while the game looks for the answer, so it has nothing in memory below the stack pointer: see alone().
EXPORT(asks) void asks(Frame *f, u32 most) {
	const Call *c = f->call;
	f->number = object(0, 0, CALLS);
	sayArguments(f, most);
	u32 at = (u32)out, room = outRoom, n = outN;
	out = 0; outN = outRoom = 0;
	gameAsk(CALL_, f->number, c->run, here() + at | (u64)n << 32, (u32)c);
	done(at, room);
	// The component may have given it up meanwhile.
	if (!f->number) return;
	if (c->result) takeAnswer(f, most);
	tells(f->number, DONE_, 0);
	f->number = 0;
}
// An object of the game is no component's any more.
EXPORT(dropped) void dropped(u32 thing, u32 of) { gameAsk(DROPPED, thing, of, 0, 0); }
// The same for a function that waits where it is called, whatever its type says.
EXPORT(askSlots) u64 *askSlots(const Call *c) { mayLeave(c->from.inst); Frame *f = make(sizeof *f); *f = (Frame){.call = c}; return f->slots; }
EXPORT(askNow) void askNow(u64 *slots) { Frame *f = (Frame *)((u8 *)slots - __builtin_offsetof(Frame, slots)); asks(f, 16); endLoans(f); drop_(f, sizeof *f); }

// ---- streams of the game. Their values stand here, in blocks that end when the game has them, or the component.

// The type of a parameter of a function, or of its result, or the part of it with this number. It has to be a stream or a future, else 0. The highest bit: a future. Without a function: whether none is async. It only looks, so C# may call it at any time.
EXPORT(typed) u32 typed(const Call *c, u32 isResult, u32 i) {
	if (!c) return world()->direct != 0;
	const Type *t = isResult ? c->result : c->params;
	if (!isResult || i != ~0u) t = t && (t->kind == RECORD || t->kind == TUPLE) && i < t->count ? t->of[i].type : 0;
	return !t || t->kind != STREAM && t->kind != FUTURE ? 0 : (u32)t | (t->kind == FUTURE) << 31;
}

// Something came of what the game wants from its end.
EXPORT(came) void came(End *e) {
	// The other end is gone, and nobody asked. A component that gets this end hears of it too.
	if (e->state == IDLE) { e->w.hasEvent = 1; tells(e->number, CLOSED, 0); return; }
	if (!e->isReader && e->other && e->state == COPIES && e->part.done < e->part.count) return;
	u32 how = endEvent(e), n = e->isFuture ? how == 0 : how >> 4, number = e->number;
	u32 what = e->isFuture ? how < 2 : (how & 15) == 1; u64 x = 0;
	if (e->isReader && n) { liftMany(e->type, (Place){e->part.side, e->part.place, 0}, n, 0); x = here() + (u32)out | (u64)outN << 32; }
	outN = 0;
	tells(number, what, x);
	dropBlocks(e);
	if (e->closes) { detach(e); dropEnd(e); }
}

enum { PAIR = HERE + 1, WITH, READ, WRITE, CLOSE, DROP };
EXPORT(acts) void acts(u32 what, u32 number, u32 x) {
	static End *writer; static Side its_;
	if (what == DROP) { giveBack(number, x); return; }
	if (what == PAIR) { const Type *t = (const Type *)(x & ~0u >> 1); End *r = newEnds(t->of[0].type, t->count, t->kind == FUTURE, 0); writer = r->other; attach(r, number); return; }
	if (what == WITH) { attach(writer, number); return; }
	End *e = number < gamesN ? games[number] : 0;
	if (!e) return;
	if (what == CLOSE) {
		// The value of a future lies there until somebody takes it.
		if (e->isFuture && !e->isReader && e->other && e->state == COPIES) { e->closes = 1; return; }
		detach(e);
		dropEnd(e);
		return;
	}
	if (!e->other || e->state != IDLE) return;
	const Type *t = e->type; u32 place = 0, size = t ? t->size : 0;
	its_ = (Side){world()->memory, world()->room, 0, 0};
	if (what == READ) { if (size && x > (1u << 24) / size) x = (1u << 24) / size + 1; if (t) place = gamesRoom(0, 0, t->align, x * size); }
	else {
		long long n = gives(number, 0);
		if (n < 0) return;
		fetch(n);
		head();
		x = its;
		if (its * size >> 26) { no("less than 64 MB"); tells(number, FAILED, 0); return; }
		if (t) { place = gamesRoom(0, 0, t->align, x * size); if (lowerMany(t, (Place){&its_, place, 0}, x, 0)) { keepBlocks(e); dropBlocks(e); tells(number, FAILED, 0); return; } }
	}
	keepBlocks(e);
	e->part.side = &its_; e->part.place = place; e->part.count = x; e->part.done = 0;
	flow(e);
}
