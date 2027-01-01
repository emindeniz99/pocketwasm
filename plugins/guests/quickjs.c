// quickjs.c: the game's classes in QuickJS. build.sh compiles it with the source of QuickJS-ng, as its makers publish it, or with quickjs.patch for speed.
#include "quickjs.h"
#include <malloc.h>
#include <stdlib.h>
#include <string.h>
#define GUEST_REALLOC realloc
#include "guest.h"
#include "heap.h"

static JSContext *ctx;
static JSRuntime *rt;
static JSClassID class;
static JSValue *protos;   // of each type that is a class
static JSAtom *atoms;     // of each member
static int depth;
enum { STACK = 228000 };

// The script's object for each object of the game that it holds, without a count: the finalizer takes it out.
static JSValue *live;
static int *times;        // how often C# sent it since the engine has it
static int *types;        // which class it is of. A script can change its prototype
static int live_count;

// Promises whose answers have not come.
static struct waiting { int id; JSValue resolve[2]; } *waiting;
static int waiting_count, waiting_size, waiting_dead;

// They stand by their numbers, and one that got its answer stays until there are as many of those as of others.
static struct waiting *asked(int id) {
    int from = 0, to = waiting_count;
    while (from < to) { int half = from + to >> 1; if (waiting[half].id < id) from = half + 1; else to = half; }
    return from < waiting_count && waiting[from].id == id && !JS_IsUndefined(waiting[from].resolve[0]) ? &waiting[from] : NULL;
}

static void answered(struct waiting *w) {
    w->resolve[0] = JS_UNDEFINED;
    if (++waiting_dead * 2 <= waiting_count) return;
    int n = 0;
    for (int i = 0; i < waiting_count; i++) if (!JS_IsUndefined(waiting[i].resolve[0])) waiting[n++] = waiting[i];
    waiting_count = n; waiting_dead = 0;
}

// Promises that failed while nobody looked, until the end of the turn.
static struct lost { JSValue promise, reason; } *lost;
static int lost_count, lost_size;

static void *more(void *list, int count, int *size, size_t one) {
    if (count < *size) return list;
    *size = *size * 2 + 8;
    list = realloc(list, *size * one);
    if (!list) __builtin_trap();
    return list;
}

static int number_of(JSValueConst v) { return (int)(intptr_t)JS_GetOpaque(v, class); }

static void finalize(JSRuntime *r, JSValueConst v) {
    int object = number_of(v);
    if (!object) return;
    live[object] = JS_UNDEFINED;
    guest_drop(object, times[object]);
}

static JSValue object_of(int object, int type) {
    if (object < live_count && !JS_IsUndefined(live[object])) { times[object]++; return JS_DupValue(ctx, live[object]); }
    while (object >= live_count) {
        int was = live_count;
        live = more(live, live_count, &live_count, sizeof *live);
        if (!(times = realloc(times, live_count * sizeof *times)) || !(types = realloc(types, live_count * sizeof *types))) __builtin_trap();
        for (int i = was; i < live_count; i++) live[i] = JS_UNDEFINED;
    }
    JSValue r = JS_NewObjectProtoClass(ctx, protos[type], class);
    if (JS_IsException(r)) { guest_drop(object, 1); return r; }
    JS_SetOpaque(r, (void *)(intptr_t)object);
    live[object] = r; times[object] = 1; types[object] = type;
    return r;
}

// ---- values

static int put(JSValueConst v, int deep);

// Objects whose numbers were written for C#: they stay until C# has read them. A getter or a function can give one that nothing else holds.
static JSValue *held;
static int held_count, held_size;
// Those below it belong to calls that are open.
static int floor_;

static void release(int count) { while (held_count > count) JS_FreeValue(ctx, held[--held_count]); }

static int put_text(JSValueConst v) {
    size_t length;
    const char *s = JS_ToCStringLen(ctx, &length, v);
    if (!s) return -1;
    g_put_text(G_TEXT, s, length);
    JS_FreeCString(ctx, s);
    return 0;
}

