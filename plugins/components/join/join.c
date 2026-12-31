// Makes one ordinary module of a component and the plugins that it needs, on the device or on the way to it, for games without a loader for components. README.md says how to call it and what it refuses.
//
// It goes through the definitions of a component one by one, as src/PocketWasm.Components/Scope.cs does, and makes a list of the core modules that would run and of the functions between them. Then it writes all of them as one module: one list of functions, one table after the other, and one memory. The memory of the program starts at 0, so its places are those that the game sees. Those of the plugins stand behind it and move when it grows. runtime.c copies values between them and keeps handles. It is a module like the others and only there when something needs it.
//
// A wrong file ends in fail. What gets through with a wrong type in it ends in a wrong module, and the engine checks that before it runs.
#include <stdint.h>
#include <stddef.h>
#include <stdarg.h>
typedef uint8_t u8; typedef uint32_t u32; typedef int64_t i64; typedef uint64_t u64;
#include "runtime.wasm.h"

// ---- memory: everything stays until the tool ends. New memory is 0.

extern u8 __heap_base;
static u8 *top = &__heap_base;
static void *make(u32 bytes) {
	u8 *r = (u8 *)(((uintptr_t)top + 7) & -8);
	u32 room = (u32)__builtin_wasm_memory_size(0) << 16;
	if (bytes > 1u << 30) __builtin_trap();
	if ((u32)r + bytes > room && __builtin_wasm_memory_grow(0, ((u32)r + bytes - room + 0xFFFF >> 16) + 15) == (size_t)-1) __builtin_trap();
	top = r + bytes;
	return r;
}
#define NEW(type) ((type *)make(sizeof(type)))
__attribute__((export_name("room"))) void *roomFor(u32 bytes) { return make(bytes); }

typedef struct { const u8 *p; u32 n; } Name;
static u32 length(const char *s) { u32 n = 0; while (s[n]) n++; return n; }
static Name name(const char *s) { return (Name){(const u8 *)s, length(s)}; }
static int begins(Name n, const char *with);
static int same(Name a, Name b) { return a.n == b.n && __builtin_memcmp(a.p, b.p, a.n) == 0; }
int memcmp(const void *a, const void *b, size_t n) { const u8 *x = a, *y = b; for (; n; n--, x++, y++) if (*x != *y) return *x - *y; return 0; }

// Why it ended. C# reads it after the trap.
static Name said;
__attribute__((export_name("said"))) Name *whySaid(void) { return &said; }
static Name both(Name a, Name b) { u8 *p = make(a.n + b.n); __builtin_memcpy(p, a.p, a.n); __builtin_memcpy(p + a.n, b.p, b.n); return (Name){p, a.n + b.n}; }
static _Noreturn void failFor(const char *why, Name what) { if (what.n > 200) what.n = 200; said = both(name(why), what); __builtin_trap(); }
static _Noreturn void fail(const char *why) { said = name(why); __builtin_trap(); }

typedef struct { void **at; u32 n, room; } List;
static void push(List *l, void *one) {
	if (l->n == l->room) { void **more = make((l->room = l->room * 2 + 4) * sizeof(void *)); __builtin_memcpy(more, l->at, l->n * sizeof(void *)); l->at = more; }
	l->at[l->n++] = one;
}
static void *get(List *l, u32 i, const char *what) { if (i >= l->n) failFor("no such number: ", name(what)); return l->at[i]; }

typedef struct { u8 *p; u32 n, room; } Out;
static void put(Out *o, const void *p, u32 n) {
	if (n > o->room - o->n) { u8 *more = make(o->room = (o->n + n) * 2 + 32); __builtin_memcpy(more, o->p, o->n); o->p = more; }
	__builtin_memcpy(o->p + o->n, p, n); o->n += n;
}
static void byte(Out *o, int b) { u8 x = b; put(o, &x, 1); }
static void num(Out *o, u32 x) { while (x > 127) { byte(o, x | 128); x >>= 7; } byte(o, x); }
static void sig(Out *o, i64 x) { for (;;) { int b = x & 127; x >>= 7; if (x == 0 && !(b & 64) || x == -1 && b & 64) { byte(o, b); return; } byte(o, b | 128); } }
static void text(Out *o, Name n) { num(o, n.n); put(o, n.p, n.n); }
static void sized(Out *o, Out *what) { num(o, what->n); put(o, what->p, what->n); }
static void section(Out *o, int id, u32 count, Out *what) { if (!count) return; Out all = {0}; num(&all, count); put(&all, what->p, what->n); byte(o, id); sized(o, &all); }

// ---- reading

typedef struct { const u8 *p, *end; } R;
static int B(R *r) { if (r->p >= r->end) fail("the file ends too early"); return *r->p++; }
static u64 leb(R *r, int bits, int isSigned) {
	u64 x = 0;
	for (int at = 0;; at += 7) {
		int b = B(r);
		if (at >= bits) fail("a number is too long");
		x |= (u64)(b & 127) << at;
		if (!(b & 128)) return isSigned && b & 64 && at + 7 < 64 ? x | ~0ull << (at + 7) : x;
	}
}
static u32 U(R *r) { u64 x = leb(r, 32, 0); if (x >> 32) fail("a number is too large"); return x; }
static i64 S(R *r, int bits) { return leb(r, bits, 1); }
// How many follow, each at least one byte.
static u32 C(R *r) { u32 n = U(r); if (n > r->end - r->p) fail("the file ends too early"); return n; }
static R part(R *r, u32 n) { if (n > r->end - r->p) fail("the file ends too early"); R x = {r->p, r->p + n}; r->p += n; return x; }
static Name N(R *r) { u32 n = U(r); R x = part(r, n); return (Name){x.p, n}; }
static int most(R *r, int limit, const char *what) { int b = B(r); if (b > limit) failFor("unknown byte for ", name(what)); return b; }

// ---- core modules

// The type of a function: what it takes, then what it gives.
typedef struct { u32 takes, gives, number, isUsed; u8 *types; } Sig;
static List sigs;
// Both this and the names of a Bag are looked for by a hash: a file can have 100,000 of them.
static u32 hash(const u8 *p, u32 n) { u32 h = n; for (; n; n--) h = (h ^ *p++) * 0x01000193; return h ^ h >> 15; }
static u32 roomy(u32 n) { u32 slots = 64; while (slots < n * 4) slots *= 2; return slots; }
static u32 *sigIndex, sigSlots;
static u32 *sigSlot(const u8 *types, u32 takes, u32 gives) {
	for (u32 k = hash(types, takes + gives);; k++) { u32 *at = &sigIndex[k & sigSlots - 1]; if (!*at) return at; Sig *s = sigs.at[*at - 1]; if (s->takes == takes && s->gives == gives && memcmp(s->types, types, takes + gives) == 0) return at; }
}
static Sig *sigOf(const u8 *types, u32 takes, u32 gives) {
	if (sigs.n * 2 >= sigSlots) { sigIndex = make((sigSlots = roomy(sigs.n + 1)) * 4); for (u32 i = 0; i < sigs.n; i++) { Sig *s = sigs.at[i]; *sigSlot(s->types, s->takes, s->gives) = i + 1; } }
	u32 *at = sigSlot(types, takes, gives);
	if (*at) return sigs.at[*at - 1];
	Sig *s = NEW(Sig);
	s->takes = takes; s->gives = gives; s->number = sigs.n; s->types = make(takes + gives);
	__builtin_memcpy(s->types, types, takes + gives);
	push(&sigs, s);
	*at = sigs.n;
	return s;
}
static u8 valueType(R *r) { int b = B(r); if (b < 0x6F || b > 0x7F || b > 0x70 && b < 0x7B) fail("garbage collection and typed references are not known here"); return b; }
// "ii:l"
static u8 letter(char c) { return c == 'i' ? 0x7F : c == 'l' ? 0x7E : c == 'f' ? 0x7D : 0x7C; }
static Sig *sigFor(const char *s) { u8 t[64]; u32 n = 0, takes = 0; for (; *s; s++) if (*s == ':') takes = n; else t[n++] = letter(*s); return sigOf(t, takes, n - takes); }

enum { FUNC, TABLE, MEMORY, GLOBAL, TAG };
typedef struct { Name module, name; u8 kind; u32 index; } Port;
typedef struct { R sections[14]; List sigs, imports, exports, bodies; u32 imported[5], count[5]; Sig **types; u32 start, data, elements; u32 *pages; } Module;

static void limits(R *r, u32 *min, u32 *max) {
	int f = B(r);
	if (f > 1) fail("memories that are shared, or whose places have 64 bits, are not known here");
	*min = U(r); *max = f ? U(r) : ~0u;
}

static Module *readModule(R r) {
	Module *m = NEW(Module);
	if (r.end - r.p < 8 || memcmp(r.p, "\0asm\1\0\0", 8)) fail("a module does not begin like one");
	r.p += 8; m->start = ~0u;
	while (r.p < r.end) {
		int id = B(&r);
		u32 n = U(&r); R x = part(&r, n);
		if (id == 0) continue;
		if (id > 13 || m->sections[id].p) fail("a module has an unknown section, or one twice");
		m->sections[id] = x;
	}
	#define EACH(id) x = m->sections[id]; for (u32 n = x.p ? C(&x) : 0, i = 0; i < n; i++)
	R x;
	EACH(1) {
		if (B(&x) != 0x60) fail("garbage collection and typed references are not known here");
		Out t = {0}; u32 takes = C(&x);
		for (u32 k = 0; k < takes; k++) byte(&t, valueType(&x));
		u32 gives = C(&x);
		for (u32 k = 0; k < gives; k++) byte(&t, valueType(&x));
		push(&m->sigs, sigOf(t.p, takes, gives));
	}
	Out memories = {0};
	List types = {0};
	EACH(2) {
		Port *p = NEW(Port); u32 low, high;
		p->module = N(&x); p->name = N(&x); p->kind = most(&x, 4, "an import of a module"); p->index = 0;
		if (p->kind == FUNC) push(&types, get(&m->sigs, U(&x), "type"));
		else if (p->kind == TABLE) { valueType(&x); limits(&x, &low, &high); }
		else if (p->kind == MEMORY) limits(&x, &low, &high);
		else if (p->kind == GLOBAL) { p->index = valueType(&x) << 1; p->index |= B(&x); }
		else { B(&x); p->index = ((Sig *)get(&m->sigs, U(&x), "type"))->number; }
		m->imported[p->kind]++;
		push(&m->imports, p);
	}
	EACH(3) push(&types, get(&m->sigs, U(&x), "type"));
	m->types = (Sig **)types.at; m->count[FUNC] = types.n;
	EACH(5) { u32 at[2]; limits(&x, at, at + 1); if (at[0] > 65536) fail("a memory is too large"); put(&memories, at, 8); }
	m->pages = (u32 *)memories.p;
	static const u8 own[5] = {0, 4, 5, 6, 13};
	for (int k = 1; k < 5; k++) { x = m->sections[own[k]]; m->count[k] = m->imported[k] + (x.p ? U(&x) : 0); if (m->count[k] > 100000) fail("a module has too many parts"); }
	EACH(7) {
		Port *p = NEW(Port);
		p->name = N(&x); p->kind = most(&x, 4, "an export of a module"); p->index = U(&x);
		if (p->index >= m->count[p->kind]) fail("a module exports what it does not have");
		push(&m->exports, p);
	}
	if (m->sections[8].p) { x = m->sections[8]; m->start = U(&x); if (m->start >= types.n) fail("no such start function"); }
	if (m->sections[9].p) { x = m->sections[9]; m->elements = C(&x); }
	EACH(10) { u32 n = U(&x); R *body = NEW(R); *body = part(&x, n); push(&m->bodies, body); }
	if (m->bodies.n != types.n - m->imported[FUNC]) fail("a module has functions without code");
	if (m->sections[11].p) { x = m->sections[11]; m->data = C(&x); }
	return m;
}

// ---- types of components. The first thirteen in the order of their bytes in a file, from 0x7F down.

enum { BOOL, S8, U8, S16, U16, S32, U32, S64, U64, F32, F64, CHAR, STRING, ERROR, LIST, FIXED, MAP, RECORD, TUPLE, FLAGS, VARIANT, ENUM, OPTION, RESULT, OWN, BORROW, STREAM, FUTURE, RESOURCE, FUNCTION, INSTANCE, OTHER };
#define FLAT 16

struct Scope; struct Inst; struct Ref;
typedef struct Resource { struct Inst *home; struct Ref *drop; u32 number; int isGames; Name interface, name; struct Inst *user; int isShared; u32 door; } Resource;
typedef struct { List names, things; u32 *index, slots, indexed; R told; } Bag; // told: of an instance, its declarations in the file
typedef struct Type {
	u8 kind, isAsync, hasPlace, flats; // flats: how many registers, one more than FLAT for any number above it
	List of; Name *names; u32 count; // fields, cases, parameters
	struct Type *result; u32 length; Resource *resource;
	u32 size, align, valueAt, selector; char flat[FLAT + 2];
	Bag *exports; const u8 *from, *to; struct Scope *in; // of an instance: where it is told, so that each instance gets resources of its own
	u32 described, hasHandle, hasBorrow, deep, isUsed, owns, hasStream, id; struct Inst *seen;
} Type;

static u32 up(u32 at, u32 align) { return (at + align - 1) & -align; }
static void flatten(Type *t, const char *more) { while (*more && t->flats <= FLAT) t->flat[t->flats++] = *more++; }
static char joined(char a, char b) { return a == b ? a : (a == 'i' || a == 'f') && (b == 'i' || b == 'f') ? 'i' : 'l'; }

