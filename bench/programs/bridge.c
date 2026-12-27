// For guests.sh: QuickJS with the functions of one class behind the typed imports of its .wit file. This is what a generator would write for the class Border of Guests.cs. So C# needs only the half for plugins, and which script engine it is stays a matter of the module.
// The other way, plugins/guests/quickjs.c, sends every call to C# as a row of bytes, and knows the class when it starts.
#include "quickjs.h"
#include <stdlib.h>
#include <string.h>
#define WIT(name) __attribute__((import_module("guest:b/b"), import_name(name)))
#define EXPORT(name) __attribute__((export_name(name), visibility("default")))
typedef struct { const char *name; int length, price; double weight; } Row;
WIT("add") double add(double a, double b);
WIT("say") void say(const char *text, int length, int *to);
WIT("rows") void rows(int *to);
WIT("count") int count(const Row *rows, int count);
int qjs_init(void);
JSContext *qjs_get_context_ptr(void);
EXPORT("cabi_realloc") void *cabi_realloc(void *old, int was, int align, int size) { void *r = realloc(old, size); if (!r) __builtin_trap(); return r; }

// What the published engine asks its host for, as in quickjs.c. Nothing here needs it.
EXPORT("host_call") void *host_call(const char *name, int length, void *self, int count, void *values) { return NULL; }
EXPORT("host_interrupt") int host_interrupt(void) { return 0; }
EXPORT("host_get_timezone_offset") int host_get_timezone_offset(int high, int low) { return 0; }
EXPORT("host_promise_rejection") void host_promise_rejection(void *promise, void *reason, int is_handled) { }
EXPORT("host_module_normalize") void *host_module_normalize(const char *base, const char *name) { return NULL; }
EXPORT("host_module_load") void *host_module_load(const char *name, void *length) { return NULL; }

static JSAtom names[3];
#define ARGUMENTS JSContext *c, JSValueConst this, int n, JSValueConst *v
static JSValue wrong(JSContext *c) { return JS_ThrowTypeError(c, "wrong arguments"); }

static JSValue js_add(ARGUMENTS) {
    double a, b;
    if (n < 2 || !JS_IsNumber(v[0]) || !JS_IsNumber(v[1]) || JS_ToFloat64(c, &a, v[0]) || JS_ToFloat64(c, &b, v[1])) return wrong(c);
    return JS_NewFloat64(c, add(a, b));
}

static JSValue js_say(ARGUMENTS) {
    size_t length;
    int to[2];
    const char *text = n > 0 && JS_IsString(v[0]) ? JS_ToCStringLen(c, &length, v[0]) : NULL;
    if (!text) return wrong(c);
    say(text, length, to);
    JS_FreeCString(c, text);
    JSValue r = JS_NewStringLen(c, (char *)to[0], to[1]);
    if (to[1]) free((void *)to[0]);
    return r;
}

static JSValue js_rows(ARGUMENTS) {
    int to[2];
    rows(to);
    Row *all = (Row *)to[0];
    JSValue r = JS_NewArray(c);
    for (int i = 0; i < to[1]; i++) {
        JSValue one = JS_NewObject(c);
        JS_DefinePropertyValue(c, one, names[0], JS_NewStringLen(c, all[i].name, all[i].length), JS_PROP_C_W_E);
        JS_DefinePropertyValue(c, one, names[1], JS_NewInt32(c, all[i].price), JS_PROP_C_W_E);
        JS_DefinePropertyValue(c, one, names[2], JS_NewFloat64(c, all[i].weight), JS_PROP_C_W_E);
        if (all[i].length) free((void *)all[i].name);
        JS_DefinePropertyValueUint32(c, r, i, one, JS_PROP_C_W_E);
    }
    if (to[1]) free(all);
    return r;
}

static JSValue js_count(ARGUMENTS) {
    int64_t length;
    if (n < 1 || !JS_IsArray(v[0]) || JS_GetLength(c, v[0], &length) < 0 || length > 1000000) return wrong(c);
    Row *all = calloc(length + 1, sizeof *all);
    if (!all) __builtin_trap();
    int bad = 0, got = 0;
    for (; got < length && !bad; got++) {
        JSValue one = JS_GetPropertyUint32(c, v[0], got), field = JS_GetProperty(c, one, names[0]);
        size_t size = 0;
        all[got].name = JS_IsString(field) ? JS_ToCStringLen(c, &size, field) : NULL;
        all[got].length = size;
        bad |= !all[got].name;
        JS_FreeValue(c, field);
        field = JS_GetProperty(c, one, names[1]); bad |= !JS_IsNumber(field) || JS_ToInt32(c, &all[got].price, field); JS_FreeValue(c, field);
        field = JS_GetProperty(c, one, names[2]); bad |= !JS_IsNumber(field) || JS_ToFloat64(c, &all[got].weight, field); JS_FreeValue(c, field);
        JS_FreeValue(c, one);
    }
    int r = bad ? 0 : count(all, got);
    for (int i = 0; i < got; i++) if (all[i].name) JS_FreeCString(c, all[i].name);
    free(all);
    return bad ? wrong(c) : JS_NewInt32(c, r);
}

// Starts the engine and runs a script, which is made of texts here because the module that is joined can have no pointers in its data.
EXPORT("guest_begin") int begin(char *script, int length) {
    if (qjs_init() < 0) return 0;
    JSContext *c = qjs_get_context_ptr();
    JSValue global = JS_GetGlobalObject(c), b = JS_NewObject(c);
    names[0] = JS_NewAtom(c, "name"); names[1] = JS_NewAtom(c, "price"); names[2] = JS_NewAtom(c, "weight");
    JS_SetPropertyStr(c, b, "add", JS_NewCFunction(c, js_add, "add", 2));
    JS_SetPropertyStr(c, b, "say", JS_NewCFunction(c, js_say, "say", 1));
    JS_SetPropertyStr(c, b, "rows", JS_NewCFunction(c, js_rows, "rows", 0));
    JS_SetPropertyStr(c, b, "count", JS_NewCFunction(c, js_count, "count", 1));
    JS_SetPropertyStr(c, global, "b", b);
    script[length] = 0;
    JSValue r = JS_Eval(c, script, length, "script", JS_EVAL_TYPE_GLOBAL);
    int good = !JS_IsException(r);
    JS_FreeValue(c, r); JS_FreeValue(c, global);
    return good;
}

EXPORT("guest_loop") int loop(const char *name, int length, int n) {
    JSContext *c = qjs_get_context_ptr();
    JSValue global = JS_GetGlobalObject(c);
    JSAtom atom = JS_NewAtomLen(c, name, length);
    JSValue f = JS_GetProperty(c, global, atom), one = JS_NewInt32(c, n), r = JS_Call(c, f, global, 1, &one);
    int good = !JS_IsException(r);
    JS_FreeAtom(c, atom); JS_FreeValue(c, r); JS_FreeValue(c, f); JS_FreeValue(c, global);
    return good;
}