// The names of the game's fields and members by their atoms, so that a script's object needs no new text for each of its names.
static int *by_atom, by_atom_size;

static int find(JSAtom atom) {
    int i = atom * 0x9E3779B1u & by_atom_size - 1;
    while (by_atom[i] >= 0 && atoms[by_atom[i]] != atom) i = i + 1 & by_atom_size - 1;
    return i;
}

static int put_name(JSAtom atom) {
    if (!by_atom) {
        for (by_atom_size = 16; by_atom_size < g_member_count * 2; ) by_atom_size *= 2;
        by_atom = malloc(by_atom_size * sizeof *by_atom);
        if (!by_atom) __builtin_trap();
        memset(by_atom, -1, by_atom_size * sizeof *by_atom);
        for (int i = 0; i < g_member_count; i++) by_atom[find(atoms[i])] = i;
    }
    int m = by_atom[find(atom)];
    if (m >= 0) { g_put_text(G_TEXT, g_members[m].name, g_members[m].length); return 0; }
    JSValue name = JS_AtomToString(ctx, atom);
    int bad = JS_IsException(name) ? -1 : put_text(name);
    JS_FreeValue(ctx, name);
    return bad;
}

static int put_object(JSValueConst v, int deep) {
    if (deep > G_DEEP) { JS_ThrowTypeError(ctx, "a value for the game is nested more than %d deep", G_DEEP); return -1; }
    JSClassID its = JS_GetClassID(v);
    if (its == class) {
        if (!number_of(v)) { JS_ThrowTypeError(ctx, "the game has let go of this object"); return -1; }
        g_put_head(G_OBJECT, number_of(v));
        held = more(held, held_count, &held_size, sizeof *held);
        held[held_count++] = JS_DupValue(ctx, v);
        return 0;
    }
    // A proxy of an array is one for Array.isArray, and libraries that watch their lists use them.
    int is_list = JS_IsArray(v);
    if (!is_list && JS_IsProxy(v)) {
        JSValue target = JS_GetProxyTarget(ctx, v);
        if (JS_IsException(target)) return -1;
        is_list = JS_IsArray(target);
        JS_FreeValue(ctx, target);
    }
    if (is_list) {
        int64_t count;
        if (JS_GetLength(ctx, v, &count) < 0) return -1;
        if (count > 0x3fffffff) { JS_ThrowRangeError(ctx, "a list for the game is too long"); return -1; }
        g_put_head(G_LIST, (int)count);
        for (int i = 0; i < count; i++) {
            JSValue one = JS_GetPropertyUint32(ctx, v, i);
            int bad = JS_IsException(one) || put(one, deep + 1) < 0;
            JS_FreeValue(ctx, one);
            if (bad) return -1;
        }
        return 0;
    }
    if (JS_GetTypedArrayType(v) == JS_TYPED_ARRAY_UINT8) {
        size_t length;
        uint8_t *at = JS_GetUint8Array(ctx, &length, v);
        if (!at) return -1;
        g_put_text(G_BYTES, at, length);
        return 0;
    }
    if (JS_IsFunction(ctx, v)) { JS_ThrowTypeError(ctx, "a function cannot go to the game"); return -1; }
    if (JS_IsPromise(v)) { JS_ThrowTypeError(ctx, "a promise cannot go to the game: write await before it"); return -1; }
    if (JS_IsMap(v) || JS_IsSet(v)) { JS_ThrowTypeError(ctx, "a Map or a Set cannot go to the game: make a list of it, [...it]"); return -1; }
    JSPropertyEnum *names;
    uint32_t count;
    if (JS_GetOwnPropertyNames(ctx, &names, &count, v, JS_GPN_STRING_MASK | JS_GPN_ENUM_ONLY) < 0) return -1;
    g_put_head(G_RECORD, count);
    int bad = 0;
    for (uint32_t i = 0; i < count && !bad; i++) {
        JSValue one = JS_GetProperty(ctx, v, names[i].atom);
        bad = JS_IsException(one) || put_name(names[i].atom) < 0 || put(one, deep + 1) < 0;
        JS_FreeValue(ctx, one);
    }
    JS_FreePropertyEnum(ctx, names, count);
    return bad ? -1 : 0;
}