static void layout(Type *t) {
	u64 size = 4; u32 align = 4;
	Type **of = (Type **)t->of.at;
	t->hasHandle = t->kind == OWN || t->kind == BORROW; t->hasBorrow = t->kind == BORROW; t->deep = 1; t->hasStream = t->kind == STREAM || t->kind == FUTURE || t->kind == ERROR;
	// The values of a stream cross later, with options of their own.
	for (u32 i = 0; i < t->of.n; i++) if (of[i]) { t->hasPlace |= of[i]->hasPlace && !t->hasStream; t->hasHandle |= of[i]->hasHandle; t->hasBorrow |= of[i]->hasBorrow; t->hasStream |= of[i]->hasStream; if (of[i]->deep >= t->deep) t->deep = of[i]->deep + 1; }
	// C# goes down one call for each, on the stack of its thread. The loader has the same limit.
	if (t->deep > 100) fail("types inside of types, too deep");
	switch (t->kind) {
	case BOOL: case S8: case U8: size = align = 1; flatten(t, "i"); break;
	case S16: case U16: size = align = 2; flatten(t, "i"); break;
	case S64: case U64: size = align = 8; flatten(t, "l"); break;
	case F32: flatten(t, "f"); break;
	case F64: size = align = 8; flatten(t, "d"); break;
	case STRING: case LIST: case MAP: size = 8; t->hasPlace = 1; flatten(t, "ii"); break;
	case FLAGS: size = align = t->count <= 8 ? 1 : t->count <= 16 ? 2 : 4; flatten(t, "i"); break;
	case FIXED: size = (u64)t->length * of[0]->size; align = of[0]->align; for (u32 i = 0; i < t->length && t->flats <= FLAT && of[0]->flats; i++) flatten(t, of[0]->flat); break;
	case RECORD: case TUPLE:
		size = 0; align = 1;
		for (u32 i = 0; i < t->of.n; i++) { if (of[i]->align > align) align = of[i]->align; size = up(size, of[i]->align) + of[i]->size; if (size >> 28) break; flatten(t, of[i]->flat); }
		size = up(size, align);
		break;
	case VARIANT: case ENUM: case OPTION: case RESULT: {
		u32 n = 0; size = 0; align = 1;
		t->selector = t->count <= 256 ? 1 : t->count <= 65536 ? 2 : 4;
		t->flat[0] = 'i';
		for (u32 i = 0; i < t->of.n; i++) if (of[i]) {
			if (of[i]->size > size) size = of[i]->size;
			if (of[i]->align > align) align = of[i]->align;
			for (u32 k = 0; k < of[i]->flats && k < FLAT; k++) t->flat[k + 1] = k < n ? joined(t->flat[k + 1], of[i]->flat[k]) : (n = k + 1, of[i]->flat[k]);
		}
		t->flats = n + 1; t->valueAt = up(t->selector, align);
		if (t->selector > align) align = t->selector;
		size = up(t->valueAt + size, align);
		break;
	}
	default: flatten(t, "i"); break;
	}
	// A pair of a map: only what somebody writes down has a limit.
	if (size >> 28 && !(t->kind == TUPLE && t->length)) fail("a type is too large");
	t->size = size; t->align = align;
}

static Type *typeOf(int kind) { Type *t = NEW(Type); t->kind = kind; return t; }
static Type *simple(int kind) { static Type *all[ERROR + 1]; if (!all[kind]) layout(all[kind] = typeOf(kind)); return all[kind]; }

// ---- what will run

typedef struct Inst { u32 number, isLive, isNumbered; List parts; } Inst;
typedef struct Part { Module *m; Inst *inst; struct Ref **items[5]; u32 firstData, firstElement, isLive, waits; } Part; // waits: its segments are written by code, after the start function of a part before it

typedef struct { u8 encoding, isAsync; struct Ref *memory, *realloc, *after, *callback; } Options;
// A function of a component, or one of the game.
typedef struct { Type *type; struct Ref *callee; Options *o; Inst *inst; Name interface, name; struct Ref *runs; int isDoor; } Func;
// One that a module imports: for each memory that its places can be in, for the game has to know which.
typedef struct { Func *f; Options *o; Inst *inst; Name name; u32 number; int isPlain; Sig *sig; } Game;

// A function that the tool writes. INLINE: one of the instructions at `number`, for runtime.c.
// For tasks.c. RUNS: calls a function with registers from a place, the first argument. SPAWNS: one of a table by its place. BUILTIN and RETURNS: see builtin().
// ASKS: calls a function of the game with a list of values, see game.c.
enum { GAMES, ASKS, CALLS, CONSTANT, INLINE, WHERE, GROWS, ENTRY, GOES, STARTS, RUNS, SPAWNS, BUILTIN, RETURNS };
#define NONE ~1u
typedef struct { u8 what, form, isReader; Type *flow; Func *f; Options *o; Inst *inst; const char *calls; u32 constants[2], number; struct Ref *ref; Game *game; } Helper;

// A function, table, memory, global or tag, whoever has it.
typedef struct Ref { u8 kind, isUsed; Part *part; u32 index; Helper *helper; Sig *sig; u32 number; } Ref;

enum { TYPE = TAG + 1, MODULE, COREINSTANCE, FUNCS, TYPES, COMPONENT, INSTANCES, SORTS }; // after the five of core modules
typedef struct { u32 sort; void *is; } Thing;
typedef struct { R file; struct Scope *outer; } Closure;
typedef struct Scope { List spaces[SORTS]; struct Scope *outer; Inst *inst; Bag *arguments, *exports; struct File *file; } Scope;

static Thing *find(Bag *b, Name n) {
	List *all = &b->names;
	if (all->n < 16) { for (u32 i = 0; i < all->n; i++) if (same(*(Name *)all->at[i], n)) return b->things.at[i]; return 0; }
	if (all->n * 2 > b->slots) { b->index = make((b->slots = roomy(all->n)) * 4); b->indexed = 0; }
	#define SLOT(of) u32 k = hash(of.p, of.n) & b->slots - 1; while (b->index[k] && !same(*(Name *)all->at[b->index[k] - 1], of)) k = k + 1 & b->slots - 1;
	while (b->indexed < all->n) { Name own = *(Name *)all->at[b->indexed++]; SLOT(own) if (!b->index[k]) b->index[k] = b->indexed; }
	SLOT(n)
	return b->index[k] ? b->things.at[b->index[k] - 1] : 0;
}
static Thing *thing(u32 sort, void *is) { Thing *t = NEW(Thing); t->sort = sort; t->is = is; return t; }
static void name_(Bag *b, Name n, Thing *t) { Name *own = NEW(Name); *own = n; push(&b->names, own); push(&b->things, t); }
static void add(Scope *s, Thing *t) { push(&s->spaces[t->sort], t); }
static const char *const sorts[] = {"core function", "table", "memory", "global", "tag", "core type", "module", "core instance", "function", "type", "component", "instance"};
static Thing *at(Scope *s, u32 sort, u32 i) { return get(&s->spaces[sort], i, sorts[sort]); }
static void *next(Scope *s, R *r, u32 sort) { return at(s, sort, U(r))->is; }

static List parts;
static Ref *helperOf(Helper h, Sig *s) { Ref *r = NEW(Ref); r->helper = NEW(Helper); *r->helper = h; r->sig = s; return r; }

static Bag *instantiate(Module *m, Bag *arguments, Inst *inst) {
	Part *p = NEW(Part);
	u32 have[5] = {0};
	p->m = m; p->inst = inst;
	push(&parts, p); push(&inst->parts, p);
	for (int k = 0; k < 5; k++) p->items[k] = make(m->count[k] * sizeof(Ref *));
	for (u32 i = 0; i < m->imports.n; i++) {
		Port *want = m->imports.at[i];
		Thing *from = find(arguments, want->module), *one = from ? find(from->is, want->name) : 0;
		if (!one || one->sort != want->kind) failFor("nothing gives a module ", want->name);
		Ref *r = one->is;
		if (want->kind == FUNC && r->sig != m->types[have[FUNC]]) failFor("a module gets a function of another type: ", want->name);
		p->items[want->kind][have[want->kind]++] = r;
	}
	Bag *b = NEW(Bag);
	for (int k = 0; k < 5; k++) for (u32 i = have[k]; i < m->count[k]; i++) { Ref *r = p->items[k][i] = NEW(Ref); r->kind = k; r->part = p; r->index = i; if (k == FUNC) r->sig = m->types[i]; }
	for (u32 i = 0; i < m->exports.n; i++) { Port *e = m->exports.at[i]; name_(b, e->name, thing(e->kind, p->items[e->kind][e->index])); }
	return b;
}

// ---- the definitions of a component

typedef struct File { R bytes; List exports; Scope *scope; int isBusy; } File;
static List files;
static Bag *run(Closure *c, Bag *arguments, Inst *inst, File *file, Scope **made);

static u32 coreSort(int k) { if (k < 5) return k; if (k < 0x10 || k > 0x12) fail("unknown byte for a core sort"); return TYPE + (k - 0x10); }
static u32 readSort(R *r) {
	int k = B(r);
	if (k == 0) return coreSort(B(r));
	if (k == 2 || k > 5) fail("unknown byte for a sort");
	return k == 1 ? FUNCS : k == 3 ? TYPES : k == 4 ? COMPONENT : INSTANCES;
}

static Name portName(R *r) {
	int form = most(r, 2, "a name"); Name n = N(r);
	if (form == 2) for (u32 i = C(r); i > 0; i--) { most(r, 2, "an option of a name"); N(r); }
	return n;
}

static Type *value(Scope *s, R *r) {
	i64 x = S(r, 33);
	if (x < 0) { if (x >= -13) return simple(-x - 1); if (x == -28) return simple(ERROR); fail("unknown byte for a type"); }
	Type *t = at(s, TYPES, x)->is;
	if (t->kind >= RESOURCE) fail("a value has the type of something else");
	return t;
}
static Type *maybe(Scope *s, R *r) { return most(r, 1, "a type that may be missing") ? value(s, r) : 0; }

static Name *names(Type *t, u32 n) { if (n == 0 && t->kind != FUNCTION) fail("a type without a part"); t->count = n; return t->names = make(n * sizeof(Name)); }
static Type *readType(Scope *s, R *r);
static Thing *described(Scope *s, R *r);
static Thing *alias(Scope *s, R *r);
static void coreType(Scope *s, R *r);

// The declarations of a type of an instance or a component.
static Bag *declared(Scope *outer, R *r, int isInstance) {
	Scope *s = NEW(Scope);
	s->outer = outer; s->exports = NEW(Bag);
	for (u32 i = C(r); i > 0; i--) {
		int what = B(r);
		if (what == 0) coreType(s, r);
		else if (what == 1) add(s, thing(TYPES, readType(s, r)));
		else if (what == 2) add(s, alias(s, r));
		else if (what == 4 || what == 3 && !isInstance) { Name n = portName(r); Thing *t = described(s, r); add(s, t); if (what == 4) name_(s->exports, n, t); }
		else fail("unknown byte for a declaration");
	}
	return s->exports;
}

static Type *newResource(void) { Type *t = typeOf(RESOURCE); t->resource = NEW(Resource); return t; }

static Type *readType(Scope *s, R *r) {
	int form = B(r);
	if (form >= 0x73 && form < 0x80) return simple(0x7F - form);
	Type *t = NEW(Type);
	switch (form) {
	case 0x72: t->kind = RECORD; names(t, C(r)); for (u32 i = 0; i < t->count; i++) { t->names[i] = N(r); push(&t->of, value(s, r)); } break;
	case 0x71: t->kind = VARIANT; names(t, C(r)); for (u32 i = 0; i < t->count; i++) { t->names[i] = N(r); push(&t->of, maybe(s, r)); most(r, 0, "a case"); } break;
	case 0x70: t->kind = LIST; push(&t->of, value(s, r)); break;
	case 0x67: t->kind = FIXED; push(&t->of, value(s, r)); t->length = U(r); if (!t->length) fail("a type without a part"); break;
	case 0x6F: t->kind = TUPLE; for (u32 i = C(r); i > 0; i--) push(&t->of, value(s, r)); if (!t->of.n) fail("a type without a part"); break;
	case 0x6E: case 0x6D: t->kind = form == 0x6E ? FLAGS : ENUM; names(t, C(r)); for (u32 i = 0; i < t->count; i++) t->names[i] = N(r); if (form == 0x6E && t->count > 32) fail("more than 32 flags"); break;
	case 0x6B: t->kind = OPTION; t->count = 2; push(&t->of, 0); push(&t->of, value(s, r)); break;
	case 0x6A: t->kind = RESULT; t->count = 2; push(&t->of, maybe(s, r)); push(&t->of, maybe(s, r)); break;
	case 0x63: { Type *pair = typeOf(TUPLE); push(&pair->of, value(s, r)); push(&pair->of, value(s, r)); pair->length = 1; layout(pair); t->kind = MAP; push(&t->of, pair); break; }
	case 0x69: case 0x68: { Type *its = next(s, r, TYPES); if (its->kind != RESOURCE) fail("a handle of something else than a resource"); t->kind = form == 0x69 ? OWN : BORROW; t->resource = its->resource; break; }
	case 0x66: case 0x65: t->kind = form == 0x66 ? STREAM : FUTURE; push(&t->of, maybe(s, r)); break;
	case 0x64: return simple(ERROR);
	case 0x40: case 0x43:
		t->kind = FUNCTION; t->isAsync = form == 0x43; names(t, C(r));
		for (u32 i = 0; i < t->count; i++) { t->names[i] = N(r); push(&t->of, value(s, r)); }
		if (most(r, 1, "a result")) most(r, 0, "a result"); else t->result = value(s, r);
		if (t->result && t->result->hasBorrow) fail("a function gives what is only lent");
		return t;
	case 0x41: case 0x42: t->kind = form == 0x42 ? INSTANCE : OTHER; t->from = r->p; t->in = s; t->exports = declared(s, r, form == 0x42); t->to = r->p; return t;
	case 0x3F: {
		if (B(r) != 0x7F) fail("a resource that is no i32");
		Ref *drop = most(r, 1, "a destructor") ? next(s, r, FUNC) : 0;
		if (drop && drop->sig != sigFor("i:")) fail("a destructor has another type");
		if (!s->inst) fail("a resource in a type");
		t = newResource(); t->resource->home = s->inst; t->resource->drop = drop;
		return t;
	}
	default: fail("unknown byte for a type");
	}
	layout(t);
	return t;
}

