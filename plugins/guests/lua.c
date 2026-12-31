// lua.c: the game's classes in Lua 5.5. build.sh compiles it with the sources of lua.org, without the libraries io, os, package and debug.
// A script runs in a coroutine of its own, so a function whose answer comes later waits in the middle of a line, and other scripts go on.
#include <stdlib.h>
#include <string.h>
#include "lauxlib.h"
#include "lua.h"
#include "lualib.h"
#define GUEST_REALLOC realloc
#include "guest.h"
#include "heap.h"

// times: how often C# sent it since this one is there. turn: that of forget below.
struct object { int number, type, times, turn; };

static lua_State *L;

// An object from before a saved state names nobody. Lua can still have it, also when nothing holds it any more.
static int turn;

// Keys of the registry.
static const char k_live, k_types, k_names, k_waiting, k_answer;

static void push(lua_State *S, int *at);

// ---- objects

// The script's object for each number, as long as something else holds it.
static void live_table(lua_State *S) { lua_newtable(S); lua_newtable(S); lua_pushstring(S, "v"); lua_setfield(S, -2, "__mode"); lua_setmetatable(S, -2); lua_rawsetp(S, LUA_REGISTRYINDEX, &k_live); }

static int number_of(struct object *o) { return o->turn == turn || o->number <= g_root_count ? o->number : 0; }

static int collected(lua_State *S) {
    struct object *o = lua_touserdata(S, 1);
    if (number_of(o)) guest_drop(o->number, o->times);
    o->number = 0;
    return 0;
}

static void push_object(lua_State *S, int number, int type) {
    lua_rawgetp(S, LUA_REGISTRYINDEX, &k_live);
    // Lua takes one out as soon as nothing holds it, and calls collected later. The next one then counts from the beginning.
    if (lua_rawgeti(S, -1, number) == LUA_TUSERDATA) { ((struct object *)lua_touserdata(S, -1))->times++; lua_remove(S, -2); return; }
    lua_pop(S, 1);
    struct object *o = lua_newuserdatauv(S, sizeof *o, 0);
    *o = (struct object) { number, type, 1, turn };
    lua_rawgetp(S, LUA_REGISTRYINDEX, &k_types);
    lua_rawgeti(S, -1, type + 1);
    lua_setmetatable(S, -3);
    lua_pop(S, 1);
    lua_pushvalue(S, -1);
    lua_rawseti(S, -3, number);
    lua_remove(S, -2);
}

// ---- values. Only what stands in a table itself counts: no function of a script runs in between.

static const char *put(lua_State *S, int i, int deep) {
    size_t length;
    switch (lua_type(S, i)) {
    case LUA_TNIL: g_put(G_NULL); return NULL;
    case LUA_TBOOLEAN: g_put(lua_toboolean(S, i) ? G_TRUE : G_FALSE); return NULL;
    case LUA_TNUMBER: if (lua_isinteger(S, i)) g_put_long(lua_tointeger(S, i)); else g_put_float(lua_tonumber(S, i)); return NULL;
    case LUA_TSTRING: { const char *s = lua_tolstring(S, i, &length); g_put_text(G_TEXT, s, length); return NULL; }
    case LUA_TUSERDATA: {
        struct object *o = lua_touserdata(S, i);
        if (!number_of(o)) return "the game has let go of this object";
        g_put_head(G_OBJECT, o->number);
        return NULL;
    }
    case LUA_TTABLE: {
        if (deep > G_DEEP) return "a value for the game is nested more than 100 deep";
        if (!lua_checkstack(S, 8)) return "a value for the game is nested too deep";
        const char *bad = NULL;
        i = lua_absindex(S, i);
        lua_Unsigned count = lua_rawlen(S, i);
        if (count > 0x3fffffff) return "a list for the game is too long";
        if (count) {
            g_put_head(G_LIST, (int)count);
            for (lua_Unsigned k = 1; k <= count && !bad; k++) { lua_rawgeti(S, i, k); bad = put(S, -1, deep + 1); lua_pop(S, 1); }
            // Names stand behind the list. They would get lost without a word.
            lua_pushinteger(S, count);
            if (!bad && lua_next(S, i)) { if (lua_type(S, -2) == LUA_TSTRING) bad = "a table for the game is a list and has names too"; lua_pop(S, 2); }
            return bad;
        }
        int at = g_used, fields = 0;
        g_put_head(G_RECORD, 0);
        for (lua_pushnil(S); lua_next(S, i); lua_pop(S, 1), fields++) {
            if (lua_type(S, -2) != LUA_TSTRING) bad = "a table for the game has a key that is no text";
            else { const char *s = lua_tolstring(S, -2, &length); g_put_text(G_TEXT, s, length); bad = put(S, -1, deep + 1); }
            if (bad) { lua_pop(S, 2); return bad; }
        }
        g_set(at + 1, fields);
        return NULL;
    }
    case LUA_TFUNCTION: return "a function cannot go to the game";
    default: return "a coroutine cannot go to the game";
    }
}