// While an answer for C# is written, all numbers go as double. Whether QuickJS keeps one as a whole number inside is not for a game to see.
static int answers;

static int put(JSValueConst v, int deep) {
    switch (JS_VALUE_GET_NORM_TAG(v)) {
    case JS_TAG_INT: if (answers) g_put_float(JS_VALUE_GET_INT(v)); else g_put_head(G_WHOLE, JS_VALUE_GET_INT(v)); return 0;
    case JS_TAG_BOOL: g_put(JS_VALUE_GET_BOOL(v) ? G_TRUE : G_FALSE); return 0;
    case JS_TAG_NULL: case JS_TAG_UNDEFINED: g_put(G_NULL); return 0;
    case JS_TAG_FLOAT64: g_put_float(JS_VALUE_GET_FLOAT64(v)); return 0;
    case JS_TAG_STRING: case JS_TAG_STRING_ROPE: return put_text(v);
    case JS_TAG_OBJECT: return put_object(v, deep);
    case JS_TAG_BIG_INT: case JS_TAG_SHORT_BIG_INT: {
        int64_t x;
        if (JS_ToBigInt64(ctx, &x, v) < 0) return -1;
        JSValue same = JS_NewBigInt64(ctx, x);
        int is = JS_IsStrictEqual(ctx, same, v);
        JS_FreeValue(ctx, same);
        if (!is) { JS_ThrowRangeError(ctx, "a BigInt for the game has more than 64 bits"); return -1; }
        g_put_long(x);
        return 0;
    }
    default: JS_ThrowTypeError(ctx, "a symbol cannot go to the game"); return -1;
    }
}

static JSValue get(int *at) {
    int kind = g_bytes[(*at)++], n, text;
    switch (kind) {
    case G_NULL: return JS_NULL;
    case G_FALSE: return JS_FALSE;
    case G_TRUE: return JS_TRUE;
    case G_WHOLE: return JS_NewInt32(ctx, g_int(at));
    // Above 2^53 a number would lose its last digits.
    case G_LONG: { int64_t x = g_long(at); return x >= -(1ll << 53) && x <= 1ll << 53 ? JS_NewInt64(ctx, x) : JS_NewBigInt64(ctx, x); }
    case G_FLOAT: return JS_NewFloat64(ctx, g_float(at));
    case G_TEXT: text = g_text(at, &n); return JS_NewStringLen(ctx, (char *)g_bytes + text, n);
    case G_BYTES: text = g_text(at, &n); return JS_NewUint8ArrayCopy(ctx, g_bytes + text, n);
    case G_OBJECT: n = g_int(at); return object_of(n, g_int(at));
    case G_LIST: {
        n = g_int(at);
        JSValue few[16], *all = n > 16 ? malloc(n * sizeof *all) : few, r = JS_UNDEFINED;
        if (!all) __builtin_trap();
        int i = 0;
        while (i < n && !JS_IsException(r)) r = all[i++] = get(at);
        if (JS_IsException(r)) while (i) JS_FreeValue(ctx, all[--i]);
        else r = JS_NewArrayFrom(ctx, n, all);
        if (all != few) free(all);
        return r;
    }
    case G_RECORD: case G_SHAPE: {
        JSValue r = JS_NewObject(ctx);
        n = g_int(at);
        struct g_type *t = kind == G_SHAPE ? &g_types[n] : NULL;
        if (t) n = t->count;
        for (int i = 0; i < n; i++) {
            // Not a plain set: a script can change what that does.
            int bad, length, from;
            if (t) bad = JS_DefinePropertyValue(ctx, r, atoms[t->first + i], get(at), JS_PROP_C_W_E);
            else {
                ++*at; from = g_text(at, &length);
                JSAtom name = JS_NewAtomLen(ctx, (char *)g_bytes + from, length);
                bad = JS_DefinePropertyValue(ctx, r, name, get(at), JS_PROP_C_W_E);
                JS_FreeAtom(ctx, name);
            }
            if (bad < 0) { JS_FreeValue(ctx, r); return JS_EXCEPTION; }
        }
        return r;
    }
    default: __builtin_trap();
    }
}