static void coreType(Scope *s, R *r) {
	int form = B(r);
	if (form == 0x50) {
		// The type of a module: nothing here asks for it.
		for (u32 i = C(r); i > 0; i--) {
			int what = B(r); u32 a, b;
			if (what == 0) { N(r); N(r); goto port; }
			if (what == 3) { N(r); port: a = B(r); if (a == FUNC) U(r); else if (a == TABLE) { valueType(r); limits(r, &a, &b); } else if (a == MEMORY) limits(r, &a, &b); else if (a == GLOBAL) { valueType(r); B(r); } else { B(r); U(r); } }
			else if (what == 1) { Scope inner = {0}; if (r->p < r->end && *r->p == 0x50) { B(r); for (u32 k = C(r); k > 0; k--) U(r); } coreType(&inner, r); }
			else { B(r); if (B(r) != 1) fail("unknown byte for an alias"); U(r); U(r); }
		}
		add(s, thing(TYPE, 0));
		return;
	}
	if (form == 0) form = B(r);
	if (form != 0x60) fail("garbage collection and typed references are not known here");
	Out t = {0}; u32 takes = C(r);
	for (u32 k = 0; k < takes; k++) byte(&t, valueType(r));
	u32 gives = C(r);
	for (u32 k = 0; k < gives; k++) byte(&t, valueType(r));
	add(s, thing(TYPE, sigOf(t.p, takes, gives)));
}

static Thing *described(Scope *s, R *r) {
	switch (B(r)) {
	case 0: if (B(r) != 0x11) fail("unknown byte for a type of a module"); next(s, r, TYPE); return thing(MODULE, 0);
	case 1: { Type *t = next(s, r, TYPES); if (t->kind != FUNCTION) fail("a function has the type of something else"); return thing(FUNCS, t); }
	case 3: return most(r, 1, "a bound") ? thing(TYPES, newResource()) : at(s, TYPES, U(r));
	case 4: next(s, r, TYPES); return thing(COMPONENT, 0);
	case 5: {
		Type *t = next(s, r, TYPES);
		if (t->kind != INSTANCE) fail("an instance has the type of something else");
		R again = {t->from, r->end};
		Bag *all = declared(t->in, &again, 1);
		all->told = (R){t->from, t->to};
		return thing(INSTANCES, all);
	}
	default: fail("unknown byte for an import or export");
	}
}

static Thing *alias(Scope *s, R *r) {
	u32 sort = readSort(r); int how = most(r, 2, "an alias");
	if (how == 2) { u32 up = U(r); while (up--) if (!(s = s->outer)) fail("an alias goes too far out"); return at(s, sort, U(r)); }
	Bag *b = next(s, r, how ? COREINSTANCE : INSTANCES);
	Name n = N(r); Thing *t = find(b, n);
	if (!t || t->sort != sort) failFor("an instance gives nothing with the name ", n);
	return t;
}

// Whether any function has the option async, or a module wants a function that only tasks have. Then every call between components, and every call of the game, is a task with a stack of its own: tasks.c.
static int hasTasks;
static Options *options(Scope *s, R *r) {
	Options *o = NEW(Options);
	for (u32 i = C(r); i > 0; i--) {
		int what = most(r, 7, "an option of a function");
		if (what < 3) o->encoding = what;
		else if (what == 3) o->memory = next(s, r, MEMORY);
		else if (what == 4) o->realloc = next(s, r, FUNC);
		else if (what == 5) o->after = next(s, r, FUNC);
		else if (what == 6) o->isAsync = 1;
		else o->callback = next(s, r, FUNC);
	}
	hasTasks |= o->isAsync;
	return o;
}

static void flatOf(Type *t, char *takes, char *gives) {
	u32 n = 0;
	for (u32 i = 0; i < t->of.n; i++) for (const char *f = ((Type *)t->of.at[i])->flat; *f && n <= FLAT; f++) takes[n++] = *f;
	if (n > FLAT) { takes[0] = 'i'; n = 1; }
	takes[n] = 0;
	__builtin_memcpy(gives, t->result ? t->result->flat : "", t->result ? t->result->flats + 1 : 1);
}
// The type of the core function. lowered: a module calls it, else it is the module's.
static Sig *flatSig(Type *t, int lowered) {
	char takes[64], gives[FLAT + 2];
	flatOf(t, takes, gives);
	u32 n = length(takes), many = length(gives);
	if (many > 1 && lowered) takes[n++] = 'i';
	takes[n++] = ':';
	if (many == 1) takes[n++] = gives[0]; else if (many > 1 && !lowered) takes[n++] = 'i';
	takes[n] = 0;
	return sigFor(takes);
}

// The same with the option async: four registers for the arguments and always a place for the result, or it gives nothing but what the callback gives.
static Sig *asyncSig(Type *t, Options *o, int lowered) {
	char takes[64], gives[FLAT + 2];
	flatOf(t, takes, gives);
	u32 n = length(takes);
	if (lowered) { if (n > 4) { takes[0] = 'i'; n = 1; } if (t->result) takes[n++] = 'i'; }
	takes[n++] = ':';
	if (lowered || o->callback) takes[n++] = 'i';
	takes[n] = 0;
	return sigFor(takes);
}
static Sig *sigOfCall(Type *t, Options *o, int lowered) { return o->isAsync ? asyncSig(t, o, lowered) : flatSig(t, lowered); }

// What the types of a function need of its options. C# and the runtime call these functions and take their types for granted.
static void need(Type *t, Options *o, int lowered) {
	hasTasks |= t->result && t->result->hasStream;
	for (u32 i = 0; i < t->of.n; i++) hasTasks |= ((Type *)t->of.at[i])->hasStream;
	int in = 0, out = t->result && (t->result->hasPlace || t->result->flats > (!lowered && o->isAsync ? FLAT : 1)); u32 n = 0;
	for (u32 i = 0; i < t->of.n; i++) { Type *of = t->of.at[i]; in |= of->hasPlace; n += of->flats; }
	in |= n > (lowered && o->isAsync ? 4 : FLAT); out |= lowered && o->isAsync && t->result;
	if (o->isAsync && !t->isAsync) fail("a function that is not async has the option async");
	if (o->callback && o->callback->sig != sigFor("iii:i")) fail("a callback has another type");
	if ((in || out) && !o->memory) fail("a function with texts, lists or many values needs a memory");
	if ((lowered ? t->result && t->result->hasPlace : in) && !o->realloc) fail("a function with texts, lists or many values needs a function that gives memory");
	if (o->realloc && o->realloc->sig != sigFor("iiii:i")) fail("the function that gives memory has another type");
	if (o->after) {
		Sig *its = flatSig(t, 0), *after = o->after->sig;
		if (lowered || after->gives || after->takes != its->gives || its->gives && after->types[0] != its->types[its->takes]) fail("the function that is called after a result has another type");
	}
}

// Whether the game reads values with host/ConvertedComponent.cs. Then the module tells it what they are: game.c. Else the game knows the functions, and the module looks like one that never was a component.
static int talks;
static _Noreturn void needsClass(const char *what) { failFor("only a game with ConvertedComponent.cs can use this component: ", name(what)); }

static int hasUnknown(Type *f);

// A handle for a resource of the game is the game's own number, as in a module that wit-bindgen makes without a component. That is right as long as one instance alone has such handles. As soon as two have, each one gets handles of its own from the runtime: one may lend a thing to the other one, and that one lets go only of the loan.
static int isPlain(Resource *r) { return !talks && r->isGames && !r->isShared; }
static void sees(Resource *r, Inst *i) { if (r->user && r->user != i) r->isShared = 1; r->user = i; }
static void seesAll(Type *t, Inst *i) {
	if (!t || t->seen == i) return;
	t->seen = i;
	if (t->resource) sees(t->resource, i);
	seesAll(t->result, i);
	for (u32 k = 0; k < t->of.n; k++) seesAll(t->of.at[k], i);
}

static Resource *resourceOf(Scope *s, R *r) { Type *t = next(s, r, TYPES); if (t->kind != RESOURCE) fail("a function for handles without a resource"); return t->resource; }

// Two streams have the same type when what they carry is the same, down to the resource.
static int equal(Type *a, Type *b) {
	if (a == b) return 1;
	if (!a || !b || a->kind != b->kind || a->of.n != b->of.n || a->count != b->count || a->length != b->length || a->resource != b->resource || !a->names != !b->names) return 0;
	if (a->names) for (u32 i = 0; i < a->count; i++) if (!same(a->names[i], b->names[i])) return 0;
	for (u32 i = 0; i < a->of.n; i++) if (!equal(a->of.at[i], b->of.at[i])) return 0;
	return 1;
}
static u32 idOf(Type *t) {
	static List all;
	if (!t || t->id) return t ? t->id : 0;
	for (u32 i = 0; i < all.n; i++) if (equal(all.at[i], t)) return t->id = i + 1;
	push(&all, t);
	return t->id = all.n;
}

// A function that the standard gives to modules: one of tasks.c, with constants before and behind the arguments. first: the instance, the words of a Side, or those of a Flow.
enum { ITS, SIDE, FLOW, FLOWS };
static Thing *builtin(Scope *s, const char *calls, u8 form, const char *sig, u32 before, u32 after, Options *o) {
	return thing(FUNC, helperOf((Helper){.what = BUILTIN, .calls = calls, .form = form, .inst = s->inst, .o = o, .constants = {before, after}}, sigFor(sig)));
}
static Thing *flowing(Scope *s, R *r, int what, const char *calls, int isReader, const char *sig, int how) {
	static Options none;
	Type *t = next(s, r, TYPES);
	if (t->kind != (what == 0x2F || what > 0x14 && what < 0x20 ? FUTURE : STREAM)) fail("a function for streams without a stream, or one for futures without a future");
	Options *o = &none;
	if (how == 1) { o = options(s, r); if (t->of.at[0] && (!o->memory || isReader && ((Type *)t->of.at[0])->hasPlace && !o->realloc)) fail("a function for streams needs a memory"); }
	if (how == 2) { Options *own = NEW(Options); own->isAsync = most(r, 1, "async"); o = own; }
	Thing *is = builtin(s, calls, FLOW, sig, 0, how == 1 && t->kind == FUTURE, o);
	Helper *h = ((Ref *)is->is)->helper;
	h->flow = t; h->isReader = isReader;
	if (t->of.at[0]) seesAll(t->of.at[0], s->inst);
	return is;
}
static void zero(R *r) { most(r, 0, "a function"); }
static Thing *taskCanon(Scope *s, R *r, int what) {

	switch (what) {
	case 0x05: return builtin(s, "taskCancel", ITS, ":", NONE, 0, 0);
	case 0x06: { u32 isAsync = most(r, 1, "async"); return builtin(s, "cancelCall", ITS, "i:i", isAsync, 0, 0); }
	case 0x09: {
		Type *t = 0;
		if (most(r, 1, "a result")) zero(r); else t = value(s, r);
		if (t && t->hasBorrow) fail("a function gives what is only lent");
		Options *o = options(s, r); char flat[FLAT + 4]; u32 n = 0;
		if (t && t->flats > FLAT) flat[n++] = 'i'; else if (t) { n = t->flats; __builtin_memcpy(flat, t->flat, n); }
		flat[n] = ':'; flat[n + 1] = 0;
		if (t && (t->hasPlace || t->flats > FLAT) && !o->memory) fail("a function with texts, lists or many values needs a memory");
		seesAll(t, s->inst);
		Thing *is = builtin(s, "taskReturn", SIDE, flat, 0, 0, o);
		((Ref *)is->is)->helper->what = RETURNS; ((Ref *)is->is)->helper->flow = t;
		return is;
	}
	case 0x0C: zero(r); return builtin(s, "rest", ITS, ":i", 1, 1, 0);
	case 0x0D: return builtin(s, "dropCall", ITS, "i:", NONE, 0, 0);
	case 0x0E: case 0x15: return flowing(s, r, what, "pair", 1, ":l", 0);
	case 0x0F: return flowing(s, r, what, "flows", 1, "iii:i", 1);
	case 0x10: return flowing(s, r, what, "flows", 0, "iii:i", 1);
	case 0x16: return flowing(s, r, what, "flows", 1, "ii:i", 1);
	case 0x17: return flowing(s, r, what, "flows", 0, "ii:i", 1);
	case 0x11: case 0x18: return flowing(s, r, what, "cancelFlow", 1, "i:i", 2);
	case 0x12: case 0x19: return flowing(s, r, what, "cancelFlow", 0, "i:i", 2);
	case 0x13: case 0x1A: return flowing(s, r, what, "dropFlow", 1, "i:", 0);
	case 0x14: case 0x1B: return flowing(s, r, what, "dropFlow", 0, "i:", 0);
	case 0x2E: case 0x2F: { Thing *is = flowing(s, r, what, "forward", 1, "ii:", 0); ((Ref *)is->is)->helper->form = FLOWS; return is; }
	case 0x1C: return builtin(s, "newFault", SIDE, "ii:i", NONE, 0, options(s, r));
	case 0x1D: return builtin(s, "faultSays", SIDE, "ii:", NONE, 0, options(s, r));
	case 0x1E: return builtin(s, "dropFault", ITS, "i:", NONE, 0, 0);
	case 0x1F: return builtin(s, "newSet", ITS, ":i", NONE, 0, 0);
	case 0x20: case 0x21: { zero(r); Options *o = NEW(Options); o->memory = next(s, r, MEMORY); return builtin(s, "waitSet", SIDE, "ii:i", what == 0x20, 0, o); }
	case 0x22: return builtin(s, "dropSet", ITS, "i:", NONE, 0, 0);
	case 0x23: return builtin(s, "join", ITS, "ii:", NONE, 0, 0);
	case 0x24: case 0x25: return builtin(s, "press", ITS, ":", what == 0x24 ? 1 : ~0u, 0, 0);
	case 0x26: return builtin(s, "self", ITS, ":i", NONE, 0, 0);
	case 0x27: {
		if (next(s, r, TYPE) != sigFor("i:")) fail("the function of a thread has another type");
		Ref *table = next(s, r, TABLE);
		Thing *is = builtin(s, "spawn", ITS, "ii:i", NONE, 0, 0);
		((Ref *)is->is)->helper->ref = table;
		return is;
	}
	case 0x28: return builtin(s, "later", ITS, "i:", NONE, 0, 0);
	case 0x29: zero(r); return builtin(s, "rest", ITS, ":i", 0, 1, 0);
	case 0x2A: zero(r); return builtin(s, "rest", ITS, "i:i", 0x100, 0, 0);
	case 0x2B: zero(r); return builtin(s, "rest", ITS, "i:i", 0x101, 0, 0);
	case 0x2C: zero(r); return builtin(s, "rest", ITS, "i:i", 0x200, 0, 0);
	case 0x2D: zero(r); return builtin(s, "rest", ITS, "i:i", 0x201, 0, 0);
	default: fail("unknown byte for a function");
	}
}

