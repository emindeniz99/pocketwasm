// guest.h: what a script engine needs to use the game's classes with [Guest]. docs/guests.md describes the bytes. An engine includes it once and adds a small file: quickjs.c, lua.c.
//
// The engine gives before the include:   GUEST_REALLOC(at, size), as realloc of C.
// It writes the functions below that begin with "engine_", and the exports guest_run, guest_call, guest_done, guest_collect and guest_forget.
#include <stddef.h>
#include <stdint.h>

#define GUEST_IMPORT(name) __attribute__((import_module("guest"), import_name(name)))
#define GUEST_EXPORT(name) __attribute__((export_name(name), visibility("default")))

// ---- C#

// A script uses member number m of an object. The arguments are length bytes at a place; the answer goes to the same place, where there is room for so many bytes. Gives the length of the answer. Below zero: nothing was written, because there is too little room, or because C# called the engine meanwhile and the place may be old. Then guest_answer writes it.
GUEST_IMPORT("call") int guest_call_(int object, int member, void *at, int length, int room);
GUEST_IMPORT("answer") void guest_answer(void *at);
// The engine lets go of an object that it got so many times. When C# sends it once more at the same moment, C# has a higher number and keeps it.
GUEST_IMPORT("drop") void guest_drop(int object, int times);
// A script gave up the question of this number: nobody waits for its answer.
GUEST_IMPORT("leave") void guest_leave(int id);
// An error that no call of C# can give back, and a line of a script.
GUEST_IMPORT("failed") void guest_failed(const char *text, int length);
GUEST_IMPORT("print") void guest_print(const char *text, int length);
// The time in nanoseconds: 0 since 1970, 1 of a clock that nobody sets. So an engine needs no WASI, which a new project has not.
GUEST_IMPORT("time") int64_t guest_time(int clock);

// ---- the kinds of values

enum { G_NULL, G_FALSE, G_TRUE, G_WHOLE, G_LONG, G_FLOAT, G_TEXT, G_BYTES, G_LIST, G_RECORD, G_SHAPE, G_OBJECT };
// How an answer begins: a value follows; the text of an error; the number of an answer that comes later; the text of an error about a wrong value.
enum { G_GOOD, G_BAD, G_LATER, G_WRONG };
enum { G_DEEP = 100 };

// ---- what was given

// A type is a class or the fields of a struct. kind: c or r.
struct g_type { char kind; int root, first, count; const char *name; };
// g: reads, s: sets, m: a method, a: one whose answer comes later, f: a field.
struct g_member { char kind; int type, number, length; const char *name; };

static struct g_type *g_types;
static struct g_member *g_members;
static int g_type_count, g_member_count, g_root_count;
// Of the types and members, as C# has it. guest_forget gives it back: a member is only a number in a saved state, and the next version of the game can have another one there.
static int g_sum;

// What the engine makes of it. Each gives 0 when there is no memory.
static int engine_begin(void);
static int engine_type(int type);
static int engine_member(int member);
static int engine_root(int object, int type, const char *name);

// ---- a row of bytes. Calls can begin while others are open, so each uses what is behind the one before. It can move: use places, not pointers.

static uint8_t *g_bytes;
static int g_size, g_used;

static void g_room(int more) {
    if (more >= 0 && more <= g_size - g_used) return;
    // The limit of the store comes long before. A trap ends the script there, and C# goes back to a good state.
    if (more < 0 || more > 0x3fffffff - g_used) __builtin_trap();
    int size = g_size * 2 > g_used + more ? g_size * 2 : g_used + more + 1024;
    if (!(g_bytes = GUEST_REALLOC(g_bytes, size))) __builtin_trap();
    g_size = size;
}

static void g_set(int at, int x) { __builtin_memcpy(g_bytes + at, &x, 4); }
static int g_int(int *at) { int x; __builtin_memcpy(&x, g_bytes + *at, 4); *at += 4; return x; }
static int64_t g_long(int *at) { int64_t x; __builtin_memcpy(&x, g_bytes + *at, 8); *at += 8; return x; }
static double g_float(int *at) { double x; __builtin_memcpy(&x, g_bytes + *at, 8); *at += 8; return x; }
// The place of a text or of bytes.
static int g_text(int *at, int *length) { *length = g_int(at); int r = *at; *at += *length; return r; }