// The error of an answer.
static JSValue error_of(int status, int *at) {
    int length;
    ++*at;
    int text = g_text(at, &length);
    JSValue message = JS_NewStringLen(ctx, (char *)g_bytes + text, length), r = status == G_WRONG ? JS_NewTypeError(ctx, "%s", "") : JS_NewPlainError(ctx, "%s", "");
    JS_DefinePropertyValueStr(ctx, r, "message", message, JS_PROP_CONFIGURABLE | JS_PROP_WRITABLE);
    return r;
}

// ---- members

// Whose member it is when the object before the dot is none that has it: below 0 with an error.
static __attribute__((noinline)) int other(JSValueConst self, struct g_member *member) {
    int is_ours = JS_GetClassID(self) == class;
    if (is_ours && !number_of(self)) JS_ThrowTypeError(ctx, "the game has let go of this object");
    // A function that was taken out: const { pay } = game.
    else if (JS_IsUndefined(self) && g_types[member->type].root) return g_types[member->type].root;
    // The same number means something else in another class.
    else if (is_ours) JS_ThrowTypeError(ctx, "%s is of %s, and this object is not", member->name, g_types[member->type].name);
    else JS_ThrowTypeError(ctx, "%s needs its object of the game before the dot", member->name);
    return -1;
}

static __attribute__((noinline)) JSValue later(int id) {
    waiting = more(waiting, waiting_count, &waiting_size, sizeof *waiting);
    struct waiting *w = &waiting[waiting_count++];
    w->id = id;
    JSValue r = JS_NewPromiseCapability(ctx, w->resolve);
    if (JS_IsException(r)) waiting_count--;
    return r;
}

// What a script does most often runs through few steps here: a call with numbers, true, false or nothing. put and get would do the same.
static JSValue use(JSValueConst self, int count, JSValueConst *values, int m) {
    struct g_member *member = &g_members[m];
    int object = JS_GetClassID(self) == class ? number_of(self) : 0, start = g_used, at;
    if ((!object || types[object] != member->type) && (object = other(self, member)) < 0) return JS_EXCEPTION;
    // f(1, undefined) is f(1).
    while (count && JS_IsUndefined(values[count - 1])) count--;
    int had = held_count, below = floor_;
    for (int i = 0; i < count; i++) {
        if (JS_VALUE_GET_TAG(values[i]) == JS_TAG_INT) g_put_head(G_WHOLE, JS_VALUE_GET_INT(values[i]));
        else if (put(values[i], 0) < 0) { g_used = start; release(had); return JS_EXCEPTION; }
    }
    floor_ = held_count;
    int status = g_send(object, member->number, start, &at);
    floor_ = below;
    if (held_count > had) release(had);
    JSValue r;
    if (status == G_GOOD) switch (g_bytes[at]) {
        case G_NULL: r = JS_NULL; break;
        case G_WHOLE: at++; r = JS_NewInt32(ctx, g_int(&at)); break;
        case G_FLOAT: at++; r = JS_NewFloat64(ctx, g_float(&at)); break;
        default: r = get(&at);
    }
    else r = status == G_LATER ? later(g_int(&at)) : error_of(status, &at);
    g_used = start;
    if (status == G_LATER) return r;
    if (member->kind != 'a') return status == G_GOOD ? r : JS_Throw(ctx, r);
    JSValue promise = JS_NewSettledPromise(ctx, status != G_GOOD, r);
    JS_FreeValue(ctx, r);
    return promise;
}