static int isService(Func *f);
static Thing *canon(Scope *s, R *r) {
	int what = B(r);
	if (what == 0) {
		most(r, 0, "a function");
		Func *f = NEW(Func);
		f->callee = next(s, r, FUNC); f->o = options(s, r); f->type = next(s, r, TYPES); f->inst = s->inst;
		if (f->type->kind != FUNCTION || f->callee->sig != sigOfCall(f->type, f->o, 0)) fail("a function of a module has another type than the component says");
		need(f->type, f->o, 0); seesAll(f->type, s->inst);
		return thing(FUNCS, f);
	}
	if (what == 1) {
		most(r, 0, "a function");
		Func *f = next(s, r, FUNCS); Options *o = options(s, r);
		need(f->type, o, 1); seesAll(f->type, s->inst);
		return thing(FUNC, helperOf((Helper){.what = !f->callee && hasUnknown(f->type) ? GAMES : f->callee || o->isAsync ? CALLS : talks && !isService(f) ? ASKS : GAMES, .f = f, .o = o, .inst = s->inst}, sigOfCall(f->type, o, 1)));
	}
	if (what >= 2 && what <= 4) {
		Resource *its = resourceOf(s, r);
		// Otherwise it could make a handle for a thing of somebody else that it never got.
		if (what != 3 && its->home != s->inst) fail("only the component that defines a resource can make a handle for it, or look into it");
		sees(its, s->inst);
		return thing(FUNC, helperOf((Helper){.what = CONSTANT, .inst = s->inst, .calls = what == 2 ? "give" : what == 3 ? "drop" : "thing", .f = (Func *)its}, sigFor(what == 3 ? "i:" : "i:i")));
	}
	if (what == 0x0A || what == 0x0B) {
		if (B(r) != 0x7F || U(r)) fail("a context that is not known here");
		return thing(FUNC, helperOf((Helper){.what = CONSTANT, .calls = what == 0x0A ? "context" : "setContext"}, sigFor(what == 0x0A ? ":i" : "i:")));
	}
	hasTasks = 1;
	return taskCanon(s, r, what);
}

static Thing *instance(Scope *s, R *r) {
	if (most(r, 1, "an instance") == 0) {
		Closure *c = next(s, r, COMPONENT); Bag *arguments = NEW(Bag);
		for (u32 i = C(r); i > 0; i--) { Name n = N(r); u32 sort = readSort(r); name_(arguments, n, at(s, sort, U(r))); }
		if (!c) fail("a component that comes from outside");
		return thing(INSTANCES, run(c, arguments, NEW(Inst), 0, 0));
	}
	Bag *all = NEW(Bag);
	for (u32 i = C(r); i > 0; i--) { Name n = portName(r); u32 sort = readSort(r); name_(all, n, at(s, sort, U(r))); }
	return thing(INSTANCES, all);
}

static Thing *coreInstance(Scope *s, R *r) {
	Bag *all = NEW(Bag);
	if (most(r, 1, "an instance") == 0) {
		Module *m = next(s, r, MODULE);
		if (!m) fail("a module that comes from outside");
		for (u32 i = C(r); i > 0; i--) { Name n = N(r); if (B(r) != 0x12) fail("unknown byte for an argument"); name_(all, n, at(s, COREINSTANCE, U(r))); }
		return thing(COREINSTANCE, instantiate(m, all, s->inst));
	}
	for (u32 i = C(r); i > 0; i--) { Name n = N(r); u32 sort = coreSort(B(r)); name_(all, n, at(s, sort, U(r))); }
	return thing(COREINSTANCE, all);
}

// Versions that work together have one name: 0.2.1 and 0.2.6 are both 0.2, 1.2.3 and 1.4.0 are both 1.
static Name track(Name n) {
	u32 i = 0;
	while (i < n.n && n.p[i] != '@') i++;
	if (i == n.n) return n;
	for (u32 k = i; k < n.n; k++) if (n.p[k] == '-') return n;
	for (u32 from = i + 1;;) {
		u32 dot = from;
		while (dot < n.n && n.p[dot] != '.') dot++;
		if (dot == n.n) return n;
		if (dot - from != 1 || n.p[from] != '0') return (Name){n.p, dot};
		from = dot + 1;
	}
}

static File *startFile(File *f) {
	if (!f->scope) {
		Closure c = {f->bytes, 0};
		f->isBusy = 1;
		run(&c, 0, NEW(Inst), f, &f->scope);
		f->isBusy = 0;
	}
	return f;
}

// The interfaces of the game, as sections "component-type" of the module. wit-bindgen makes the same for a plugin that is no component, and a class with [Guest] sees there whether its structs have changed since.
static Out shapes;
static void keepShapes(Name interface, R told) {
	Out type = {0}, one = {0};
	put(&type, "\x41\2\1\x42", 4); put(&type, told.p, told.end - told.p);
	put(&type, "\3\0", 2); text(&type, interface); put(&type, "\5\0", 2);
	text(&one, name("component-type")); put(&one, "\0asm\x0d\0\1", 8); section(&one, 7, 1, &type);
	byte(&shapes, 0); sized(&shapes, &one);
}

// What the game gives: functions by their interface and name, and resources.
static Thing *ofGame(Name interface, Name n, Thing *want) {
	// The game believes that only the end of a handle calls this.
	if (want->sort == FUNCS && begins(n, "[resource-drop]")) failFor("a function cannot have the name ", n);
	if (want->sort == FUNCS) { Func *f = NEW(Func); f->type = want->is; f->interface = interface; f->name = n; return thing(FUNCS, f); }
	if (want->sort == TYPES) {
		Type *t = want->is;
		// An interface can use a resource of a plugin or of another interface, which somebody makes already.
		if (t->kind != RESOURCE || t->resource->home) return want;
		// The game hears of its end under the name that tools for components give this function.
		static Type *drops; static Inst *itsInst; static Options none;
		if (!drops) { drops = typeOf(FUNCTION); push(&drops->of, simple(U32)); itsInst = NEW(Inst); }
		Func *f = NEW(Func); f->type = drops; f->interface = interface; f->name = both(name("[resource-drop]"), n);
		*t->resource = (Resource){itsInst, helperOf((Helper){.what = GAMES, .f = f, .o = &none, .inst = itsInst}, sigFor("i:")), 0, 1, interface, n};
		return want;
	}
	// Of modules and components nobody asks more than their names, until one is started.
	if (want->sort != INSTANCES) return want;
	Bag *b = NEW(Bag), *all = want->is;
	if (!talks && !interface.n && all->told.p && begins(n, "guest:")) keepShapes(n, all->told);
	for (u32 i = 0; i < all->names.n; i++) { Name one = *(Name *)all->names.at[i]; name_(b, one, ofGame(n, one, all->things.at[i])); }
	return thing(INSTANCES, b);
}

// Program and plugin come from different places, so what one gives has to look like what the other one wants. Which resource a handle is for shows when it is used.
static u32 compared;
static void mustFit(Name n) { failFor("a function or type is not what its user says: ", n); }
static int alike(Type *a, Type *b) {
	if (a == b) return 1;
	if (++compared > 1000000) fail("types that are too large to compare");
	if (!a || !b || a->kind != b->kind || a->of.n != b->of.n || a->count != b->count || a->length != b->length || a->isAsync != b->isAsync || !a->names != !b->names) return 0;
	if (a->names && a->kind != FUNCTION) for (u32 i = 0; i < a->count; i++) if (!same(a->names[i], b->names[i])) return 0;
	for (u32 i = 0; i < a->of.n; i++) if (!alike(a->of.at[i], b->of.at[i])) return 0;
	return alike(a->result, b->result);
}
static void fits(Name n, Thing *have, Thing *want) {
	if (want->sort == FUNCS) { if (!alike(((Func *)have->is)->type, want->is)) mustFit(n); }
	else if (want->sort == TYPES) { Type *a = have->is, *b = want->is; if (a->kind < INSTANCE && b->kind < INSTANCE && !alike(a, b)) mustFit(n); }
	else if (want->sort == INSTANCES) {
		Bag *b = want->is;
		// One that is missing is an error for whoever asks for it.
		for (u32 i = 0; i < b->names.n; i++) { Name one = *(Name *)b->names.at[i]; Thing *t = find(have->is, one), *its = b->things.at[i]; if (t && t->sort == its->sort) fits(one, t, its); }
	}
}

static Thing *linked(Scope *s, Name n, Thing *want) {
	Thing *t = 0;
	if (s->arguments) t = find(s->arguments, n);
	else {
		for (u32 i = 0; i < files.n && !t; i++) {
			File *f = files.at[i];
			if (f == s->file || f->isBusy) continue;
			for (u32 k = 0; k < f->exports.n; k++) if (same(track(*(Name *)f->exports.at[k]), track(n))) { startFile(f); t = find(f->scope->exports, *(Name *)f->exports.at[k]); break; }
		}
		if (!t) return ofGame((Name){0, 0}, n, want);
	}
	if (!t || t->sort != want->sort) failFor("nothing gives ", n);
	fits(n, t, want);
	return t;
}

static int deep;
static Bag *run(Closure *c, Bag *arguments, Inst *inst, File *file, Scope **made) {
	Scope *s = NEW(Scope);
	if (++deep > 100) fail("components inside of components, too deep");
	s->outer = c->outer; s->inst = inst; s->arguments = arguments; s->exports = NEW(Bag); s->file = file;
	R all = c->file;
	if (all.end - all.p < 8 || memcmp(all.p, "\0asm\x0d\0\1", 8)) fail("a component does not begin like one");
	all.p += 8;
	while (all.p < all.end) {
		int id = B(&all); u32 size = U(&all); R r = part(&all, size);
		if (id == 0) continue;
		if (id == 1) { add(s, thing(MODULE, readModule(r))); continue; }
		if (id == 4) { Closure *its = NEW(Closure); its->file = r; its->outer = s; add(s, thing(COMPONENT, its)); continue; }
		if (id > 11 || id == 9) fail("values and start functions of components are not known here");
		for (u32 i = C(&r); i > 0; i--) switch (id) {
			case 2: add(s, coreInstance(s, &r)); break;
			case 3: coreType(s, &r); break;
			case 5: add(s, instance(s, &r)); break;
			case 6: add(s, alias(s, &r)); break;
			case 7: add(s, thing(TYPES, readType(s, &r))); break;
			case 8: add(s, canon(s, &r)); break;
			case 10: { Name n = portName(&r); add(s, linked(s, n, described(s, &r))); break; }
			default: { Name n = portName(&r); u32 sort = readSort(&r); Thing *t = at(s, sort, U(&r)); if (most(&r, 1, "a type of an export")) described(s, &r); add(s, t); name_(s->exports, n, t); break; }
		}
		if (r.p != r.end) fail("a section is longer than what is in it");
	}
	deep--;
	if (made) *made = s;
	return s->exports;
}

// ---- which functions are used. Of a module that runs everything stays but the functions that nobody calls.

static Part *runtime;
static List work, games, helpers, memories, insts, resources, slots;
static void use(Ref *r);

static Ref *rt(const char *n) {
	if (!runtime) {
		static const struct { const char *name; u8 op[4]; u8 n; const char *sig; } inlines[] = {
			{"load8", {0x2D, 0, 0}, 3, "i:i"}, {"load16", {0x2F, 0, 0}, 3, "i:i"}, {"load32", {0x28, 0, 0}, 3, "i:i"}, {"load64", {0x29, 0, 0}, 3, "i:l"},
			{"store8", {0x3A, 0, 0}, 3, "ii:"}, {"store16", {0x3B, 0, 0}, 3, "ii:"}, {"store32", {0x36, 0, 0}, 3, "ii:"}, {"store64", {0x37, 0, 0}, 3, "il:"}, {"copy", {0xFC, 10, 0, 0}, 4, "iii:"}};
		Bag *all = NEW(Bag), *outer = NEW(Bag);
		for (u32 i = 0; i < sizeof inlines / sizeof *inlines; i++) name_(all, name(inlines[i].name), thing(FUNC, helperOf((Helper){.what = INLINE, .calls = (const char *)inlines[i].op, .number = inlines[i].n}, sigFor(inlines[i].sig))));
		for (int i = 0; i < 2; i++) name_(all, name(i ? "pages" : "base"), thing(FUNC, helperOf((Helper){.what = WHERE, .number = i}, sigFor("i:i"))));
		name_(outer, name("in"), thing(COREINSTANCE, all));
		static const char *const doors[][3] = {{"stacks-1", "new", "ii:i"}, {"stacks-1", "wait", ":"}, {"stacks-1", "resume", "i:i"}, {"stacks-1", "suspend", ":"}, {"component", "ask", "iiili:l"}};
		static Options plain;
		for (u32 i = 0; i < sizeof doors / sizeof *doors; i++) {
			Func *f = NEW(Func); f->interface = name(doors[i][0]); f->name = name(doors[i][1]); f->isDoor = 1;
			Thing *its = find(outer, f->interface);
			if (!its) name_(outer, f->interface, its = thing(COREINSTANCE, NEW(Bag)));
			name_(its->is, f->name, thing(FUNC, helperOf((Helper){.what = GAMES, .f = f, .o = &plain}, sigFor(doors[i][2]))));
		}
		Module *m = readModule((R){runtimeBytes, runtimeBytes + sizeof runtimeBytes});
		instantiate(m, outer, NEW(Inst));
		runtime = parts.at[parts.n - 1];
	}
	for (u32 i = 0; i < runtime->m->exports.n; i++) { Port *e = runtime->m->exports.at[i]; if (same(e->name, name(n))) return runtime->items[e->kind][e->index]; }
	failFor("the runtime has no function ", name(n));
}