static void push(lua_State *S, int *at) {
    int kind = g_bytes[(*at)++], n, text;
    luaL_checkstack(S, 8, "values of the game");
    switch (kind) {
    case G_NULL: lua_pushnil(S); return;
    case G_FALSE: case G_TRUE: lua_pushboolean(S, kind == G_TRUE); return;
    case G_WHOLE: lua_pushinteger(S, g_int(at)); return;
    case G_LONG: lua_pushinteger(S, g_long(at)); return;
    case G_FLOAT: lua_pushnumber(S, g_float(at)); return;
    case G_TEXT: case G_BYTES: text = g_text(at, &n); lua_pushlstring(S, (char *)g_bytes + text, n); return;
    case G_OBJECT: n = g_int(at); push_object(S, n, g_int(at)); return;
    case G_LIST:
        n = g_int(at);
        lua_createtable(S, n, 0);
        for (int i = 1; i <= n; i++) { push(S, at); lua_rawseti(S, -2, i); }
        return;
    case G_RECORD:
        n = g_int(at);
        lua_createtable(S, 0, n);
        while (n--) { push(S, at); push(S, at); lua_rawset(S, -3); }
        return;
    case G_SHAPE: {
        struct g_type *t = &g_types[g_int(at)];
        lua_createtable(S, 0, t->count);
        lua_rawgetp(S, LUA_REGISTRYINDEX, &k_names);
        for (int i = 0; i < t->count; i++) { lua_rawgeti(S, -1, t->first + i + 1); push(S, at); lua_rawset(S, -4); }
        lua_pop(S, 1);
        return;
    }
    default: __builtin_trap();
    }
}

// ---- members

// An error with the place in the script in front, as luaL_error writes it. The message is on the stack.
static int fail(lua_State *S) { luaL_where(S, 1); lua_insert(S, -2); lua_concat(S, 2); return lua_error(S); }

// The answer came: a mark, then true and the value, or false and the message.
static int answered(lua_State *S, int status, lua_KContext id) {
    if (lua_gettop(S) >= 3 && lua_touserdata(S, -3) == &k_answer) return lua_toboolean(S, -2) ? 1 : fail(S);
    lua_rawgetp(S, LUA_REGISTRYINDEX, &k_waiting);
    lua_pushnil(S);
    lua_rawseti(S, -2, id);
    guest_leave((int)id);
    return luaL_error(S, "this coroutine waits for an answer of the game, and a script resumed it");
}

// Arguments from number first on.
static int use(lua_State *S, int object, int m, int first) {
    // Before the game hears of it: its window would be open, and the answer would go nowhere.
    if (g_members[m].kind == 'a' && !lua_isyieldable(S)) return luaL_error(S, "%s answers later, and nothing can wait here", g_members[m].name);
    int start = g_used, at, count = lua_gettop(S);
    for (int i = first; i <= count; i++) {
        const char *bad = put(S, i, 0);
        if (bad) { g_used = start; return luaL_error(S, "%s", bad); }
    }
    int status = g_send(object, g_members[m].number, start, &at);
    if (status == G_GOOD) { push(S, &at); g_used = start; return 1; }
    if (status == G_LATER) {
        int id = g_int(&at);
        g_used = start;
        lua_rawgetp(S, LUA_REGISTRYINDEX, &k_waiting);
        lua_pushthread(S);
        lua_rawseti(S, -2, id);
        return lua_yieldk(S, 0, id, answered);
    }
    push(S, &at);
    g_used = start;
    return fail(S);
}

// Its object: before the colon, or the one that scripts begin with, for which a dot is enough. *first: where the arguments begin.
static int self(lua_State *S, int m, int *first) {
    struct object *o = lua_touserdata(S, 1);
    int type = g_members[m].type;
    *first = 1;
    if (o && o->type == type) { *first = 2; return number_of(o) ? o->number : luaL_error(S, "the game has let go of this object"); }
    if (g_types[type].root) return g_types[type].root;
    return luaL_error(S, o ? "%s is of %s, and this object is not" : "%s needs its object of the game: write a colon, %s:%s", g_members[m].name, g_types[type].name, g_members[m].name);
}