static JSValue method(JSContext *c, JSValueConst self, int count, JSValueConst *values, int m) { return use(self, count, values, m); }
static JSValue getter(JSContext *c, JSValueConst self, int m) { return use(self, 0, NULL, m); }
static JSValue setter(JSContext *c, JSValueConst self, JSValueConst value, int m) { return use(self, 1, &value, m); }

static JSValue print(JSContext *c, JSValueConst self, int count, JSValueConst *values) {
    int start = g_used;
    for (int i = 0; i < count; i++) {
        size_t length;
        const char *s = JS_ToCStringLen(ctx, &length, values[i]);
        if (!s) { g_used = start; return JS_EXCEPTION; }
        g_room((int)length + 1);
        if (i) g_bytes[g_used++] = ' ';
        memcpy(g_bytes + g_used, s, length); g_used += (int)length;
        JS_FreeCString(ctx, s);
    }
    int length = g_used - start;
    g_used = start;
    guest_print((char *)g_bytes + start, length);
    return JS_UNDEFINED;
}

// ---- the start

static void rejected(JSContext *c, JSValueConst promise, JSValueConst reason, bool is_handled, void *opaque) {
    if (!is_handled) {
        lost = more(lost, lost_count, &lost_size, sizeof *lost);
        lost[lost_count++] = (struct lost) { JS_DupValue(ctx, promise), JS_DupValue(ctx, reason) };
        return;
    }
    for (int i = 0; i < lost_count; i++) if (JS_VALUE_GET_PTR(lost[i].promise) == JS_VALUE_GET_PTR(promise)) {
        JS_FreeValue(ctx, lost[i].promise); JS_FreeValue(ctx, lost[i].reason);
        lost[i] = lost[--lost_count];
        return;
    }
}

// QuickJS collects garbage when it holds half as much again as after the last time. It knows how large a block is only from these: its own way has no answer for WASI.
static void *of_calloc(void *o, size_t n, size_t size) { return calloc(n, size); }
static void *of_malloc(void *o, size_t size) { return malloc(size); }
static void of_free(void *o, void *p) { free(p); }
static void *of_realloc(void *o, void *p, size_t size) { return realloc(p, size); }
static size_t of_size(const void *p) { return malloc_usable_size((void *)p); }

static int64_t of_clock(void *o) { return guest_time(0); }
static int64_t of_watch(void *o) { return guest_time(1); }
// The time zone of scripts is UTC, whatever the game gives as TZ.
static int of_zone(void *o, int64_t time) { return 0; }

// What hashes and Math.random begin with. ScriptHost promises that they begin with the time, so a game that gives the time gets the same each time.
static int of_random(void *o, uint8_t *to, size_t length) {
    static uint64_t state;
    if (!state) state = guest_time(0);
    while (length--) {
        // splitmix64
        uint64_t x = state += 0x9E3779B97F4A7C15;
        x = (x ^ x >> 30) * 0xBF58476D1CE4E5B9; x = (x ^ x >> 27) * 0x94D049BB133111EB;
        *to++ = x ^ x >> 31;
    }
    return 0;
}

#define TEXT(x) TEXT_(x)
#define TEXT_(x) #x

static int engine_begin(void) {
    static const JSMallocFunctions memory = { of_calloc, of_malloc, of_free, of_realloc, of_size };
    static const JSRuntimeOptions options = { JS_RUNTIME_OPTIONS_VERSION, &memory, NULL, of_random, NULL, of_clock, of_watch, of_zone };
    static const JSClassDef def = { "GameObject", .finalizer = finalize };
    if (!(rt = JS_NewRuntime3(&options)) || !(ctx = JS_NewContext(rt))) return 0;
    JS_NewClassID(rt, &class);
    if (JS_NewClass(rt, class, &def) < 0) return 0;
    // A function that calls itself without end is a RangeError then, which a script can catch. The limits of the store would stop the whole engine.
    JS_SetMaxStackSize(rt, STACK);
    JS_SetHostPromiseRejectionTracker(rt, rejected, NULL);
    JSValue global = JS_GetGlobalObject(ctx), console = JS_NewObject(ctx);
    static const char names[][6] = { "log", "info", "warn", "error" };
    for (int i = 0; i < 4; i++) JS_SetPropertyStr(ctx, console, names[i], JS_NewCFunction(ctx, print, names[i], 1));
    // Which engine this is, for a report of a fault. ENGINE comes from build.sh: the original, or the one with quickjs.patch.
    JS_DefinePropertyValueStr(ctx, console, "engine", JS_NewString(ctx, "QuickJS-ng " TEXT(QJS_VERSION_MAJOR) "." TEXT(QJS_VERSION_MINOR) "." TEXT(QJS_VERSION_PATCH) ", " ENGINE), 0);
    JS_SetPropertyStr(ctx, global, "console", console);
    JS_FreeValue(ctx, global);
    return 1;
}