static void walk(Part *p, R *r, Out *o, u32 firstLocal, u32 *scratch, int isConstant);

static void useConstant(Part *p, R *r) { walk(p, r, 0, 0, 0, 1); }

// o: where they are written, else what they use is marked.
static void elements(Part *p, Out *o) {
	R r = p->m->sections[9];
	if (!r.p) return;
	for (u32 n = C(&r); n > 0; n--) {
		int f = most(&r, 7, "elements"); u32 was = o ? o->n : 0;
		if (!(f & 1)) {
			u32 t = f & 2 ? U(&r) : 0;
			if (t >= p->m->count[TABLE]) fail("elements for no table");
			// A table that is not the first one needs the longer form.
			u32 to = p->items[TABLE][t]->number, longer = f & 2 || to;
			if (o) { num(o, longer ? f | 2 : f); if (longer) num(o, to); }
			if (o && p->waits) { o->n = was; num(o, (f | 1) & ~2); useConstant(p, &r); if (!(f & 2)) byte(o, f & 4 ? 0x70 : 0); }
			else { walk(p, &r, o, 0, 0, 1); if (o && longer && !(f & 2)) byte(o, f & 4 ? 0x70 : 0); }
		} else if (o) num(o, f);
		if (f & 3) { int k = B(&r); if (o) byte(o, k); }
		u32 many = C(&r);
		if (o) num(o, many);
		for (; many > 0; many--) {
			if (f & 4) { walk(p, &r, o, 0, 0, 1); continue; }
			u32 i = U(&r);
			if (i >= p->m->count[FUNC]) fail("no such number: function");
			if (o) num(o, p->items[FUNC][i]->number); else use(p->items[FUNC][i]);
		}
	}
}

// Whether a module does something by itself: a start function, or it fills what belongs to another one.
static int acts(Module *m) {
	if (m->start != ~0u) return 1;
	return m->elements && m->imported[TABLE] || m->data && m->imported[MEMORY];
}

static void live(Part *p) {
	if (p->isLive) return;
	p->isLive = 1;
	for (int k = 1; k < 5; k++) for (u32 i = 0; i < p->m->count[k]; i++) use(p->items[k][i]);
	R r = p->m->sections[6];
	if (r.p) for (u32 n = C(&r); n > 0; n--) { valueType(&r); B(&r); useConstant(p, &r); }
	elements(p, 0);
	if (p->m->start != ~0u) use(p->items[FUNC][p->m->start]);
	if (!p->inst->isLive) { p->inst->isLive = 1; for (u32 i = 0; i < p->inst->parts.n; i++) { Part *other = p->inst->parts.at[i]; if (acts(other->m)) live(other); } }
}

static u32 slot(Ref *r) { if (!r) return 0; for (u32 i = 0; i < slots.n; i++) if (slots.at[i] == r) return i + 1; push(&slots, r); use(r); return slots.n; }
static u32 instNumber(Inst *i) { if (!i->isNumbered) { i->isNumbered = 1; i->number = insts.n; push(&insts, i); } return i->number; }
static u32 askedNumber(Name sign, Name interface, Name n);
static u32 resourceNumber(Resource *r) { if (!r->number) { push(&resources, r); r->number = resources.n; if (talks && r->isGames) r->door = askedNumber(name(">"), r->interface, both(name("[resource-drop]"), r->name)) + 1; else if (!isPlain(r)) slot(r->drop); if (!isPlain(r)) instNumber(r->home); } return r->number; }
static int owns(Type *t) {
	if (!t || !t->hasHandle) return 0;
	if (!t->owns) { int is = t->resource && !isPlain(t->resource); t->owns = 1; for (u32 i = 0; i < t->of.n; i++) is |= owns(t->of.at[i]); t->owns = 1 + is; }
	return t->owns - 1;
}
static void useOptions(Options *o) { if (o->memory) use(o->memory); slot(o->realloc); slot(o->after); slot(o->callback); }
// Each type once: one that has another one twice, and so on, would take for ever.
static void useResources(Type *t) { if (!t || t->isUsed) return; t->isUsed = 1; if (t->resource) resourceNumber(t->resource); for (u32 i = 0; i < t->of.n; i++) useResources(t->of.at[i]); useResources(t->result); }

// What the game calls to make place, by its number: 0 is cabi_realloc.
static List reallocs;
static u32 slotless(Ref *r) { if (!r) return 0; for (u32 i = 0; i < reallocs.n; i++) if (reallocs.at[i] == r) return i; push(&reallocs, r); use(r); return reallocs.n - 1; }
static int begins(Name n, const char *with) { u32 l = length(with); return n.n >= l && memcmp(n.p, with, l) == 0; }

// Whether the game cannot give or take it: an error context, or a stream of resources or of streams.
static int isUnknown(Type *t) {
	if (!t || !t->hasStream) return 0;
	Type *its = t->kind == STREAM || t->kind == FUTURE ? t->of.at[0] : 0;
	int is = t->kind == ERROR || its && (its->hasStream || owns(its));
	for (u32 i = 0; i < t->of.n; i++) is |= isUnknown(t->of.at[i]);
	return is;
}
static int hasUnknown(Type *f) { int is = isUnknown(f->result); for (u32 i = 0; i < f->of.n; i++) is |= isUnknown(f->of.at[i]); return is; }
static u32 describe(Type *t);
static void useForGame(Type *f) {
	int has = owns(f->result), flows = f->result && f->result->hasStream;
	for (u32 i = 0; i < f->of.n; i++) { Type *t = f->of.at[i]; has |= owns(t); flows |= t->hasStream; }
	useResources(f);
	if (flows && !talks) needsClass("a stream or a future");
	if (has && !talks) needsClass("a resource that several parts use, or one of its own");
}

// The function that calls another one with registers from a place.
static u32 runs(Ref **at, Ref *f) { if (!*at) *at = helperOf((Helper){.what = RUNS, .ref = f}, sigFor("i:")); return slot(*at); }
static void useOptions(Options *o);
static void useTask(Func *f) { runs(&f->runs, f->callee); useOptions(f->o); instNumber(f->inst); }
// The functions of the game that a module with values calls, by their number, and those that hear of the end of a resource. C# finds their names among the exports, each behind a "<" or a ">", in this order.
static List askedNames;
static u32 askedNumber(Name sign, Name interface, Name n) {
	Name all = both(sign, both(both(interface, name("#")), n));
	for (u32 i = 0; i < askedNames.n; i++) if (same(*(Name *)askedNames.at[i], all)) return i;
	Name *own = NEW(Name); *own = all; push(&askedNames, own);
	return askedNames.n - 1;
}
static void asksGame(Helper *h) { useForGame(h->f->type); h->number = askedNumber(name("<"), h->f->interface, h->f->name); }
static int isService(Func *f) { return begins(f->interface, "app:services/"); }
// A function of the game that a component calls with the option async. It gets the same registers and gives nothing back but by its place in memory. One of Services takes only numbers, and is called as a component would be that has no memory.
static void useGames(Helper *h) {
	static Inst *services; static Options none;
	if (isService(h->f)) {
		if (!services) services = NEW(Inst);
		Func *f = NEW(Func); *f = *h->f;
		f->callee = helperOf((Helper){.what = GAMES, .f = h->f, .o = &none, .inst = services}, flatSig(f->type, 1));
		f->o = &none; f->inst = services; h->f = f;
		useTask(f);
		return;
	}
	if (talks) { asksGame(h); return; }
	Sig *s = asyncSig(h->f->type, h->o, 1);
	runs(&h->ref, helperOf((Helper){.what = GAMES, .f = h->f, .o = h->o, .inst = h->inst}, sigOf(s->types, s->takes, 0)));
}

static void useHelper(Ref *ref) {
	Helper *h = ref->helper;
	switch (h->what) {
	case ASKS: useOptions(h->o); useResources(h->f->type); instNumber(h->inst); use(rt("askSlots")); use(rt("askNow")); asksGame(h); break;
	case GAMES: {
		// The functions of Services and the like take only numbers and places of bytes. Whoever calls them, the game sees places of the whole memory.
		int isPlain = h->f->isDoor || begins(h->f->interface, "app:services/"), same_ = 0;
		// A component of a stranger may name such a function and never call it. It is a trap, also with the option async.
		if (hasUnknown(h->f->type)) break;
		if (h->o->memory) use(h->o->memory);
		if (!isPlain) { slotless(h->o->realloc); useForGame(h->f->type); instNumber(h->inst); }
		for (u32 i = 0; i < games.n; i++) {
			Game *g = games.at[i];
			if (g->f != h->f && !(same(g->f->interface, h->f->interface) && same(g->f->name, h->f->name))) continue;
			if (isPlain || g->o->memory == h->o->memory && g->o->realloc == h->o->realloc && g->o->encoding == h->o->encoding && g->inst == h->inst && g->f == h->f) { h->game = g; break; }
			if (h->o->memory != g->o->memory) needsClass("a function of the game that several parts call");
			same_++;
		}
		if (h->game) break;
		Game *g = h->game = NEW(Game);
		*g = (Game){h->f, h->o, h->inst, h->f->name, games.n, isPlain, ref->sig};
		if (same_) { char *n = make(2); n[0] = ' '; n[1] = '1' + same_; if (same_ > 8) fail("a function of the game is used by too many parts"); g->name = both(g->name, (Name){(u8 *)n, 2}); }
		push(&games, g);
		break;
	}
	case CALLS:
		if (hasTasks) {
			useOptions(h->o); useResources(h->f->type); instNumber(h->inst); use(rt("ask")); use(rt("call"));
			if (h->f->callee) useTask(h->f); else useGames(h);
			break;
		}
		useOptions(h->o); useOptions(h->f->o); use(h->f->callee); useResources(h->f->type); instNumber(h->inst); instNumber(h->f->inst); use(rt("begin")); use(rt("enter")); use(rt("leave")); break;
	case CONSTANT:
		if (h->inst && isPlain((Resource *)h->f)) { use(((Resource *)h->f)->drop); break; }
		use(rt(h->calls)); if (h->inst) { h->constants[0] = instNumber(h->inst); h->constants[1] = resourceNumber((Resource *)h->f); } break;
	case RUNS: use(h->ref); break;
	case SPAWNS: use(h->ref); break;
	case BUILTIN: case RETURNS:
		use(rt(h->calls)); instNumber(h->inst);
		if (h->o) useOptions(h->o);
		if (h->what == RETURNS) { use(rt("slots")); useResources(h->flow); }
		else if (h->flow) useResources(h->flow);
		// A place in a table of a component, for a thread.
		if (h->ref) { use(h->ref); h->constants[0] = slot(helperOf((Helper){.what = SPAWNS, .ref = h->ref}, sigFor("ii:"))); }
		break;
	case ENTRY: use(h->ref); use(rt("reset")); break;
	case GOES: use(rt("ask")); use(rt("goes")); break;
	default: break;
	}
}

static void use(Ref *r) {
	if (r->isUsed) return;
	r->isUsed = 1;
	if (r->sig) r->sig->isUsed = 1;
	if (r->helper) { if (r->helper->what != INLINE) push(&helpers, r); useHelper(r); return; }
	live(r->part);
	if (r->kind == MEMORY) push(&memories, r);
	if (r->kind == FUNC) push(&work, r);
}

// ---- code. It is read once to see what it uses, and once to write it with the new numbers.

typedef struct { u32 base, pages, start, min, max; Ref *grow; } Region; // base and pages: globals, when there are several or the runtime asks
static Region *regions;
static int areMany;

static void op(Out *o, int b) { byte(o, b); }
static void op1(Out *o, int b, u32 x) { byte(o, b); num(o, x); }
static void constant(Out *o, u32 x) { byte(o, 0x41); sig(o, (int)x); }
enum { UNREACHABLE = 0, IF = 4, END = 0x0B, RETURN = 0x0F, CALL = 0x10, LOCAL = 0x20, SETLOCAL, TEELOCAL, GLOBALGET, GLOBALSET, SIZE = 0x3F, GROW, EQ = 0x46, GTU = 0x4B, ADD = 0x6A, SUB = 0x6B, OR = 0x72, SHL = 0x74 };

static u32 mapped(Part *p, int kind, u32 i, Out *o) {
	if (i >= p->m->count[kind]) failFor("no such number: ", name(sorts[kind]));
	Ref *r = p->items[kind][i];
	if (!o) use(r);
	return r->number;
}

static void toRegion(Out *o, u32 m) { if (m) { op1(o, GLOBALGET, regions[m].base); op(o, ADD); } }

