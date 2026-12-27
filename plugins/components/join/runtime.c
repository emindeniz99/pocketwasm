// What a joined module needs while it runs: values on their way from one component to another, the handles of resources, and the context of a call. join.c puts it into a module as a part like the others, and only when something in there uses it.
//
// A place of another component is the number of its memory and a place in it, never an address: each call into a component may ask for memory, and then everything behind it moves.
typedef unsigned char u8; typedef unsigned short u16; typedef unsigned u32; typedef unsigned long long u64;

// join.c writes the instruction itself in place of these. The places are addresses of the one memory.
#define IN(name) __attribute__((import_module("in"), import_name(#name))) extern
IN(load8) u32 load8(u32 at); IN(load16) u32 load16(u32 at); IN(load32) u32 load32(u32 at); IN(load64) u64 load64(u32 at);
IN(store8) void store8(u32 at, u32 x); IN(store16) void store16(u32 at, u32 x); IN(store32) void store32(u32 at, u32 x); IN(store64) void store64(u32 at, u64 x);
IN(copy) void copyBytes(u32 to, u32 from, u32 n);
// Where a memory begins, and its pages.
IN(base) u32 base(u32 memory);
IN(pages) u32 pages(u32 memory);

#define EXPORT(name) __attribute__((export_name(#name)))
#define trap() __builtin_trap()

enum { BOOL, S8, U8, S16, U16, S32, U32, S64, U64, F32, F64, CHAR, STRING, ERROR, LIST, FIXED, MAP, RECORD, TUPLE, FLAGS, VARIANT, ENUM, OPTION, RESULT, OWN, BORROW, STREAM, FUTURE };
// names: for the game, two words for each case or flag, its place and its length.
typedef struct Type { u32 kind, size, align, registers, count, valueAt, selector, names; struct { const struct Type *type; u32 at; } of[]; } Type;
typedef struct { u32 memory, realloc, encoding, inst; } Side;
// The rest is for tasks.c: how both sides call, which type the result is, and the functions that call the function itself with registers from memory, and its callback.
enum { FROM_ASYNC = 1, TO_ASYNC = 2, ASYNC_TYPE = 4, FROM_GAME = 8, TO_GAME = 16, TO_SERVICE = 32 };
typedef struct { const Type *params, *result; Side from, to; u32 after, flags, id, run, callback; } Call;
// memory: the number of its own one. worker: the function that a stack begins with, when there are tasks. The rest are functions of tasks.c and game.c by their place in the table, all of them 0 for a game that knows the functions itself. direct: only when no function is async. Then the call that began last goes on first too. game: for a resource of the game which of its functions hears of the end, from 1 on, or 0.
typedef struct { u32 insts, resources, memory, worker, room, takes, says, asks, acts, came, dropped, tells, direct; struct { u32 home, drop, game; } of[]; } World;

// ---- memory of its own: blocks of powers of two, from 16 bytes on, with a list of free ones for each size

extern u8 __heap_base;
static u8 *top = &__heap_base, *limit;
static void *freed[28];
// join.c puts the words of World and the calls behind the first pages.
static const World *world(void) { return (const World *)pages(~0u); }

static u32 class(u32 bytes) { return bytes <= 16 ? 0 : 28 - __builtin_clz(bytes - 1); }
static void *make(u32 bytes) {
	if (bytes > 1u << 27) trap();
	u32 k = class(bytes);
	void **was = freed[k];
	if (was) { freed[k] = *was; return was; }
	bytes = 16u << k;
	if (!limit) limit = (u8 *)world();
	if ((u32)top + bytes > (u32)limit) {
		u32 at = __builtin_wasm_memory_grow(0, (bytes + 0xFFFF) >> 16);
		if (at == ~0u) trap();
		if (limit != (u8 *)(at << 16)) top = (u8 *)(at << 16);
		limit = (u8 *)((at << 16) + ((bytes + 0xFFFF) & ~0xFFFFu));
	}
	u8 *r = top; top += bytes;
	return r;
}
static void drop_(void *p, u32 bytes) { if (!p) return; void **one = p; u32 k = class(bytes); *one = freed[k]; freed[k] = one; }

// ---- instances and their handles. A free entry has the resource 0.

