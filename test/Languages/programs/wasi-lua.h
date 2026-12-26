// What Lua's libraries want that WASI does not have: other programs and names for temporary files.
#include <stdio.h>
#include <stdlib.h>
#define l_popen(L, c, m) ((void)L, (void)c, (void)m, (FILE *)0)
#define l_pclose(L, f) ((void)L, (void)f, -1)
#define LUA_TMPNAMBUFSIZE 32
#define lua_tmpnam(b, e) { (void)b; e = 1; }
#define system(x) ((void)(x), -1)
#define tmpfile() ((FILE *)0)