static void walk(Part *p, R *r, Out *o, u32 firstLocal, u32 *scratch, int isConstant) {
	#define KEEP(from) if (o) put(o, from, r->p - from)
	#define INDEX(kind) { u32 x = mapped(p, kind, U(r), o); if (o) num(o, x); }
	for (;;) {
		const u8 *from = r->p;
		int b = B(r);
		if (b == END && isConstant) { KEEP(from); return; }
		if (r->p == r->end && b == END) { KEEP(from); return; }
		// Loads and stores, also the ones of SIMD: what stands above the place, or 0.
		int above = -1, lanes = 0, more = -1;
		if (b >= 0x28 && b <= 0x35) above = 0;
		else if (b == 0x36 || b == 0x3A || b == 0x3B) above = 1;
		else if (b == 0x37 || b >= 0x3C && b <= 0x3E) above = 3;
		else if (b == 0x38) above = 4;
		else if (b == 0x39) above = 5;
		else if (b == 0xFD) {
			more = U(r);
			if (more <= 10 || more == 92 || more == 93) above = 0;
			else if (more == 11) above = 6;
			else if (more >= 84 && more <= 91) { above = 6; lanes = 1; }
			else { if (more == 12 || more == 13) part(r, 16); else if (more >= 21 && more <= 34) B(r); KEEP(from); continue; }
		} else if (b == 0xFE) {
			more = U(r);
			if (more == 3) { B(r); KEEP(from); continue; }
			above = 9;
		}
		if (above >= 0) {
			u32 align = U(r), m = 0;
			if (align & 64) m = U(r);
			u64 offset = leb(r, 64, 0);
			m = mapped(p, MEMORY, m, o);
			int lane = lanes ? B(r) : 0;
			if (!o) continue;
			if (m) {
				if (above == 9) fail("a plugin with atomics");
				// The scratch locals: i32, i32, i64, f32, f64, v128.
				u32 local = firstLocal + above - (above > 1);
				if (above) { op1(o, SETLOCAL, local); *scratch = 1; if (above == 6) *scratch = 2; }
				toRegion(o, m);
				if (above) op1(o, LOCAL, local);
			}
			byte(o, b);
			if (more >= 0) num(o, more);
			num(o, align & ~64u);
			if (offset >> 32) fail("a place is too large");
			num(o, offset);
			if (lanes) byte(o, lane);
			continue;
		}
		switch (b) {
		case 0x02: case 0x03: case 0x04: case 0x1F: {
			if (o) byte(o, b);
			i64 t = S(r, 33);
			if (t >= 0) { Sig *s = get(&p->m->sigs, t, "type"); s->isUsed = 1; if (o) num(o, s->number); }
			else if (o) byte(o, (int)t & 127);
			if (b == 0x1F) {
				u32 n = C(r);
				if (o) num(o, n);
				for (; n > 0; n--) { int k = most(r, 3, "a catch"); if (o) byte(o, k); if (k < 2) INDEX(TAG) u32 label = U(r); if (o) num(o, label); }
			}
			break;
		}
		case 0x08: if (o) byte(o, b); INDEX(TAG) break;
		case 0x0C: case 0x0D: case 0x20: case 0x21: case 0x22: U(r); KEEP(from); break;
		case 0x0E: for (u32 n = C(r) + 1; n > 0; n--) U(r); KEEP(from); break;
		case 0x10: case 0x12: case 0xD2: {
			u32 i = U(r), x = mapped(p, FUNC, i, o);
			if (!o) break;
			Helper *h = p->items[FUNC][i]->helper;
			if (h && h->what == INLINE) put(o, h->calls, h->number); else op1(o, b, x);
			break;
		}
		case 0x11: case 0x13: { if (o) byte(o, b); Sig *s = get(&p->m->sigs, U(r), "type"); s->isUsed = 1; if (o) num(o, s->number); INDEX(TABLE) break; }
		case 0x1C: for (u32 n = C(r); n > 0; n--) valueType(r); KEEP(from); break;
		case 0x23: case 0x24: if (o) byte(o, b); INDEX(GLOBAL) break;
		case 0x25: case 0x26: if (o) byte(o, b); INDEX(TABLE) break;
		case SIZE: { u32 m = mapped(p, MEMORY, U(r), o); if (!o) break; if (areMany) op1(o, GLOBALGET, regions[m].pages); else op1(o, b, 0); break; }
		case GROW: { u32 m = mapped(p, MEMORY, U(r), o); if (!o) break; if (areMany) op1(o, CALL, regions[m].grow->number); else op1(o, b, 0); break; }
		case 0x41: S(r, 32); KEEP(from); break;
		case 0x42: S(r, 64); KEEP(from); break;
		case 0x43: part(r, 4); KEEP(from); break;
		case 0x44: part(r, 8); KEEP(from); break;
		case 0xD0: if (B(r) != 0x70 && r->p[-1] != 0x6F && r->p[-1] != 0x69) fail("garbage collection and typed references are not known here"); KEEP(from); break;
		case 0xFC: {
			u32 what = U(r);
			if (what < 8) { KEEP(from); break; }
			if (what > 17) fail("an instruction that is not known here");
			u32 i = U(r);
			if (what == 8 || what == 10 || what == 11) {
				u32 to = mapped(p, MEMORY, what == 11 || what == 10 ? i : U(r), o), source = what == 10 ? mapped(p, MEMORY, U(r), o) : 0;
				if (!o) break;
				if (to || source) {
					// The two numbers on top, and the place under them.
					*scratch |= 1;
					op1(o, SETLOCAL, firstLocal);
					toRegion(o, source);
					op1(o, SETLOCAL, firstLocal + 1);
					toRegion(o, to);
					op1(o, LOCAL, firstLocal + 1); op1(o, LOCAL, firstLocal);
				}
				byte(o, b); num(o, what);
				if (what == 8) num(o, p->firstData + i);
				if (what == 10) byte(o, 0);
				byte(o, 0);
				break;
			}
			if (o) { byte(o, b); num(o, what); }
			if (what == 9) { if (o) num(o, p->firstData + i); }
			else if (what == 13) { if (o) num(o, p->firstElement + i); }
			else if (what == 12) { if (o) num(o, p->firstElement + i); INDEX(TABLE) }
			else { u32 t = mapped(p, TABLE, i, o); if (o) num(o, t); if (what == 14) INDEX(TABLE) }
			break;
		}
		default:
			if (b == 0 || b == 1 || b == 5 || b == 0x0A || b == 0x0B || b == 0x0F || b == 0x1A || b == 0x1B || b >= 0x45 && b <= 0xC4 || b == 0xD1) { KEEP(from); break; }
			fail("an instruction that is not known here");
		}
	}
}

static u32 localsOf(R *r, Out *o, u32 *groups) {
	u64 all = 0;
	*groups = C(r);
	for (u32 n = *groups; n > 0; n--) { u32 many = U(r); int t = valueType(r); all += many; if (all > 50000) fail("a function has too many locals"); if (o) { num(o, many); byte(o, t); } }
	return all;
}

// ---- what runtime.c reads: a list of numbers behind its own data. A place is in bytes from the start of its memory.

static Out words;
static u32 wordsAt;
static u32 word(const u32 *w, u32 n) { u32 at = wordsAt + words.n; put(&words, w, n * 4); return at; }

// The names of cases and flags: where each one stands and how long it is. Options and results have none of their own.
static u32 describeNames(Type *t) {
	static const char *const both[] = {"none", "some", "ok", "error"};
	int own = t->kind == OPTION || t->kind == RESULT;
	if (!own && t->kind != VARIANT && t->kind != ENUM && t->kind != FLAGS) return 0;
	u32 *w = make(t->count * 8);
	for (u32 i = 0; i < t->count; i++) { Name n = own ? name(both[i + (t->kind == RESULT) * 2]) : t->names[i]; w[i * 2] = wordsAt + words.n; w[i * 2 + 1] = n.n; put(&words, n.p, n.n); while (words.n & 3) byte(&words, 0); }
	return word(w, t->count * 2);
}
// kind, size, align, registers, count, where a value starts, bytes of the selector, its names, then for each part: its type or 0, and its place in a record.
static u32 describe(Type *t) {
	if (!t) return 0;
	if (t->described) return t->described;
	u32 n = t->of.n, *w = make((8 + n * 2) * 4), at = 0;
	for (u32 i = 0; i < n; i++) {
		Type *of = t->of.at[i];
		w[8 + i * 2] = describe(of);
		if (t->kind == RECORD || t->kind == TUPLE) { at = up(at, of->align); w[9 + i * 2] = at; at += of->size; }
	}
	w[0] = t->resource && isPlain(t->resource) ? U32 : t->kind; w[1] = t->size; w[2] = t->align; w[3] = t->flats; w[4] = t->kind == FIXED ? t->length : t->kind == STREAM || t->kind == FUTURE ? idOf(t->of.at[0]) : t->resource ? t->resource->number : t->count ? t->count : n; w[5] = t->valueAt; w[6] = t->selector; w[7] = talks ? describeNames(t) : 0;
	return t->described = word(w, 8 + n * 2);
}

// A memory that a side does not have is none, and never the first one.
#define PLACES(o) (o)->memory ? (o)->memory->number : ~0u, slot((o)->realloc), (o)->encoding
// h: who calls, or 0 for the game. runs: the function that calls the function of the game, when it is that.
static u32 describeTask(Helper *h, Func *f) {
	static Options none;
	Type *all = typeOf(TUPLE);
	all->of = f->type->of; layout(all);
	Options *a = h ? h->o : &none, *b = f->callee ? f->o : &none;
	u32 params = describe(all), result = describe(f->type->result), flags = a->isAsync | b->isAsync << 1 | (hasTasks && f->type->isAsync) << 2 | !h << 3 | !f->callee << 4 | isService(f) << 5;
	return word((u32[]){params, result, PLACES(a), h ? instNumber(h->inst) : 0, PLACES(b), f->callee ? instNumber(f->inst) : 0, talks || h ? slot(b->after) : 0, flags, idOf(f->type->result), talks && !f->callee ? h->number : slot(f->callee ? f->runs : h->ref), slot(b->callback)}, 15);
}
static u32 describeSide(Helper *h, int isFlow, int isReader) {
	u32 side[] = {PLACES(h->o), instNumber(h->inst), isFlow ? idOf(h->flow->of.at[0]) : 0, isFlow ? describe(h->flow->of.at[0]) : 0, isFlow && h->flow->kind == FUTURE, isReader, h->o->isAsync};
	return word(side, isFlow ? 9 : 4);
}

static u32 describeCall(Helper *h) {
	Type *all = typeOf(TUPLE);
	all->of = h->f->type->of; layout(all);
	Options *a = h->o, *b = h->f->o;
	u32 params = describe(all), result = describe(h->f->type->result);
	return word((u32[]){params, result, a->memory ? a->memory->number : 0, slot(a->realloc), a->encoding, instNumber(h->inst), b->memory ? b->memory->number : 0, slot(b->realloc), b->encoding, instNumber(h->f->inst), slot(b->after)}, 11);
}

// The active segments of a module as instructions, with the numbers of the module.
static void fills(Part *p, Out *o) {
	for (int k = 0; k < 2; k++) {
		R r = p->m->sections[k ? 11 : 9];
		if (r.p) for (u32 n = C(&r), i = 0; i < n; i++) {
			int f = most(&r, 7, "elements"), isActive = k ? f != 1 : !(f & 1); u32 to = isActive && f & 2 ? U(&r) : 0;
			const u8 *place = r.p; if (isActive) useConstant(p, &r); u32 its = r.p - place;
			if (!k && f & 3) B(&r);
			u32 many = C(&r);
			if (k) part(&r, many); else for (u32 j = 0; j < many; j++) if (f & 4) useConstant(p, &r); else U(&r);
			if (!isActive) continue;
			put(o, place, its - 1); constant(o, 0); constant(o, many);
			byte(o, 0xFC); num(o, k ? 8 : 12); num(o, i); num(o, to); byte(o, 0xFC); num(o, k ? 9 : 13); num(o, i);
		}
	}
	byte(o, END);
}

// ---- the functions that the tool writes

static void toWords(Out *o, u8 type) { if (type == 0x7F) byte(o, 0xAD); else if (type == 0x7D) { byte(o, 0xBC); byte(o, 0xAD); } else if (type == 0x7C) byte(o, 0xBD); }
static void fromWords(Out *o, u8 type) { if (type == 0x7F) byte(o, 0xA7); else if (type == 0x7D) { byte(o, 0xA7); byte(o, 0xBE); } else if (type == 0x7C) byte(o, 0xBF); }
// A place in the registers of the call that runs.
static void slotAt(Out *o, u32 local) { op1(o, LOCAL, local); toRegion(o, runtime->items[MEMORY][0]->number); }

// Which registers of a call to the game are places, for a caller whose memory is not the first one.
static void places(Func *f, u8 *is) {
	u32 n = 0;
	Type *t = f->type;
	for (u32 i = 0; i < t->of.n; i++) {
		Type *of = t->of.at[i];
		if (of->kind == STRING || of->kind == LIST && ((Type *)of->of.at[0])->kind <= F64 && ((Type *)of->of.at[0])->kind != BOOL) is[n] = 1;
		else if (of->kind > CHAR && of->kind != ENUM && of->kind != FLAGS) failFor("a plugin gives the game a type with parts: ", f->name);
		n += of->flats;
	}
	if (n > FLAT) failFor("a plugin gives the game too many values: ", f->name);
	if (t->result && t->result->flats > 1) is[n] = 1;
	// Our own interface writes this place as a number.
	if (same(f->name, name("info")) && same(f->interface, name("app:services/raw"))) is[3] = 1;
}

static void fromSlot(Out *o, u32 i, u8 type) { byte(o, 0x29); byte(o, 3); num(o, i * 8); fromWords(o, type); }
// The arguments of a function, to the place in a local.
static void toSlots(Out *o, Sig *s, u32 local) { for (u32 i = 0; i < s->takes; i++) { slotAt(o, local); op1(o, LOCAL, i); toWords(o, s->types[i]); byte(o, 0x37); byte(o, 3); num(o, i * 8); } }