static int method(lua_State *S) {
    int first, m = (int)lua_tointeger(S, lua_upvalueindex(1)), object = self(S, m, &first);
    return use(S, object, m, first);
}

// Reads: upvalue 1 has a function or the number of the member for each name.
static int index_(lua_State *S) {
    struct object *o = lua_touserdata(S, 1);
    lua_settop(S, 2);
    lua_rawget(S, lua_upvalueindex(1));
    if (!lua_isinteger(S, -1)) return 1;
    int m = (int)lua_tointeger(S, -1);
    if (!number_of(o)) return luaL_error(S, "the game has let go of this object");
    lua_settop(S, 1);
    return use(S, o->number, m, 2);
}

static int newindex(lua_State *S) {
    struct object *o = lua_touserdata(S, 1);
    lua_pushvalue(S, 2);
    lua_rawget(S, lua_upvalueindex(1));
    if (!lua_isinteger(S, -1)) return luaL_error(S, "%s has no %s that a script can set", g_types[o->type].name, luaL_tolstring(S, 2, NULL));
    int m = (int)lua_tointeger(S, -1);
    if (!number_of(o)) return luaL_error(S, "the game has let go of this object");
    lua_pop(S, 1);
    use(S, o->number, m, 3);
    return 0;
}

static int tostring(lua_State *S) { lua_pushstring(S, g_types[((struct object *)lua_touserdata(S, 1))->type].name); return 1; }

static int print(lua_State *S) {
    int count = lua_gettop(S);
    luaL_Buffer b;
    luaL_buffinit(S, &b);
    for (int i = 1; i <= count; i++) { if (i > 1) luaL_addchar(&b, '\t'); luaL_tolstring(S, i, NULL); luaL_addvalue(&b); }
    luaL_pushresult(&b);
    size_t length;
    const char *s = lua_tolstring(S, -1, &length);
    guest_print(s, (int)length);
    return 0;
}

// Lua's own load with text only: what a compiler of Lua wrote could break Lua itself. Upvalue 1: the function of the library.
static int load(lua_State *S) {
    if (lua_gettop(S) < 3) lua_settop(S, 3);
    lua_pushliteral(S, "t"); lua_replace(S, 3);
    lua_pushvalue(S, lua_upvalueindex(1)); lua_insert(S, 1);
    lua_call(S, lua_gettop(S) - 1, LUA_MULTRET);
    return lua_gettop(S);
}

// The coroutine whose name a script has: it does not serve again, for what the script keeps under that name is not for the next one.
static lua_State *known;

static int running(lua_State *S) { lua_pushboolean(S, lua_pushthread(S)); known = S; return 2; }

// ---- the start

static int engine_begin(void) {
    static const luaL_Reg libraries[] = { { LUA_GNAME, luaopen_base }, { LUA_COLIBNAME, luaopen_coroutine }, { LUA_TABLIBNAME, luaopen_table }, { LUA_STRLIBNAME, luaopen_string }, { LUA_MATHLIBNAME, luaopen_math }, { LUA_UTF8LIBNAME, luaopen_utf8 } };
    if (!(L = luaL_newstate())) return 0;
    for (int i = 0; i < 6; i++) { luaL_requiref(L, libraries[i].name, libraries[i].func, 1); lua_pop(L, 1); }
    lua_getglobal(L, "load"); lua_pushcclosure(L, load, 1); lua_setglobal(L, "load");
    lua_getglobal(L, LUA_COLIBNAME); lua_pushcfunction(L, running); lua_setfield(L, -2, "running"); lua_pop(L, 1);
    // There are no files.
    lua_pushnil(L); lua_setglobal(L, "dofile"); lua_pushnil(L); lua_setglobal(L, "loadfile");
    lua_pushcfunction(L, print); lua_setglobal(L, "print");
    live_table(L);
    lua_newtable(L); lua_rawsetp(L, LUA_REGISTRYINDEX, &k_types);
    lua_newtable(L); lua_rawsetp(L, LUA_REGISTRYINDEX, &k_names);
    lua_newtable(L); lua_rawsetp(L, LUA_REGISTRYINDEX, &k_waiting);
    return 1;
}