typedef struct Frame Frame;
typedef struct { u32 resource, thing; Frame *lentTo; u32 lends; } Handle; // lentTo: 0 for one that is owned
typedef struct { Handle *all; u32 n, room, free; } Slots;
typedef struct { Slots handles, threads; u32 cannotLeave, pressure, entering; struct Thread *exclusive; } Inst;
static Inst *insts;
static Inst *inst(u32 i) {
	if (!insts) { u32 n = world()->insts * sizeof(Inst); insts = make(n); __builtin_memset(insts, 0, n); }
	return &insts[i];
}

// Numbers and no Handle: the compiler would put that into memory, see tasks.c.
static u32 addHandle(Slots *i, u32 resource, u32 thing, Frame *lentTo) {
	Handle h = {resource, thing, lentTo, 0};
	if (i->free) { u32 at = i->free; i->free = i->all[at].thing; i->all[at] = h; return at; }
	if (i->n == i->room) {
		u32 room = i->room ? i->room * 2 : 8;
		Handle *all = make(room * sizeof(Handle));
		if (i->n) __builtin_memcpy(all, i->all, i->n * sizeof(Handle)); else i->n = 1;
		drop_(i->all, i->room * sizeof(Handle));
		i->all = all; i->room = room;
	}
	i->all[i->n] = h;
	return i->n++;
}
static Handle *slot(Slots *i, u32 k, u32 resource) { if (k == 0 || k >= i->n || i->all[k].resource != resource) trap(); return &i->all[k]; }
static Handle *handle(Inst *i, u32 k, u32 resource) { return slot(&i->handles, k, resource); }
static void removeHandle(Slots *i, u32 k) { Handle *h = &i->all[k]; h->resource = 0; h->thing = i->free; i->free = k; }

// ---- calls that run, the newest first

typedef struct Loan { struct Loan *next; Inst *inst; u32 handle; } Loan;
// number: what C# calls it.
struct Frame { Frame *up; const Call *call; u32 results, borrows, context, number; Loan *loans; u64 slots[17]; };
static Frame *now;
static u32 contextNow;

EXPORT(context) u32 context(void) { return contextNow; }
EXPORT(setContext) void setContext(u32 x) { contextNow = x; }
EXPORT(reset) void reset(void) { contextNow = 0; }

static void mayLeave(u32 i) { if (inst(i)->cannotLeave) trap(); }


static void within(u32 memory, u32 at, u32 bytes, u32 align) { if (at & (align - 1) || at + (u64)bytes > (u64)pages(memory) << 16) trap(); }

static u32 allocate(const Side *s, u32 old, u32 had, u32 align, u32 bytes) {
	if (!s->realloc) trap();
	// It runs in a task of its own that may not call out.
	Inst *its = inst(s->inst); u32 was = its->cannotLeave, kept = contextNow;
	its->cannotLeave = 1; contextNow = 0;
	u32 at = ((u32 (*)(u32, u32, u32, u32))s->realloc)(old, had, align, bytes);
	its->cannotLeave = was; contextNow = kept;
	within(s->memory, at, bytes, align);
	return at;
}

// ---- values. Where one stands: in memory, or in registers, where each one takes 64 bits as it is.

typedef struct { const Side *side; u32 at; u64 *registers; } Place;
static u64 load(Place *p, u32 bytes) {
	if (p->registers) return *p->registers;
	u32 at = base(p->side->memory) + p->at;
	return bytes == 1 ? load8(at) : bytes == 2 ? load16(at) : bytes == 4 ? load32(at) : load64(at);
}
static void store(Place *p, u32 bytes, u64 x) {
	if (p->registers) { *p->registers = x; return; }
	u32 at = base(p->side->memory) + p->at;
	if (bytes == 1) store8(at, x); else if (bytes == 2) store16(at, x); else if (bytes == 4) store32(at, x); else store64(at, x);
}
static Place part(Place p, u32 at, u32 registers) { return (Place){p.side, p.at + at, p.registers ? p.registers + registers : 0}; }

static int isNumber(u32 kind) { return kind > BOOL && kind < CHAR; }
static int isLetter(u32 c) { return c < 0xD800 || c >= 0xE000 && c < 0x110000; }

// ---- texts. UTF-8 (0), UTF-16 (1), or Latin-1 that can be UTF-16 (2), which says so with the highest bit of its length.

typedef struct { u32 encoding, at, units; } Text; // encoding: 0, 1, or 2 for Latin-1 alone