static int engine_type(int type) {
    struct g_type *t = &g_types[type];
    protos = realloc(protos, (type + 1) * sizeof *protos); atoms = realloc(atoms, g_member_count * sizeof *atoms);
    if (!protos || !atoms) return 0;
    protos[type] = t->kind == 'c' ? JS_NewObject(ctx) : JS_UNDEFINED;
    for (int i = t->first; i < t->first + t->count; i++) {
        struct g_member *m = &g_members[i];
        atoms[i] = JS_NewAtomLen(ctx, m->name, m->length);
        JSCFunctionType f;
        if (m->kind == 'm' || m->kind == 'a') {
            f.generic_magic = method;
            JS_DefinePropertyValue(ctx, protos[type], atoms[i], JS_NewCFunction2(ctx, f.generic, m->name, 0, JS_CFUNC_generic_magic, i), JS_PROP_CONFIGURABLE);
        } else if (m->kind == 'g' || m->kind == 's') {
            // The setter comes right behind the getter.
            int reads = m->kind == 'g', writes = !reads || i + 1 < t->first + t->count && m[1].kind == 's' && m[1].length == m->length && !memcmp(m[1].name, m->name, m->length);
            f.getter_magic = getter;
            JSValue get = reads ? JS_NewCFunction2(ctx, f.generic, m->name, 0, JS_CFUNC_getter_magic, i) : JS_UNDEFINED;
            f.setter_magic = setter;
            JSValue set = writes ? JS_NewCFunction2(ctx, f.generic, m->name, 1, JS_CFUNC_setter_magic, i + reads) : JS_UNDEFINED;
            JS_DefinePropertyGetSet(ctx, protos[type], atoms[i], get, set, JS_PROP_ENUMERABLE | JS_PROP_CONFIGURABLE);
            if (reads && writes) { atoms[i + 1] = JS_DupAtom(ctx, atoms[i]); i++; }
        }
    }
    if (t->kind == 'c') JS_FreezeObject(ctx, protos[type]);
    return 1;
}

static int engine_root(int object, int type, const char *name) {
    JSValue global = JS_GetGlobalObject(ctx);
    int r = JS_DefinePropertyValueStr(ctx, global, name, object_of(object, type), JS_PROP_CONFIGURABLE | JS_PROP_WRITABLE | JS_PROP_ENUMERABLE);
    JS_FreeValue(ctx, global);
    return r >= 0;
}

// ---- C# calls

// The text of an error: what it says, and in further lines the calls.
static void put_error(JSValue e) {
    int at = g_used;
    g_put_head(G_TEXT, 0);
    for (int part = 0; part < 2; part++) {
        JSValue v = part ? JS_IsError(e) ? JS_GetPropertyStr(ctx, e, "stack") : JS_UNDEFINED : JS_DupValue(ctx, e);
        size_t length;
        const char *s = JS_IsUndefined(v) || JS_IsException(v) ? NULL : JS_ToCStringLen(ctx, &length, v);
        if (s) {
            g_room((int)length + 1);
            if (part) g_bytes[g_used++] = '\n';
            memcpy(g_bytes + g_used, s, length); g_used += (int)length;
            JS_FreeCString(ctx, s);
        }
        else JS_FreeValue(ctx, JS_GetException(ctx));
        JS_FreeValue(ctx, v);
    }
    g_set(at + 1, g_used - at - 5);
    JS_FreeValue(ctx, e);
}

