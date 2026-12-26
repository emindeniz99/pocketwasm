#include <stdio.h>
#include <stdlib.h>
#include "wasm3.h"
#include "m3_env.h"
static m3ApiRawFunction(w) { m3ApiReturnType(int32_t) m3ApiGetArg(int32_t, fd) m3ApiGetArgMem(const char*, p) m3ApiGetArg(int32_t, n) (void)fd; fwrite(p, 1, n, stdout); m3ApiReturn(n); }
int main(int c, char** a) {
  static unsigned char b[1 << 20]; size_t n = fread(b, 1, sizeof b, stdin);
  IM3Environment e = m3_NewEnvironment(); IM3Runtime r = m3_NewRuntime(e, 256 * 1024, 0); IM3Module m; M3Result x;
  if ((x = m3_ParseModule(e, &m, b, n)) || (x = m3_LoadModule(r, m))) { puts(x); return 9; }
  m3_LinkRawFunction(m, "wave", "fs_write", "i(i*i)", w);
  IM3Function f; if ((x = m3_FindFunction(&f, r, "entry")) || (x = m3_CallV(f))) { puts(x); return 8; }
  int v = 0; m3_GetResultsV(f, &v); printf("%d\n", v); return 0; }