static int engine_type(int type) {
    struct g_type *t = &g_types[type];
    if (t->kind == 'r') {
        lua_rawgetp(L, LUA_REGISTRYINDEX, &k_names);
        for (int i = t->first; i < t->first + t->count; i++) { lua_pushlstring(L, g_members[i].name, g_members[i].length); lua_rawseti(L, -2, i + 1); }
        lua_pop(L, 1);
        return 1;
    }
    lua_rawgetp(L, LUA_REGISTRYINDEX, &k_types);
    lua_newtable(L); // the metatable
    lua_newtable(L); lua_newtable(L); // what can be read, what can be set
    for (int i = t->first; i < t->first + t->count; i++) {
        struct g_member *m = &g_members[i];
        lua_pushlstring(L, m->name, m->length);
        lua_pushinteger(L, i);
        if (m->kind == 'm' || m->kind == 'a') lua_pushcclosure(L, method, 1);
        lua_rawset(L, m->kind == 's' ? -3 : -4);
    }
    lua_pushcclosure(L, newindex, 1); lua_setfield(L, -3, "__newindex");
    lua_pushcclosure(L, index_, 1); lua_setfield(L, -2, "__index");
    lua_pushcfunction(L, collected); lua_setfield(L, -2, "__gc");
    lua_pushcfunction(L, tostring); lua_setfield(L, -2, "__tostring");
    lua_pushstring(L, t->name); lua_setfield(L, -2, "__name");
    // getmetatable gives this and not the table, so no script changes it.
    lua_pushboolean(L, 0); lua_setfield(L, -2, "__metatable");
    lua_rawseti(L, -2, type + 1);
    lua_pop(L, 1);
    return 1;
}

static int engine_root(int object, int type, const char *name) {
    push_object(L, object, type);
    lua_setglobal(L, name);
    return 1;
}

// ---- C# calls. Each function runs protected: an error outside of a script would end the module.

struct job { void *from; int length, id, at; };

// A coroutine for a call of C#. The last one that came to its end serves again: a new one takes longer than most calls.
static lua_State *idle;
static const char k_idle;

static lua_State *coroutine(lua_State *M) {
    lua_State *S = idle;
    idle = NULL;
    if (!S) return lua_newthread(M);
    lua_rawgetp(M, LUA_REGISTRYINDEX, &k_idle);
    return S;
}

// S stands at place i of the stack of M.
static void rest(lua_State *M, lua_State *S, int i) {
    lua_settop(S, 0);
    if (idle || S == known || lua_status(S) != LUA_OK) return;
    lua_pushvalue(M, i);
    lua_rawsetp(M, LUA_REGISTRYINDEX, &k_idle);
    idle = S;
}

// The text of the error on the stack of S, with its calls. Leaves it on the stack of M.
static void trace(lua_State *M, lua_State *S) {
    const char *s = luaL_tolstring(S, -1, NULL);
    luaL_traceback(M, S, s, 0);
    lua_pop(S, 1);
}

// Lets a coroutine run until it ends or waits. true: it ended, and its results are on its stack.
static int go(lua_State *M, lua_State *S, int count, int *n) {
    int status = lua_resume(S, M, count, n);
    if (status == LUA_YIELD) { lua_pop(S, *n); *n = 0; return 1; }
    return status == LUA_OK;
}

// The function and its arguments are on the stack of S. Writes the answer for C#.
static void start_(lua_State *M, lua_State *S, int count, struct job *j) {
    int n, start = g_used, good = go(M, S, count, &n), status = lua_status(S);
    g_used = start;
    int at = g_open(G_GOOD);
    const char *bad = NULL;
    if (good) {
        if (n && status == LUA_OK) bad = put(S, -n, 0); else g_put(G_NULL);
        if (bad) lua_pushstring(M, bad);
    } else trace(M, S);
    if (!good || bad) {
        size_t length;
        const char *s = lua_tolstring(M, -1, &length);
        g_used = at + 4;
        g_put(G_BAD);
        g_put_text(G_TEXT, s, length);
    }
    g_close(at);
    j->at = at;
}

static int run(lua_State *M) {
    struct job *j = lua_touserdata(M, 1);
    int start = g_take(j->from, j->length), at = start + 2, size, name_size, name = g_text(&at, &name_size);
    at++;
    int code = g_text(&at, &size);
    lua_State *S = coroutine(M);
    lua_pushliteral(M, "@");
    lua_pushlstring(M, (char *)g_bytes + name, name_size);
    lua_concat(M, 2);
    // A copy: while Lua reads it, it can collect a table of a script that has a function for that, and that one can move the row.
    lua_pushlstring(M, (char *)g_bytes + code, size);
    // Text only: what a compiler of Lua wrote could break Lua itself.
    int bad = luaL_loadbufferx(S, lua_tostring(M, -1), size, lua_tostring(M, -2), "t");
    g_used = start;
    if (bad) {
        size_t length;
        const char *s = lua_tolstring(S, -1, &length);
        j->at = g_open(G_BAD);
        g_put_text(G_TEXT, s, length);
        g_close(j->at);
    } else { start_(M, S, 0, j); if (g_bytes[j->at + 4] == G_GOOD) rest(M, S, 2); }
    return 0;
}

