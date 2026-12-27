// shim.c: the functions of Lua that Luas.cs calls, under one name for each version. Compiled with the Lua that a build of xLua has in it.
#include <string.h>
#include "lua.h"
#include "lauxlib.h"
#include "lualib.h"
#define API __attribute__((visibility("default")))

API void *lua_begin(void) { lua_State *L = luaL_newstate(); luaL_openlibs(L); return L; }
API void lua_give(lua_State *L, const char *name, lua_CFunction f) { lua_pushcclosure(L, f, 0); lua_setglobal(L, name); }
// NULL, or the message.
API const char *lua_run(lua_State *L, const char *code, int length) {
    if (!luaL_loadbuffer(L, code, length, "script") && !lua_pcall(L, 0, 0, 0)) return NULL;
    return lua_tostring(L, -1);
}
API void lua_find(lua_State *L, const char *name) { lua_getglobal(L, name); }
API int lua_go(lua_State *L, int arguments, int results) { return lua_pcall(L, arguments, results, 0); }
API int lua_whole(lua_State *L, int i) { return (int)lua_tointeger(L, i); }
API void lua_put(lua_State *L, int x) { lua_pushinteger(L, x); }
API const char *lua_text(lua_State *L, int i, int *length) { size_t n; const char *s = lua_tolstring(L, i, &n); *length = (int)n; return s; }
API void lua_put_text(lua_State *L, const char *s, int length) { lua_pushlstring(L, s, length); }
API void lua_drop(lua_State *L, int count) { lua_settop(L, -count - 1); }
API int lua_held(lua_State *L) { return lua_gc(L, LUA_GCCOUNT, 0); }