static void g_put(int kind) { g_room(1); g_bytes[g_used++] = kind; }
static void g_put_head(int kind, int x) { g_room(5); g_bytes[g_used] = kind; g_set(g_used + 1, x); g_used += 5; }
static void g_put_float(double x) { g_room(9); g_bytes[g_used] = G_FLOAT; __builtin_memcpy(g_bytes + g_used + 1, &x, 8); g_used += 9; }
static void g_put_long(int64_t x) {
    if (x == (int32_t)x) { g_put_head(G_WHOLE, (int32_t)x); return; }
    g_room(9); g_bytes[g_used] = G_LONG; __builtin_memcpy(g_bytes + g_used + 1, &x, 8); g_used += 9;
}
static void g_put_text(int kind, const void *text, size_t length) {
    if (length > 0x3fffffff) __builtin_trap();
    g_room(5 + (int)length); g_put_head(kind, (int)length);
    __builtin_memcpy(g_bytes + g_used, text, length); g_used += (int)length;
}

// Sends what stands from a place on, and gives how the answer begins. The answer stands behind *at, and g_used behind the answer.
static int g_send(int object, int member, int start, int *at) {
    int length = g_used - start;
    g_room(256);
    int size = guest_call_(object, member, g_bytes + start, length, g_size - start);
    g_used = start;
    if (size < 0) { size = -size; g_room(size); guest_answer(g_bytes + start); }
    g_used = start + size;
    *at = start + 1;
    return g_bytes[start];
}

// An answer for C#: its length stands in front.
static int g_open(int status) { int at = g_used; g_room(5); g_bytes[at + 4] = status; g_used += 5; return at; }
static void *g_close(int at) { g_set(at, g_used - at - 4); g_used = at; return g_bytes + at; }

// ---- for C#

// Room for so many bytes that C# writes next. It calls the function for them at once. In a new engine guest_room(0) is 0, and C# knows by it that guest_start has to come.
GUEST_EXPORT("guest_room") void *guest_room(int length) { g_room(length); return g_bytes + g_used; }

// Takes them: gives their place.
static int g_take(void *at, int length) { int r = (int)((uint8_t *)at - g_bytes); g_used = r + length; return r; }

// Everything that was given, as text: "c Hero" or "r Offer" begins a type, the lines behind it are its members, and "o game 0" is an object of type 0 that scripts begin with. The text stays: names point into it.
GUEST_EXPORT("guest_start") int guest_start(const char *from, int length, int sum) {
    g_sum = sum;
    char *text = GUEST_REALLOC(NULL, length + 1);
    if (!text) return 0;
    __builtin_memcpy(text, from, length); text[length] = 0;
    int types = 0, members = 0;
    for (int i = 0; i < length; i++) if (i == 0 || text[i - 1] == '\n') { if (text[i] == 'c' || text[i] == 'r') types++; else if (text[i] != 'o') members++; }
    g_types = GUEST_REALLOC(NULL, (types + 1) * sizeof *g_types); g_members = GUEST_REALLOC(NULL, (members + 1) * sizeof *g_members);
    if (!g_types || !g_members || !engine_begin()) return 0;
    for (int i = 0; i < length; ) {
        char kind = text[i], *name = text + i + 2;
        int end = i;
        while (text[end] != '\n' && end < length) end++;
        text[end] = 0;
        if (kind == 'c' || kind == 'r') {
            if (g_type_count && !engine_type(g_type_count - 1)) return 0;
            g_types[g_type_count++] = (struct g_type) { kind, 0, g_member_count, 0, name };
        } else if (kind != 'o') {
            struct g_type *t = &g_types[g_type_count - 1];
            g_members[g_member_count++] = (struct g_member) { kind, g_type_count - 1, t->count++, (int)(text + end - name), name };
        } else {
            if (!g_root_count && !engine_type(g_type_count - 1)) return 0;
            char *number = text + end; int type = 0;
            while (number[-1] != ' ') number--;
            number[-1] = 0;
            for (; *number; number++) type = type * 10 + *number - '0';
            g_types[type].root = ++g_root_count;
            if (!engine_root(g_root_count, type, name)) return 0;
        }
        i = end + 1;
    }
    return 1;
}