// The next letter, from an address. Traps for one that is none.
static u32 letter(u32 encoding, u32 *at, u32 end) {
	u32 a = *at, c;
	if (encoding == 2) { *at = a + 1; return load8(a); }
	if (encoding == 1) {
		c = load16(a); a += 2;
		if ((c & 0xF800) == 0xD800) { if (c >= 0xDC00 || a == end) trap(); u32 low = load16(a); if ((low & 0xFC00) != 0xDC00) trap(); a += 2; c = 0x10000 + ((c & 0x3FF) << 10) + (low & 0x3FF); }
		*at = a;
		return c;
	}
	c = load8(a++);
	if (c >= 0x80) {
		u32 more = c >= 0xF0 ? 3 : c >= 0xE0 ? 2 : 1, least = more == 3 ? 0x10000 : more == 2 ? 0x800 : 0x80;
		if (c < 0xC2 || c > 0xF4 || more > end - a) trap();
		c &= 0x3F >> more;
		for (; more; more--) { u32 x = load8(a++); if ((x & 0xC0) != 0x80) trap(); c = c << 6 | (x & 0x3F); }
		if (c < least || !isLetter(c)) trap();
	}
	*at = a;
	return c;
}
static u32 bytesOf(u32 encoding, u32 c) { return encoding == 2 ? 1 : encoding == 1 ? c > 0xFFFF ? 4 : 2 : c < 0x80 ? 1 : c < 0x800 ? 2 : c < 0x10000 ? 3 : 4; }
static u32 storeLetter(u32 encoding, u32 at, u32 c) {
	if (encoding == 2 || encoding == 0 && c < 0x80) { store8(at, c); return at + 1; }
	if (encoding == 1) { if (c > 0xFFFF) { store16(at, (c >> 10) + 0xD7C0); at += 2; c = 0xDC00 | (c & 0x3FF); } store16(at, c); return at + 2; }
	if (c < 0x800) store8(at++, 0xC0 | c >> 6);
	else { if (c < 0x10000) store8(at++, 0xE0 | c >> 12); else { store8(at++, 0xF0 | c >> 18); store8(at++, 0x80 | (c >> 12 & 63)); } store8(at++, 0x80 | (c >> 6 & 63)); }
	store8(at++, 0x80 | (c & 63));
	return at;
}

static void copyText(Place a, Place b) {
	const Side *s = a.side, *t = b.side;
	u32 from = load(&a, 4), n, encoding = s->encoding, units;
	Place second = part(a, 4, 1);
	n = units = load(&second, 4);
	if (encoding == 2 && n >> 31) { encoding = 1; units = n &= 0x7FFFFFFF; }
	if (n >= 1u << (encoding == 1 ? 27 : 28)) trap();
	u32 bytes = encoding == 1 ? n * 2 : n;
	within(s->memory, from, bytes, s->encoding ? 2 : 1);
	// What it takes on the other side, for each letter was looked at.
	u32 at = base(s->memory) + from, end = at + bytes, utf8 = 0, utf16 = 0; int small = 1;
	while (at < end) {
		if (encoding == 0 && end - at >= 8 && !(load64(at) & 0x8080808080808080)) { at += 8; utf8 += 8; utf16 += 16; continue; }
		u32 c = letter(encoding, &at, end);
		utf8 += bytesOf(0, c); utf16 += bytesOf(1, c); if (c > 0xFF) small = 0;
	}
	// The standard says how often a component is asked for memory and for how much, because it can see that.
	u32 to, as = t->encoding, size, said;
	if (as == 0) {
		size = said = utf8;
		to = allocate(t, 0, 0, 1, units);
		if (encoding != 0 && size > units) {
			u32 most = units * (encoding == 2 ? 2 : 3);
			to = allocate(t, to, units, 1, most);
			if (most > size) to = allocate(t, to, most, 1, size);
		}
	} else if (as == 1) {
		size = utf16; said = size / 2;
		to = allocate(t, 0, 0, 2, units * 2);
		if (size < units * 2) to = allocate(t, to, units * 2, 2, size);
	} else {
		// One that came as two bytes for each letter is taken for one that needs them.
		int wasLarge = s->encoding == 2 && encoding == 1;
		u32 first = wasLarge ? units * 2 : units;
		to = allocate(t, 0, 0, 2, first);
		if (!small) as = 1;
		if (!small && !wasLarge) to = allocate(t, to, units, 2, first = units * 2);
		size = small ? utf16 / 2 : utf16;
		if (size < first) to = allocate(t, to, first, 2, size);
		said = small ? size : size / 2 | 0x80000000;
	}
	at = base(s->memory) + from; end = at + bytes;
	u32 out = base(t->memory) + to;
	if (as == encoding) copyBytes(out, at, bytes);
	else while (at < end) out = storeLetter(as, out, letter(encoding, &at, end));
	store(&b, 4, to);
	second = part(b, 4, 1);
	store(&second, 4, said);
}