static int call(lua_State *M) {
    struct job *j = lua_touserdata(M, 1);
    int start = g_take(j->from, j->length), at = start + 2, end = start + j->length, size, name = g_text(&at, &size), count = 0;
    lua_State *S = coroutine(M);
    lua_pushlstring(M, (char *)g_bytes + name, size);
    // A name can have dots: shop.open.
    lua_rawgeti(M, LUA_REGISTRYINDEX, LUA_RIDX_GLOBALS);
    for (const char *part = lua_tostring(M, -2), *dot; part; part = dot ? dot + 1 : NULL) {
        dot = strchr(part, '.');
        if (!lua_istable(M, -1)) break;
        lua_pushlstring(M, part, dot ? (size_t)(dot - part) : strlen(part));
        lua_rawget(M, -2);
        lua_remove(M, -2);
    }
    int is = lua_isfunction(M, -1);
    lua_xmove(M, S, 1);
    // Also when there is no such function: only who has read an object can let go of it.
    while (at < end) { push(S, &at); count++; }
    g_used = start;
    if (!is) { rest(M, S, 2); return luaL_error(M, "scripts have no function %s", lua_tostring(M, 3)); }
    start_(M, S, count, j);
    if (g_bytes[j->at + 4] == G_GOOD) rest(M, S, 2);
    return 0;
}

static int done(lua_State *M) {
    struct job *j = lua_touserdata(M, 1);
    int start = g_take(j->from, j->length), at = start + 1, n;
    lua_rawgetp(M, LUA_REGISTRYINDEX, &k_waiting);
    if (lua_rawgeti(M, -1, j->id) != LUA_TTHREAD) { push(M, &at); g_used = start; return 0; }
    lua_pushnil(M);
    lua_rawseti(M, -3, j->id);
    lua_State *S = lua_tothread(M, -1);
    // The script can have closed it.
    if (lua_status(S) != LUA_YIELD) { push(M, &at); g_used = start; return 0; }
    lua_pushlightuserdata(S, (void *)&k_answer);
    lua_pushboolean(S, g_bytes[start] == G_GOOD);
    push(S, &at);
    g_used = start;
    if (go(M, S, 3, &n)) return 0;
    trace(M, S);
    size_t length;
    const char *s = lua_tolstring(M, -1, &length);
    guest_failed(s, (int)length);
    return 0;
}

static int collect(lua_State *M) { lua_gc(M, LUA_GCCOLLECT); lua_gc(M, LUA_GCCOLLECT); return 0; }

static int forget(lua_State *M) {
    turn++;
    live_table(M);
    lua_newtable(M); lua_rawsetp(M, LUA_REGISTRYINDEX, &k_waiting);
    return 0;
}

static void *protect(lua_CFunction f, void *from, int length, int id) {
    struct job j = { from, length, id, -1 };
    int start = g_used, top = lua_gettop(L);
    if (!lua_checkstack(L, 8)) __builtin_trap();
    lua_pushcfunction(L, f);
    lua_pushlightuserdata(L, &j);
    if (lua_pcall(L, 1, 0, 0) != LUA_OK) {
        size_t length;
        const char *s = lua_tolstring(L, -1, &length);
        g_used = start;
        j.at = g_open(G_BAD);
        g_put_text(G_TEXT, s ? s : "?", s ? length : 1);
        g_close(j.at);
    }
    lua_settop(L, top);
    return g_bytes + j.at;
}

GUEST_EXPORT("guest_run") void *guest_run(void *from, int length) { return protect(run, from, length, 0); }
GUEST_EXPORT("guest_call") void *guest_call(void *from, int length) { return protect(call, from, length, 0); }
GUEST_EXPORT("guest_done") void guest_done(int id, void *from, int length) {
    // An answer begins with its length. One without an error has none.
    uint8_t *said = protect(done, from, length, id);
    int size;
    if (said < g_bytes || said[4] != G_BAD) return;
    __builtin_memcpy(&size, said + 6, 4);
    guest_failed((char *)said + 10, size);
}
GUEST_EXPORT("guest_collect") void guest_collect(void) { protect(collect, NULL, 0, 0); give_back(); }
GUEST_EXPORT("guest_forget") int guest_forget(void) { protect(forget, NULL, 0, 0); return g_sum; }

// The C library would wait for a lock with it, and there is one thread. So the module asks its host for nothing but the functions of guest.h.
unsigned short __wasi_poll_oneoff(const void *in, void *out, size_t count, size_t *events) { return 52; }