static void report(JSValue e) {
    int at = g_used;
    put_error(e);
    int length = g_used - at - 5;
    g_used = at;
    guest_failed((char *)g_bytes + at + 5, length);
}

// What promises do next. Only the outermost call lets them: a script that is in the middle of something does not expect it.
static void jobs(void) {
    if (depth > 1) return;
    JSContext *c;
    for (int r; (r = JS_ExecutePendingJob(rt, &c)); ) if (r < 0) report(JS_GetException(ctx));
}

static void end_turn(void) {
    if (depth == 1) while (lost_count) {
        struct lost one = lost[--lost_count];
        JS_FreeValue(ctx, one.promise);
        report(one.reason);
    }
    depth--;
}

// The answer for C#. is_script: v is the promise of a script, whose value stands in an object.
static void *answer(JSValue v, int start, int is_script) {
    jobs();
    for (int first = is_script; JS_IsPromise(v); first = 0) {
        JSValue promise = v;
        int state = JS_PromiseState(ctx, promise);
        v = state == JS_PROMISE_PENDING ? JS_NULL : JS_PromiseResult(ctx, promise);
        if (state == JS_PROMISE_REJECTED) {
            rejected(ctx, promise, JS_UNDEFINED, true, NULL);
            JS_Throw(ctx, v);
            v = JS_EXCEPTION;
        } else if (state == JS_PROMISE_FULFILLED && first) {
            JSValue value = JS_GetPropertyStr(ctx, v, "value");
            JS_FreeValue(ctx, v);
            v = value;
        }
        JS_FreeValue(ctx, promise);
    }
    g_used = start;
    int at = g_open(G_GOOD);
    int is_error = JS_IsException(v), had = answers;
    answers = 1;
    int bad = !is_error && put(v, 0) < 0;
    // A script inside of this one can have ended meanwhile.
    answers = had;
    if (bad) {
        g_used = at + 5;
        // The last line of a script has some value, such as a function, and nobody asked for it.
        if (is_script) { JS_FreeValue(ctx, JS_GetException(ctx)); g_put(G_NULL); }
        else is_error = 1;
    }
    if (is_error) {
        g_used = at + 4;
        g_put(G_BAD);
        put_error(JS_GetException(ctx));
    }
    JS_FreeValue(ctx, v);
    // The answer stays where it is while the game hears of the rest.
    end_turn();
    return g_close(at);
}

// Two texts: the name and the script.
GUEST_EXPORT("guest_run") void *guest_run(void *from, int length) {
    int start = g_take(from, length), at = start + 2, size, name_size;
    release(floor_);
    int name = g_text(&at, &name_size);
    at++;
    int code = g_text(&at, &size);
    // QuickJS wants a 0 behind each. The row can move while the script runs, so it gets a copy.
    char *text = malloc(size + name_size + 2);
    if (!text) __builtin_trap();
    memcpy(text, g_bytes + code, size); text[size] = 0;
    memcpy(text + size + 1, g_bytes + name, name_size); text[size + 1 + name_size] = 0;
    g_used = start;
    depth++;
    JSValue r = JS_Eval(ctx, text, size, text + size + 1, JS_EVAL_TYPE_GLOBAL | JS_EVAL_FLAG_ASYNC);
    free(text);
    return answer(r, start, 1);
}