// ---- handles

// A destructor cannot stand still.
static void hush(u32 more);
static void giveBack(u32 resource, u32 thing) {
	u32 f = world()->of[resource - 1].drop;
	u32 kept = contextNow;
	contextNow = 0;
	hush(1);
	if (f) ((void (*)(u32))f)(thing);
	else if (world()->of[resource - 1].game) ((void (*)(u32, u32))world()->dropped)(thing, world()->of[resource - 1].game);
	hush(-1);
	contextNow = kept;
}

static void copyHandle(const Type *t, Place a, Place b, Frame *lends, Frame *borrows) {
	Inst *from = inst(a.side->inst), *to = inst(b.side->inst);
	u32 k = load(&a, 4);
	Handle *h = handle(from, k, t->count);
	u32 thing = h->thing;
	if (t->kind == OWN) {
		if (h->lentTo || h->lends) trap();
		removeHandle(&from->handles, k);
		store(&b, 4, addHandle(&to->handles, t->count, thing, 0));
		return;
	}
	h->lends++;
	Loan *l = make(sizeof(Loan));
	*l = (Loan){lends->loans, from, k}; lends->loans = l;
	// The component that defines it sees its own number, not a handle.
	if (world()->of[t->count - 1].home == b.side->inst) { store(&b, 4, thing); return; }
	borrows->borrows++;
	store(&b, 4, addHandle(&to->handles, t->count, thing, borrows));
}

EXPORT(give) u32 give(u32 i, u32 resource, u32 thing) { mayLeave(i); return addHandle(&inst(i)->handles, resource, thing, 0); }
EXPORT(thing) u32 thing(u32 i, u32 resource, u32 k) { return handle(inst(i), k, resource)->thing; }
EXPORT(drop) void drop(u32 i, u32 resource, u32 k) {
	mayLeave(i);
	Handle h = *handle(inst(i), k, resource);
	if (h.lends) trap();
	removeHandle(&inst(i)->handles, k);
	if (h.lentTo) h.lentTo->borrows--; else giveBack(resource, h.thing);
}

// ---- one value from here to there

static void copy(const Type *t, Place a, Place b, Frame *f);
static void copyEnd(const Type *t, Place a, Place b);
static void copyFault(Place a, Place b);

static void copyMany(const Type *t, Place a, Place b, u32 n, Frame *f) {
	if (isNumber(t->kind) && !a.registers && !b.registers) { copyBytes(base(b.side->memory) + b.at, base(a.side->memory) + a.at, n * t->size); return; }
	for (; n; n--) { copy(t, a, b, f); a = part(a, t->size, t->registers); b = part(b, t->size, t->registers); }
}

static void copy(const Type *t, Place a, Place b, Frame *f) {
	switch (t->kind) {
	case BOOL: { u32 x = load(&a, 1); store(&b, 1, x != 0); break; }
	case S8: store(&b, 1, (u32)(signed char)load(&a, 1)); break;
	case U8: store(&b, 1, (u8)load(&a, 1)); break;
	case S16: store(&b, 2, (u32)(short)load(&a, 2)); break;
	case U16: store(&b, 2, (u16)load(&a, 2)); break;
	case S32: case U32: case F32: store(&b, 4, (u32)load(&a, 4)); break;
	case S64: case U64: case F64: store(&b, 8, load(&a, 8)); break;
	case CHAR: { u32 c = load(&a, 4); if (!isLetter(c)) trap(); store(&b, 4, c); break; }
	case STRING: copyText(a, b); break;
	case LIST: case MAP: {
		const Type *one = t->of[0].type;
		Place second = part(a, 4, 1);
		u32 from = load(&a, 4), n = load(&second, 4);
		u64 bytes = (u64)n * one->size;
		if (bytes >> 28 || n >> 28) trap();
		within(a.side->memory, from, bytes, one->align);
		u32 to = allocate(b.side, 0, 0, one->align, bytes);
		copyMany(one, (Place){a.side, from, 0}, (Place){b.side, to, 0}, n, f);
		store(&b, 4, to);
		second = part(b, 4, 1);
		store(&second, 4, n);
		break;
	}
	case FIXED: copyMany(t->of[0].type, a, b, t->count, f); break;
	case RECORD: case TUPLE: { u32 at = 0; for (u32 i = 0; i < t->count; i++) { const Type *one = t->of[i].type; copy(one, part(a, t->of[i].at, at), part(b, t->of[i].at, at), f); at += one->registers; } break; }
	case FLAGS: store(&b, t->size, (u32)load(&a, t->size) & (~0u >> (32 - t->count))); break;
	case OWN: case BORROW: copyHandle(t, a, b, f, f); break;
	case STREAM: case FUTURE: copyEnd(t, a, b); break;
	case ERROR: copyFault(a, b); break;
	default: {
		u32 k = load(&a, t->selector);
		if (k >= t->count) trap();
		const Type *one = t->kind == ENUM ? 0 : t->of[k].type;
		// What the other cases would use is 0.
		if (b.registers) for (u32 i = 1; i < t->registers; i++) b.registers[i] = 0;
		store(&b, t->selector, k);
		if (one) copy(one, part(a, t->valueAt, 1), part(b, t->valueAt, 1), f);
	}
	}
}

