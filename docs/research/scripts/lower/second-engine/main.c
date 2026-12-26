#include "wasm_export.h"
#include <stdio.h>
#include <stdlib.h>
static int32_t w(wasm_exec_env_t e, int32_t fd, char *p, int32_t n) { fwrite(p, 1, n, stdout); return n; }
int main(void) { static unsigned char b[1 << 20]; char err[128]; uint32_t n = fread(b, 1, sizeof b, stdin);
 RuntimeInitArgs i = {0}; i.mem_alloc_type = Alloc_With_System_Allocator; i.gc_heap_size = 8 << 20; if (!wasm_runtime_full_init(&i)) return 5;
 static NativeSymbol s[] = {{"fs_write", w, "(i*~)i", 0}}; wasm_runtime_register_natives("wave", s, 1);
 wasm_module_t m = wasm_runtime_load(b, n, err, 128); if (!m) { puts(err); return 6; }
 wasm_module_inst_t x = wasm_runtime_instantiate(m, 1 << 19, 0, err, 128); if (!x) { puts(err); return 7; }
 wasm_exec_env_t e = wasm_runtime_create_exec_env(x, 1 << 19); uint32_t a[4] = {0};
 if (!wasm_runtime_call_wasm(e, wasm_runtime_lookup_function(x, "entry"), 0, a)) { puts(wasm_runtime_get_exception(x)); return 8; }
 printf("%u\n", a[0]); return 0; }