// The name of a function, and its arguments until the end.
GUEST_EXPORT("guest_call") void *guest_call(void *from, int length) {
    int start = g_take(from, length), at = start + 2, end = start + length, size, count = 0;
    int name = g_text(&at, &size);
    release(floor_);
    JSValue *values = NULL, global = JS_GetGlobalObject(ctx), owner = JS_UNDEFINED, r;
    int room = 0;
    depth++;
    JSAtom atom = JS_NewAtomLen(ctx, (char *)g_bytes + name, size);
    JSValue f = JS_GetProperty(ctx, global, atom);
    JS_FreeAtom(ctx, atom);
    if (JS_IsUndefined(f)) {
        // const and let do not stand in the global object, and a name can have dots: shop.open is called with shop as this.
        int is = size > 0, dot = 0;
        for (int i = 0; i < size; i++) { uint8_t c = g_bytes[name + i]; if (c == '.') dot = i; is &= c == '.' || c == '_' || c == '$' || c >= 128 || (c | 32) >= 'a' && (c | 32) <= 'z' || c >= '0' && c <= '9'; }
        char *text = malloc(size + 1);
        if (!text) __builtin_trap();
        memcpy(text, g_bytes + name, size); text[size] = 0;
        if (is && dot) {
            text[dot] = 0;
            owner = JS_Eval(ctx, text, dot, "call", JS_EVAL_TYPE_GLOBAL);
            text[dot] = '.';
            if (JS_IsException(owner) || JS_IsNull(owner)) owner = JS_UNDEFINED;
            if (!JS_IsUndefined(owner)) f = JS_GetPropertyStr(ctx, owner, text + dot + 1);
        } else if (is) f = JS_Eval(ctx, text, size, "call", JS_EVAL_TYPE_GLOBAL);
        if (!JS_IsFunction(ctx, f)) {
            JS_FreeValue(ctx, f); JS_FreeValue(ctx, JS_GetException(ctx));
            f = JS_EXCEPTION; JS_ThrowReferenceError(ctx, "scripts have no function %s", text);
        }
        free(text);
    }
    int bad = JS_IsException(f);
    // Also when there is no such function: only who has read an object can let go of it.
    while (at < end) {
        values = more(values, count, &room, sizeof *values);
        values[count] = get(&at);
        if (JS_IsException(values[count++])) { bad = 1; break; }
    }
    g_used = start;
    r = bad ? JS_EXCEPTION : JS_Call(ctx, f, owner, count, values);
    while (count) JS_FreeValue(ctx, values[--count]);
    free(values);
    JS_FreeValue(ctx, f); JS_FreeValue(ctx, owner); JS_FreeValue(ctx, global);
    return answer(r, start, 0);
}

// An answer that comes later.
GUEST_EXPORT("guest_done") void guest_done(int id, void *from, int length) {
    int start = g_take(from, length), at = start + 1;
    release(floor_);
    struct waiting *one = asked(id);
    if (!one) { if (g_bytes[start] == G_GOOD) JS_FreeValue(ctx, get(&at)); g_used = start; return; }
    struct waiting w = *one;
    answered(one);
    int status = g_bytes[start];
    JSValue v = status == G_GOOD ? get(&at) : error_of(status, &at);
    int bad = status != G_GOOD;
    if (JS_IsException(v)) { v = JS_GetException(ctx); bad = 1; }
    g_used = start;
    depth++;
    JS_FreeValue(ctx, JS_Call(ctx, w.resolve[bad], JS_UNDEFINED, 1, &v));
    JS_FreeValue(ctx, v); JS_FreeValue(ctx, w.resolve[0]); JS_FreeValue(ctx, w.resolve[1]);
    jobs();
    end_turn();
}

GUEST_EXPORT("guest_collect") void guest_collect(void) { release(floor_); JS_RunGC(rt); give_back(); }

// After a saved state: the objects of that time are gone, and nobody answers what was asked.
GUEST_EXPORT("guest_forget") int guest_forget(void) {
    for (int i = g_root_count + 1; i < live_count; i++) if (!JS_IsUndefined(live[i])) { JS_SetOpaque(live[i], NULL); live[i] = JS_UNDEFINED; }
    held_count = floor_ = 0;
    while (waiting_count) { struct waiting *w = &waiting[--waiting_count]; if (JS_IsUndefined(w->resolve[0])) continue; JS_FreeValue(ctx, w->resolve[0]); JS_FreeValue(ctx, w->resolve[1]); }
    waiting_dead = 0;
    return g_sum;
}
