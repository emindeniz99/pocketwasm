#include "platform_api_vmcore.h"
#include "platform_api_extension.h"
int bh_platform_init(void) { return 0; } void bh_platform_destroy(void) {}
void *os_malloc(unsigned n) { return malloc(n); } void *os_realloc(void *p, unsigned n) { return realloc(p, n); } void os_free(void *p) { free(p); }
int os_printf(const char *f, ...) { va_list a; va_start(a, f); int r = vprintf(f, a); va_end(a); return r; } int os_vprintf(const char *f, va_list a) { return vprintf(f, a); }
uint64 os_time_get_boot_us(void) { return 0; } uint64 os_time_thread_cputime_us(void) { return 0; }
korp_tid os_self_thread(void) { return 1; } uint8 *os_thread_get_stack_boundary(void) { return 0; } void os_thread_jit_write_protect_np(bool e) {}
int os_mutex_init(korp_mutex *m) { return 0; } int os_mutex_destroy(korp_mutex *m) { return 0; } int os_mutex_lock(korp_mutex *m) { return 0; } int os_mutex_unlock(korp_mutex *m) { return 0; } int os_recursive_mutex_init(korp_mutex *m) { return 0; }
int os_cond_init(korp_cond *c) { return 0; } int os_cond_destroy(korp_cond *c) { return 0; } int os_cond_wait(korp_cond *c, korp_mutex *m) { return 0; } int os_cond_signal(korp_cond *c) { return 0; } int os_cond_reltimedwait(korp_cond *c, korp_mutex *m, uint64 u) { return 0; } int os_cond_broadcast(korp_cond *c) { return 0; }
void *os_mmap(void *h, size_t n, int p, int f, os_file_handle x) { return calloc(1, n); } void os_munmap(void *a, size_t n) { free(a); } int os_mprotect(void *a, size_t n, int p) { return 0; }
void *os_mremap(void *o, size_t a, size_t b) { void *n = calloc(1, b); memcpy(n, o, a < b ? a : b); free(o); return n; }
void os_dcache_flush(void) {} void os_icache_flush(void *s, size_t n) {}
/* i32 (exec_env, i32, i32, i32) and what else a native needs: each by its own type. */
void invokeNative(void (*f)(void), uint64 *a, uint64 n) { ((int32_t (*)(void *, int32_t, int32_t, int32_t))f)((void *)(uint32_t)a[0], a[1], a[2], a[3]); }