static int throws; // whether any part has a tag
static void writeHelper(Ref *ref, Out *o) {
	Helper *h = ref->helper; Sig *s = ref->sig; u32 takes = s->takes;
	Out c = {0};
	switch (h->what) {
	case GAMES: {
		// Only a plain one comes here, from a memory that is not the first one.
		if (!h->game) { num(&c, 0); byte(&c, 0); break; }
		u8 is[32] = {0}; u32 m = h->o->memory->number;
		places(h->f, is);
		num(&c, 0);
		for (u32 i = 0; i < takes; i++) { op1(&c, LOCAL, i); if (is[i]) toRegion(&c, m); }
		op1(&c, CALL, h->game->number);
		break;
	}
	case ASKS:
		num(&c, 1); num(&c, 1); byte(&c, 0x7F);
		constant(&c, describeTask(h, h->f)); op1(&c, CALL, rt("askSlots")->number); op1(&c, SETLOCAL, takes);
		toSlots(&c, s, takes);
		op1(&c, LOCAL, takes); op1(&c, CALL, rt("askNow")->number);
		if (s->gives) { slotAt(&c, takes); fromSlot(&c, 0, s->types[takes]); }
		break;
	case CALLS: {
		if (hasTasks) {
			num(&c, 1); num(&c, 1); byte(&c, 0x7F);
			constant(&c, describeTask(h, h->f)); op1(&c, CALL, rt("ask")->number); op1(&c, SETLOCAL, takes);
			toSlots(&c, s, takes);
			op1(&c, LOCAL, takes); op1(&c, CALL, rt("call")->number);
			if (!h->o->isAsync) { op(&c, 0x1A); if (s->gives) { slotAt(&c, takes); fromSlot(&c, 0, s->types[takes]); } }
			break;
		}
		Sig *its = h->f->callee->sig;
		num(&c, 1 + its->gives); num(&c, 1); byte(&c, 0x7F);
		if (its->gives) { num(&c, 1); byte(&c, its->types[its->takes]); }
		constant(&c, describeCall(h)); op1(&c, CALL, rt("begin")->number); op1(&c, SETLOCAL, takes);
		for (u32 i = 0; i < takes; i++) { slotAt(&c, takes); op1(&c, LOCAL, i); toWords(&c, s->types[i]); byte(&c, 0x37); byte(&c, 3); num(&c, i * 8); }
		op1(&c, CALL, rt("enter")->number);
		// An exception that nobody caught ends here: a component gives values or traps.
		if (throws) put(&c, "\2\x40\2\x40\x1F\x40\1\2\0", 9);
		for (u32 i = 0; i < its->takes; i++) { slotAt(&c, takes); byte(&c, 0x29); byte(&c, 3); num(&c, i * 8); fromWords(&c, its->types[i]); }
		op1(&c, CALL, h->f->callee->number);
		// The call may have moved the memory of the runtime, so its place is taken again.
		if (its->gives) op1(&c, SETLOCAL, takes + 1);
		if (throws) put(&c, "\x0B\x0C\1\x0B\0\x0B", 6);
		if (its->gives) { slotAt(&c, takes); op1(&c, LOCAL, takes + 1); toWords(&c, its->types[its->takes]); byte(&c, 0x37); byte(&c, 3); num(&c, 0); }
		op1(&c, CALL, rt("leave")->number);
		if (s->gives) { slotAt(&c, takes); byte(&c, 0x29); byte(&c, 3); num(&c, 0); fromWords(&c, s->types[takes]); }
		break;
	}
	case CONSTANT:
		num(&c, 0);
		if (h->inst && isPlain((Resource *)h->f)) { op1(&c, LOCAL, 0); op1(&c, CALL, ((Resource *)h->f)->drop->number); break; }
		if (h->inst) { constant(&c, h->constants[0]); constant(&c, h->constants[1]); }
		for (u32 i = 0; i < takes; i++) op1(&c, LOCAL, i);
		op1(&c, CALL, rt(h->calls)->number);
		break;
	case RUNS: {
		Sig *its = h->ref->sig;
		num(&c, its->gives); if (its->gives) { num(&c, 1); byte(&c, its->types[its->takes]); }
		if (throws) put(&c, "\2\x40\2\x40\x1F\x40\1\2\0", 9);
		for (u32 i = 0; i < its->takes; i++) { slotAt(&c, 0); fromSlot(&c, i, its->types[i]); }
		op1(&c, CALL, h->ref->number);
		if (its->gives) op1(&c, SETLOCAL, 1);
		if (throws) put(&c, "\x0B\x0C\1\x0B\0\x0B", 6);
		if (its->gives) { slotAt(&c, 0); op1(&c, LOCAL, 1); toWords(&c, its->types[its->takes]); byte(&c, 0x37); byte(&c, 3); num(&c, 0); }
		break;
	}
	case SPAWNS: num(&c, 0); op1(&c, LOCAL, 1); op1(&c, LOCAL, 0); op1(&c, 0x11, sigFor("i:")->number); num(&c, h->ref->number); break;
	case RETURNS:
		num(&c, 1); num(&c, 1); byte(&c, 0x7F);
		op1(&c, CALL, rt("slots")->number); op1(&c, SETLOCAL, takes);
		toSlots(&c, s, takes);
		constant(&c, describeSide(h, 0, 0)); constant(&c, idOf(h->flow)); op1(&c, CALL, rt("taskReturn")->number);
		break;
	case BUILTIN:
		num(&c, 0);
		// A place of the table where nothing stands ends the one that asks and not the thread.
		if (h->ref) { op1(&c, LOCAL, 0); op1(&c, 0x25, h->ref->number); put(&c, "\xD1\4\x40\0\x0B", 5); }
		if (h->form == ITS) constant(&c, instNumber(h->inst)); else constant(&c, describeSide(h, h->form >= FLOW, h->isReader));
		if (h->form == FLOWS) constant(&c, describeSide(h, 1, 0));
		// rest() has two of them in one.
		if (h->constants[0] != NONE && h->form < FLOW) { if (same(name(h->calls), name("rest"))) { constant(&c, h->constants[0] & 255); constant(&c, h->constants[0] >> 8); } else constant(&c, h->constants[0]); }
		for (u32 i = 0; i < takes; i++) op1(&c, LOCAL, i);
		if (h->constants[1]) constant(&c, h->constants[1] - (h->form == ITS));
		op1(&c, CALL, rt(h->calls)->number);
		break;
	case ENTRY:
		num(&c, 0);
		op1(&c, CALL, rt("reset")->number);
		for (u32 i = 0; i < takes; i++) op1(&c, LOCAL, i);
		op1(&c, CALL, h->ref->number);
		break;
	case GOES:
		num(&c, 1); num(&c, 1); byte(&c, 0x7F);
		constant(&c, describeTask(0, h->f)); op1(&c, CALL, rt("ask")->number); op1(&c, SETLOCAL, takes);
		toSlots(&c, s, takes);
		op1(&c, LOCAL, takes); op1(&c, CALL, rt("goes")->number); op1(&c, SETLOCAL, takes);
		for (u32 i = 0; i < s->gives; i++) { slotAt(&c, takes); fromSlot(&c, i, s->types[takes + i]); }
		break;
	case STARTS:
		// Module by module: what waits fills its places, then it starts. The locals are for places in another memory than the first one.
		put(&c, "\1\2\x7F", 3);
		for (u32 i = 0; i < parts.n; i++) {
			Part *p = parts.at[i];
			if (!p->isLive) continue;
			if (p->waits) { Out body = {0}; fills(p, &body); R r = {body.p, body.p + body.n}; u32 scratch; walk(p, &r, &c, 0, &scratch, 1); c.n--; }
			if (p->m->start != ~0u) op1(&c, CALL, p->items[FUNC][p->m->start]->number);
		}
		break;
	case WHERE:
		// Where a memory begins (0), or how many pages it has (1). For no memory the second one says where the words are.
		num(&c, 0);
		for (u32 i = 1 - h->number; i < memories.n; i++) { op1(&c, LOCAL, 0); constant(&c, i); op(&c, EQ); byte(&c, IF); byte(&c, 0x40); op1(&c, GLOBALGET, h->number ? regions[i].pages : regions[i].base); op(&c, RETURN); op(&c, END); }
		constant(&c, h->number ? wordsAt : 0);
		break;
	case GROWS: {
		// memory.grow of one: what stands behind it moves. 1: its end, 2: the bytes behind it.
		Region *g = &regions[h->number];
		num(&c, 1); num(&c, 2); byte(&c, 0x7F);
		op1(&c, GLOBALGET, g->pages); op1(&c, LOCAL, 0); op(&c, ADD); constant(&c, g->max > 65536 ? 65536 : g->max); op(&c, GTU); op1(&c, LOCAL, 0); constant(&c, 65535); op(&c, GTU); op(&c, OR);
		byte(&c, IF); byte(&c, 0x40); constant(&c, ~0u); op(&c, RETURN); op(&c, END);
		op1(&c, GLOBALGET, g->base); op1(&c, GLOBALGET, g->pages); constant(&c, 16); op(&c, SHL); op(&c, ADD); op1(&c, SETLOCAL, 1);
		op1(&c, SIZE, 0); constant(&c, 16); op(&c, SHL); op1(&c, LOCAL, 1); op(&c, SUB); op1(&c, SETLOCAL, 2);
		op1(&c, LOCAL, 0); op1(&c, GROW, 0); constant(&c, ~0u); op(&c, EQ); byte(&c, IF); byte(&c, 0x40); constant(&c, ~0u); op(&c, RETURN); op(&c, END);
		op1(&c, LOCAL, 1); op1(&c, LOCAL, 0); constant(&c, 16); op(&c, SHL); op(&c, ADD); op1(&c, LOCAL, 1); op1(&c, LOCAL, 2); put(&c, "\xFC\x0A\0\0", 4);
		op1(&c, LOCAL, 1); constant(&c, 0); op1(&c, LOCAL, 0); constant(&c, 16); op(&c, SHL); put(&c, "\xFC\x0B\0", 3);
		for (u32 i = h->number + 1; i < memories.n; i++) { op1(&c, GLOBALGET, regions[i].base); op1(&c, LOCAL, 0); constant(&c, 16); op(&c, SHL); op(&c, ADD); op1(&c, GLOBALSET, regions[i].base); }
		op1(&c, GLOBALGET, g->pages); op1(&c, GLOBALGET, g->pages); op1(&c, LOCAL, 0); op(&c, ADD); op1(&c, GLOBALSET, g->pages);
		break;
	}
	}
	op(&c, END);
	sized(o, &c);
}

// ---- the module

typedef struct { Name interface, inner, name; Func *f; Ref *ref; u32 words; } Export;
static List lifted;
static Name joinedName(Name interface, Name n) { return interface.n ? both(both(interface, name("#")), n) : n; }
static void collect(Bag *b, Name interface) {
	for (u32 i = 0; i < b->names.n; i++) {
		Thing *t = b->things.at[i]; Name n = *(Name *)b->names.at[i];
		if (t->sort == INSTANCES && !interface.n) collect(t->is, n);
		Func *f = t->is;
		if (t->sort != FUNCS || !f->callee || hasUnknown(f->type)) continue;
		Export *e = NEW(Export);
		e->interface = interface; e->inner = n; e->name = same(n, name("memory")) && !interface.n ? name("memory 2") : joinedName(interface, n); e->f = f; e->ref = f->callee;
		push(&lifted, e);
	}
}

