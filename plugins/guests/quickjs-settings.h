// What QuickJS takes from its system, and what the compiler has to know of its functions: the compiler reads this before each file. No line of QuickJS changes for it.
#include <stdio.h>
#include <unistd.h>
#include "quickjs.h"
// Lines for who works on QuickJS. With them the module asks for files, a clock to wait for and an end of the process.
#define printf(...) ((void)0)
#define fprintf(...) ((void)0)
#define putchar(c) ((void)(c))
#define fputc(c, f) ((void)(c), (void)(f))
#define fwrite(from, size, count, f) ((void)(from), (void)(f))
// The way that QuickJS takes for WebAssembly when Emscripten builds it: one switch in its main loop, and no table of addresses. 5 % less time here.
#define EMSCRIPTEN
// quickjs.c gives the time and the random bytes. Without these two lines the module would also know how to ask WASI, which a new project has not.
#define QJS_DISABLE_OS_CLOCK
#define getentropy(to, size) (-1)
// The C library locks a file before it writes a number into a text, and can wait there for another thread. There is none, and with the wait the module would ask for a clock to wait for.
__attribute__((weak)) int __lockfile(FILE *f) { return 0; }
__attribute__((weak)) void __unlockfile(FILE *f) { }

// Depth. QuickJS measures how much of the stack in memory is used, and throws a RangeError in time. But WebAssembly keeps most of a frame where nobody can measure it: a script with 100,000 brackets took nearly nothing of that stack, and ended all calls that PocketWasm allows, and with them the engine. So each function that looks takes some of it,
#define __builtin_frame_address(level) ({ char room[64]; __asm__ volatile("" : : "r"(room)); (void *)room; })
// and those that go deep without a look keep their variables there. docs/research/scripts/quickjs/deep.mjs has 91 ways to go deep.
#define DEEP __attribute__((noinline, optnone))
typedef struct JSParseState JSParseState;
static int DEEP js_parse_unary(JSParseState *s, int parse_flags);
static int DEEP js_parse_assign_expr2(JSParseState *s, int parse_flags);
static int DEEP js_parse_expr_binary(JSParseState *s, int level, int parse_flags);
static int DEEP js_proxy_has(JSContext *ctx, JSValueConst obj, JSAtom atom);
static JSValue DEEP js_proxy_getPrototypeOf(JSContext *ctx, JSValueConst obj);
static int DEEP js_proxy_get_own_property_names(JSContext *ctx, JSPropertyEnum **ptab, uint32_t *plen, JSValueConst obj);

// Speed: four that are worth their place inside of who calls them, 1.7 % of the steps for 0.6 KB.
#define INSIDE __attribute__((always_inline))
typedef struct JSObject JSObject;
static void INSIDE *js_arena_malloc(JSRuntime *rt, size_t size);
static void INSIDE js_arena_free(JSRuntime *rt, void *ptr);
static size_t INSIDE js_arena_usable_size(JSRuntime *rt, const void *ptr);
static int INSIDE JS_CreateProperty(JSContext *ctx, JSObject *p, JSAtom prop, JSValueConst val, JSValueConst getter, JSValueConst setter, int flags);