// ---- a call from one component to another. The glue asks for a frame, puts the registers there, says enter, takes those for the other side, calls, puts the result there and says leave.

EXPORT(begin) u64 *begin(const Call *c) {
	mayLeave(c->from.inst);
	Frame *f = make(sizeof(Frame));
	*f = (Frame){.up = now, .call = c, .context = contextNow};
	now = f;
	return f->slots;
}

// most: how many registers the caller has for them.
static __attribute__((noinline)) void enterFrame(Frame *f, u32 most) {
	const Call *c = f->call; const Type *t = c->params;
	u64 given[17];
	__builtin_memcpy(given, f->slots, sizeof given);
	int isLong = t->registers > most;
	f->results = given[isLong ? 1 : t->registers];
	Place a = {&c->from, 0, given}, b = {&c->to, 0, f->slots};
	if (isLong) {
		within(c->from.memory, given[0], t->size, t->align);
		a = (Place){&c->from, given[0], 0};
	}
	if (t->registers > 16) {
		u32 to = allocate(&c->to, 0, 0, t->align, t->size);
		b = (Place){&c->to, to, 0};
		f->slots[0] = to;
	}
	copy(t, a, b, f);
}
EXPORT(enter) void enter(void) { enterFrame(now, 16); contextNow = 0; }

// It takes what the function gave, in the type that this has as a register.
static void callAfter(u32 f, const Type *t, u64 given) {
	while (t && t->registers == 1 && (t->kind == RECORD || t->kind == TUPLE || t->kind == FIXED)) t = t->of[0].type;
	if (!t) ((void (*)(void))f)();
	else if (t->registers > 1) ((void (*)(u32))f)(given);
	else if (t->kind == S64 || t->kind == U64) ((void (*)(u64))f)(given);
	else if (t->kind == F32) { union { u32 bits; float x; } as = {given}; ((void (*)(float))f)(as.x); }
	else if (t->kind == F64) { union { u64 bits; double x; } as = {given}; ((void (*)(double))f)(as.x); }
	else ((void (*)(u32))f)(given);
}

static void endLoans(Frame *f) { while (f->loans) { Loan *l = f->loans; l->inst->handles.all[l->handle].lends--; f->loans = l->next; drop_(l, sizeof(Loan)); } }

EXPORT(leave) void leave(void) {
	Frame *f = now; const Call *c = f->call; const Type *t = c->result;
	u64 given = f->slots[0]; u32 raw = given;
	if (f->borrows) trap();
	if (t) {
		int isLong = t->registers > 1;
		if (isLong) { within(c->to.memory, raw, t->size, t->align); within(c->from.memory, f->results, t->size, t->align); }
		copy(t, (Place){&c->to, raw, isLong ? 0 : &given}, (Place){&c->from, f->results, isLong ? 0 : f->slots}, f);
	}
	endLoans(f);
	if (c->after) { Inst *i = inst(c->to.inst); i->cannotLeave = 1; callAfter(c->after, t, given); i->cannotLeave = 0; }
	contextNow = f->context;
	now = f->up;
	// Its registers are read once more, before anybody else can ask for a frame.
	drop_(f, sizeof(Frame));
}

#include "tasks.c"
