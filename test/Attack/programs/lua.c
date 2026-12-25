// Runs the Lua program that stands in the standard input, with the libraries that need no files. What the tests of Lua ask of os is given as far as they need it.
#include <stdio.h>
#include <stdlib.h>
#include "lua.h"
#include "lauxlib.h"
#include "lualib.h"

static const char start[] =
	"_port = true; _soft = true; _nomsg = true; arg = {}\n"
	"os = {setlocale = function(l) if l == nil or l == 'C' or l == '' then return 'C' end end, clock = function() return 0 end, time = function() return 1700000000 end, getenv = function() end, date = function() return 'now' end}\n"
	"io = {write = function(...) for _, x in ipairs{...} do write(tostring(x)) end return io end, stderr = {write = function(_, ...) for _, x in ipairs{...} do write(tostring(x)) end end}, stdout = {}}\n"
	"io.stdout.write = io.stderr.write; io.stdout.setvbuf = function() end; io.stdout.flush = io.stdout.setvbuf; io.stderr.flush = io.stdout.setvbuf; io.output = function() return io.stdout end\n"
	"package.loaded.os = os; package.loaded.io = io\n"
	"print = function(...) local t = table.pack(...); for i = 1, t.n do t[i] = tostring(t[i]):gsub('0x%x+', 'PLACE') end write(table.concat(t, '\\t') .. '\\n') end\n";

static int write_(lua_State *L) { size_t n; const char *s = luaL_checklstring(L, 1, &n); fwrite(s, 1, n, stdout); return 0; }

int main(void) {
	size_t size = 0, room = 1 << 20;
	char *text = malloc(room);
	for (size_t got; (got = fread(text + size, 1, room - size, stdin)) > 0;) { size += got; if (size == room) text = realloc(text, room *= 2); }
	lua_State *L = luaL_newstate();
	luaL_requiref(L, "_G", luaopen_base, 1); luaL_requiref(L, "package", luaopen_package, 1); luaL_requiref(L, "coroutine", luaopen_coroutine, 1); luaL_requiref(L, "table", luaopen_table, 1);
	luaL_requiref(L, "string", luaopen_string, 1); luaL_requiref(L, "math", luaopen_math, 1); luaL_requiref(L, "utf8", luaopen_utf8, 1); luaL_requiref(L, "debug", luaopen_debug, 1);
	lua_pushcfunction(L, write_); lua_setglobal(L, "write");
	int bad = luaL_dostring(L, start) || luaL_loadbuffer(L, text, size, "=test") || lua_pcall(L, 0, 0, 0);
	if (bad) printf("ERROR %s\n", lua_tostring(L, -1));
	printf("%s\n", bad ? "failed" : "OK");
	lua_close(L);
	return bad;
}
