// What Lua takes from its system, for a module that has none: the compiler reads this before each file of Lua.
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
// The type of a flag that a signal sets. There are none.
#define l_signalT int
// print goes to the game: lua.c.
#define lua_writestring(s, l) ((void)(s), (void)(l))
#define lua_writeline() ((void)0)
#define lua_writestringerror(s, p) ((void)(s), (void)(p))
#define lua_getlocaledecpoint() '.'
// 0/0 has a sign on x64 and none on a phone, and printf writes it: a server would say -nan where the phone said nan. So it goes before the number becomes text: lua.patch.
static inline double plain(double n) { return n == n ? n : __builtin_fabs(n); }
#define abort() __builtin_trap()
// The start of math.random and of the order in tables.
__attribute__((import_module("guest"), import_name("seed"))) unsigned int guest_seed(void);
#define luai_makeseed guest_seed
// luaL_loadfilex: there are no files.
#undef stdin
#undef getc
#undef feof
#undef ferror
#define stdin ((FILE *)0)
#define fopen(name, how) ((void)(name), (FILE *)0)
#define freopen(name, how, f) ((void)(name), (void)(f), (FILE *)0)
#define fclose(f) ((void)(f), 0)
#define getc(f) ((void)(f), EOF)
#define feof(f) ((void)(f), 1)
#define ferror(f) ((void)(f), 1)
#define fread(to, size, count, f) ((void)(to), (void)(f), (size_t)0)