// The game gives the functions of Services as the module app, and those of app:services/http as http. A plugin calls the same ones with the option async under app:services/async-raw and the like.
static Name serviceOf(Name n) { n.p += 13; n.n -= 13; if (begins(n, "async-")) { n.p += 6; n.n -= 6; } return same(n, name("raw")) ? name("app") : n; }
// What a function of a component with tasks is for a game that knows it: its arguments as ever, and all registers of the result that it gave.
static int hasPlaces(Type *t) { int is = t && (t->kind == STRING || t->kind == LIST || t->kind == MAP); if (t) for (u32 i = 0; i < t->of.n; i++) is |= hasPlaces(t->of.at[i]); return is; }
static Sig *goesSig(Func *f) {
	Sig *its = f->callee->sig; Type *r = f->type->result; u8 t[64]; u32 n = its->takes, gives = its->gives;
	__builtin_memcpy(t, its->types, n + gives);
	if (f->o->isAsync) {
		// Its memory is the component's again as soon as it gave them.
		if (hasPlaces(r)) needsClass("an async function that gives a text or a list");
		gives = 0;
		if (r) for (const char *c = r->flats > FLAT ? "i" : r->flat; *c; c++) t[n + gives++] = letter(*c);
	}
	return sigOf(t, n, gives);
}
static Out *finish(void) {
	Inst *program = ((File *)files.at[0])->scope->inst;
	collect(((File *)files.at[0])->scope->exports, (Name){0, 0});
	// The memory of what the game calls is the first one.
	Ref *first = 0;
	for (u32 i = 0; i < lifted.n; i++) {
		Func *f = ((Export *)lifted.at[i])->f;
		if (f->o->memory && !first) first = f->o->memory;
		if (!talks) slotless(f->o->realloc); useForGame(f->type); instNumber(f->inst);
		if (hasTasks || talks) useTask(f);
		if (hasTasks && !talks) { Export *e = lifted.at[i]; e->ref = helperOf((Helper){.what = GOES, .f = f}, goesSig(f)); }
	}
	int goes = hasTasks && !talks && lifted.n;
	if (talks) use(rt("task")); else if (goes) use(rt("others"));
	// Whoever makes a stack begins it there.
	if (talks || goes) slot(rt("worker"));
	static const char *const forGame[] = {"gamesRoom", "takes", "says", "asks", "acts", "came", "dropped", "tells", "direct"};
	u32 door[9] = {0};
	if (talks) { use(rt("typed")); for (int i = 0; i < 9 - hasTasks; i++) door[i] = slot(rt(forGame[i])); }
	if (first) use(first);
	program->isLive = 1;
	// A start function runs, also in a component that nobody calls.
	for (u32 i = 0; i < parts.n; i++) { Part *p = parts.at[i]; if (p->inst == program ? acts(p->m) : p->m->start != ~0u) live(p); }
	for (u32 i = 0; i < lifted.n; i++) { Export *e = lifted.at[i]; use(e->ref); if (e->f->o->memory) use(e->f->o->memory); if (e->f->o->after) use(e->f->o->after); }
	// What code uses is only known when it was read.
	int entries = 0;
	for (u32 done = 0;; ) {
		for (; done < work.n; done++) { Ref *f = work.at[done]; R r = *(R *)f->part->m->bodies.at[f->index - f->part->m->imported[FUNC]]; u32 groups; localsOf(&r, 0, &groups); walk(f->part, &r, 0, 0, 0, 0); }
		// What the game calls begins with an empty context.
		if (hasTasks || talks || !runtime || !rt("setContext")->isUsed || entries++) break;
		for (u32 i = 0; i < lifted.n; i++) { Export *e = lifted.at[i]; e->ref = helperOf((Helper){.what = ENTRY, .ref = e->ref}, e->ref->sig); use(e->ref); }
	}
	// Without a place in what the game calls, the first one is that of a function which the program calls.
	for (u32 i = 0; i < helpers.n && !first; i++) { Helper *h = ((Ref *)helpers.at[i])->helper; if (h->what == GAMES && h->inst == program) first = h->o->memory; }
	// The runtime stands last, because it grows most often.
	List others = {0};
	if (first) push(&others, first);
	for (int last = 0; last < 2; last++) for (u32 i = 0; i < memories.n; i++) { Ref *m = memories.at[i]; if (m != first && last == (m->part == runtime)) push(&others, m); }
	memories = others;
	regions = make((memories.n + 1) * sizeof(Region));
	areMany = memories.n > 1 || runtime && runtime->isLive;
	if (areMany) for (u32 i = 0; i < memories.n; i++) { regions[i].grow = helperOf((Helper){.what = GROWS, .number = i}, sigFor("i:i")); use(regions[i].grow); }
	u32 starts = 0; Ref *start = 0;
	for (u32 i = 0; i < parts.n; i++) {
		Part *p = parts.at[i]; Module *m = p->m;
		if (!p->isLive) continue;
		throws |= m->count[TAG] > 0;
		// An engine writes all segments before it starts anything. Here the start function of a part before this one must not find them, or makes the room for them.
		if (starts && (m->elements && m->imported[TABLE] || m->data && m->imported[MEMORY])) { p->waits = 1; starts++; }
		if (m->start != ~0u) { starts++; start = p->items[FUNC][m->start]; }
	}
	if (starts > 1) { start = helperOf((Helper){.what = STARTS}, sigFor(":")); use(start); }

	// ---- numbers
	u32 numbers[5] = {games.n, 0, 0, areMany ? memories.n * 2 : 0, 0}, data = 0, element = 0;
	for (u32 i = 0; i < memories.n; i++) ((Ref *)memories.at[i])->number = i;
	// A function of the game needs nothing in between when the places are those that it sees.
	List written = {0};
	for (u32 i = 0; i < helpers.n; i++) {
		Ref *r = helpers.at[i]; Helper *h = r->helper;
		if (h->what == GAMES && h->game && !(h->game->isPlain && h->o->memory && h->o->memory->number)) r->number = h->game->number;
		else { r->number = numbers[FUNC]++; push(&written, r); }
	}
	helpers = written;
	// The table of the runtime is the first one, for its stacks begin with a function there.
	for (u32 i = parts.n; runtime && i-- > 0; ) if (parts.at[i] == runtime) { for (; i > 0; i--) parts.at[i] = parts.at[i - 1]; parts.at[0] = runtime; }
	for (u32 i = 0; i < parts.n; i++) {
		Part *p = parts.at[i];
		if (!p->isLive) continue;
		for (int k = 0; k < 5; k++) if (k != MEMORY) for (u32 n = p->m->imported[k]; n < p->m->count[k]; n++) if (p->items[k][n]->isUsed) p->items[k][n]->number = numbers[k]++;
		p->firstData = data; data += p->m->data;
		p->firstElement = element; element += p->m->elements;
	}
	if (runtime) wordsAt = runtime->m->pages[0] << 16;

	// ---- sections. The code of the helpers comes first, for it adds to what the runtime reads.
	Out types = {0}, imports = {0}, functions = {0}, tables = {0}, tags = {0}, globals = {0}, exports = {0}, elementsOut = {0}, code = {0}, dataOut = {0};
	u32 bodies = helpers.n;
	u64 pages = 0;
	for (u32 i = 0; i < memories.n; i++) { Ref *m = memories.at[i]; u32 *its = m->part->m->pages + (m->index - m->part->m->imported[MEMORY]) * 2; regions[i].base = i * 2; regions[i].pages = i * 2 + 1; regions[i].min = its[0]; regions[i].max = its[1]; regions[i].start = pages << 16; pages += its[0]; if (pages > 65535) fail("the memories are too large together"); }
	if (runtime && runtime->isLive) {
		// What it reads first: the instance that defines a resource, and its destructor.
		word((u32[]){insts.n, resources.n, memories.n - 1, talks || goes ? slot(rt("worker")) : 0, door[0], door[1], door[2], door[3], door[4], door[5], door[6], door[7], door[8]}, 13);
		for (u32 i = 0; i < resources.n; i++) {
			Resource *its = resources.at[i];
			word((u32[]){isPlain(its) ? 0 : its->home->number, isPlain(its) || its->door ? 0 : slot(its->drop), its->door}, 3);
		}
	}
	for (u32 i = 0; i < helpers.n; i++) { Ref *r = helpers.at[i]; num(&functions, r->sig->number); writeHelper(r, &code); }
	if (talks) for (u32 i = 0; i < lifted.n; i++) { Export *e = lifted.at[i]; e->words = describeTask(0, e->f); }
	if (runtime && runtime->isLive) { u32 more = words.n + 0xFFFF >> 16; regions[memories.n - 1].min += more; pages += more; }
	Out memory = {0};
	byte(&memory, !areMany && memories.n && regions[0].max != ~0u); num(&memory, pages);
	if (!areMany && memories.n && regions[0].max != ~0u) num(&memory, regions[0].max);
	if (areMany) for (u32 i = 0; i < memories.n; i++) for (int k = 0; k < 2; k++) { byte(&globals, 0x7F); byte(&globals, 1); constant(&globals, k ? regions[i].min : regions[i].start); byte(&globals, END); }
	for (u32 i = 0; i < parts.n; i++) {
		Part *p = parts.at[i]; Module *m = p->m;
		if (!p->isLive) continue;
		R x = m->sections[4];
		if (x.p) for (u32 n = C(&x); n > 0; n--) { if (*x.p == 0x40) fail("a table with a value at the start"); byte(&tables, valueType(&x)); u32 low, high; limits(&x, &low, &high); if (p == runtime) low += slots.n; else if (high != ~0u) { byte(&tables, 1); num(&tables, low); num(&tables, high); continue; } byte(&tables, 0); num(&tables, low); }
		x = m->sections[13];
		if (x.p) for (u32 n = C(&x); n > 0; n--) { byte(&tags, B(&x)); num(&tags, ((Sig *)get(&m->sigs, U(&x), "type"))->number); }
		x = m->sections[6];
		if (x.p) for (u32 n = C(&x); n > 0; n--) { byte(&globals, valueType(&x)); byte(&globals, B(&x)); walk(p, &x, &globals, 0, 0, 1); }
		elements(p, &elementsOut);
		for (u32 k = m->imported[FUNC]; k < m->count[FUNC]; k++) {
			if (!p->items[FUNC][k]->isUsed) continue;
			bodies++;
			num(&functions, m->types[k]->number);
			R r = *(R *)m->bodies.at[k - m->imported[FUNC]];
			Out locals = {0}, body = {0}, all = {0}; u32 groups, scratch = 0, n = localsOf(&r, &locals, &groups);
			walk(p, &r, &body, m->types[k]->takes + n, &scratch, 0);
			if (scratch) { put(&locals, "\2\x7F\1\x7E\1\x7D\1\x7C\1\x7B", scratch > 1 ? 10 : 8); groups += scratch > 1 ? 5 : 4; }
			num(&all, groups); put(&all, locals.p, locals.n); put(&all, body.p, body.n);
			sized(&code, &all);
		}
		x = m->sections[11];
		if (x.p) for (u32 n = C(&x); n > 0; n--) {
			int f = most(&x, 2, "data");
			if (f != 1) {
				u32 to = f ? U(&x) : 0;
				if (to >= m->count[MEMORY]) fail("data for no memory");
				Region *its = &regions[p->items[MEMORY][to]->number]; u32 begin = its->start;
				if (p->waits) { useConstant(p, &x); byte(&dataOut, 1); text(&dataOut, N(&x)); continue; }
				// The next memory begins where this one ends, and no engine would say a word.
				R ahead = x; if (B(&ahead) == 0x41) { u32 place = S(&ahead, 32); B(&ahead); if (place + (u64)C(&ahead) > (u64)its->min << 16) fail("data that is not in its memory"); }
				byte(&dataOut, 0);
				if (begin == 0) walk(p, &x, &dataOut, 0, 0, 1);
				else { if (B(&x) != 0x41) fail("a plugin whose data has no fixed place"); constant(&dataOut, begin + (u32)S(&x, 32)); byte(&dataOut, END); if (B(&x) != END) fail("a plugin whose data has no fixed place"); }
			} else byte(&dataOut, 1);
			text(&dataOut, N(&x));
		}
	}
	if (runtime && runtime->isLive) {
		// Its words, and the functions that it calls by their place in its table.
		byte(&dataOut, 0); constant(&dataOut, regions[memories.n - 1].start + wordsAt); byte(&dataOut, END); sized(&dataOut, &words); data++;
		if (slots.n) {
			u32 low, high; R x = runtime->m->sections[4]; C(&x); valueType(&x); limits(&x, &low, &high);
			num(&elementsOut, 2); num(&elementsOut, runtime->items[TABLE][0]->number); constant(&elementsOut, low); byte(&elementsOut, END); byte(&elementsOut, 0); num(&elementsOut, slots.n);
			for (u32 i = 0; i < slots.n; i++) num(&elementsOut, ((Ref *)slots.at[i])->number);
			element++;
		}
	}
	for (u32 i = 0; i < sigs.n; i++) { Sig *s = sigs.at[i]; byte(&types, 0x60); num(&types, s->takes); put(&types, s->types, s->takes); num(&types, s->gives); put(&types, s->types + s->takes, s->gives); }
	for (u32 i = 0; i < games.n; i++) {
		Game *g = games.at[i]; Func *f = g->f;
		text(&imports, !g->isPlain || f->isDoor ? f->interface : serviceOf(f->interface)); text(&imports, g->name); byte(&imports, FUNC); num(&imports, g->sig->number);
	}
	u32 exported = 0;
	if (talks) for (int i = 0; i < 2; i++) { text(&exports, name(i ? "task type" : "task")); byte(&exports, FUNC); num(&exports, rt(i ? "typed" : "task")->number); exported++; }
	// A name that no component can give.
	if (goes) { text(&exports, name("all tasks")); byte(&exports, FUNC); num(&exports, rt("others")->number); exported++; }
	for (u32 i = 0; i < askedNames.n; i++) { byte(&globals, 0x7F); byte(&globals, 0); constant(&globals, 0); byte(&globals, END); text(&exports, *(Name *)askedNames.at[i]); byte(&exports, GLOBAL); num(&exports, numbers[GLOBAL]++); exported++; }
	// ConvertedComponent.cs wants the place of the words of a call.
	if (talks) for (u32 i = 0; i < lifted.n; i++) { Export *e = lifted.at[i]; byte(&globals, 0x7F); byte(&globals, 0); constant(&globals, e->words); byte(&globals, END); text(&exports, e->name); byte(&exports, GLOBAL); num(&exports, numbers[GLOBAL]++); exported++; }
	else for (u32 i = 0; i < lifted.n; i++) {
		Export *e = lifted.at[i]; exported++;
		text(&exports, e->name); byte(&exports, FUNC); num(&exports, e->ref->number);
		if (e->f->o->after) { text(&exports, both(name("cabi_post_"), e->name)); byte(&exports, FUNC); num(&exports, e->f->o->after->number); exported++; }
	}
	if (reallocs.n > 1) needsClass("several parts that want room for values");
	if (reallocs.n) { text(&exports, name("cabi_realloc")); byte(&exports, FUNC); num(&exports, ((Ref *)reallocs.at[0])->number); exported++; }
	if (memories.n) { text(&exports, name("memory")); byte(&exports, MEMORY); num(&exports, 0); exported++; }

	Out *o = NEW(Out);
	put(o, "\0asm\1\0\0", 8);
	section(o, 1, sigs.n, &types); section(o, 2, games.n, &imports); section(o, 3, bodies, &functions); section(o, 4, numbers[TABLE], &tables);
	section(o, 5, memories.n > 0, &memory); section(o, 13, numbers[TAG], &tags); section(o, 6, numbers[GLOBAL], &globals); section(o, 7, exported, &exports);
	if (start) { Out n = {0}; num(&n, start->number); byte(o, 8); sized(o, &n); }
	section(o, 9, element, &elementsOut);
	if (data) { Out n = {0}; num(&n, data); byte(o, 12); sized(o, &n); }
	section(o, 10, bodies, &code); section(o, 11, data, &dataOut); put(o, shapes.p, shapes.n);
	return o;
}

// ---- what C# calls: room for each file, add for each one, the program first, then join.

__attribute__((export_name("add"))) void addFile(const u8 *p, u32 n) {
	File *f = NEW(File);
	f->bytes = (R){p, p + n};
	R r = f->bytes;
	if (n < 8 || memcmp(p, "\0asm\x0d\0\1", 8)) fail(n >= 8 && memcmp(p, "\0asm\1\0\0", 8) == 0 ? "this is a module already, not a component" : "this is no component");
	r.p += 8;
	// The names of what it gives, so that nothing of a plugin runs that nobody wants.
	while (r.p < r.end) {
		int id = B(&r); u32 size = U(&r); R x = part(&r, size);
		if (id != 11) continue;
		for (u32 i = C(&x); i > 0; i--) { Name *own = NEW(Name); *own = portName(&x); push(&f->exports, own); readSort(&x); U(&x); if (most(&x, 1, "a type of an export")) { int k = B(&x); if (k == 0) B(&x); if (k == 3) { if (B(&x) == 0) U(&x); } else U(&x); } }
	}
	push(&files, f);
}

// isKnown: the game knows the functions and does without ConvertedComponent.cs.
__attribute__((export_name("join"))) Out *join(u32 isKnown) { talks = !isKnown; startFile(get(&files, 0, "file")); return finish(); }
