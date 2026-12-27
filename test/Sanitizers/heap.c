/* heap.c: in the place of the garbage collector of il2cpp, for run.sh. Each object of C# is a block of malloc, so AddressSanitizer sees its ends, which it does not in the heap of the collector. Nothing is ever freed, no finalizer runs, and a weak reference stays. The names are those of bdwgc that libil2cpp calls.
 * HEAP_MOST: how many MB all of it may take together, 6,000 without it. Then the program is told that there is no memory, as by the collector.
 */
#include <pthread.h>
#include <stddef.h>
#include <stdlib.h>
#include <string.h>

typedef size_t word;
int all_fences; /* fences.h */
static size_t used, most;
static pthread_mutex_t lock = PTHREAD_RECURSIVE_MUTEX_INITIALIZER_NP;

static void *get(size_t size) {
    size_t all = __atomic_add_fetch(&used, size, __ATOMIC_RELAXED);
    if (all > most || size > most) { __atomic_sub_fetch(&used, size, __ATOMIC_RELAXED); return NULL; }
    /* One byte more would hide a write just behind an array: none is added, and il2cpp asks for no more than the object. */
    return calloc(1, size);
}

void GC_init(void) { const char *mb = getenv("HEAP_MOST"); most = (mb ? strtoull(mb, NULL, 10) : 6000) << 20; }
void *GC_malloc(size_t size) { return get(size); }
void *GC_malloc_atomic(size_t size) { return get(size); }
void *GC_malloc_uncollectable(size_t size) { return get(size); }
void *GC_malloc_kind(size_t size, int kind) { return get(size); }
void *GC_gcj_malloc(size_t size, void *of) { void **o = get(size); if (o) *o = of; return o; }
void *GC_gcj_vector_malloc(size_t size, void *of) { return GC_gcj_malloc(size, of); }
void GC_free(void *p) { free(p); }

void *GC_call_with_alloc_lock(void *(*f)(void *), void *with) { pthread_mutex_lock(&lock); void *r = f(with); pthread_mutex_unlock(&lock); return r; }
word GC_get_heap_size(void) { return __atomic_load_n(&used, __ATOMIC_RELAXED); }
word GC_get_free_bytes(void) { return 0; }
void *GC_base(void *p) { return p; }
/* No object is ever taken away, so a weak reference needs no entry. */
int GC_is_heap_ptr(const void *p) { return 0; }
int GC_is_marked(const void *p) { return 1; }
word GC_make_descriptor(const word *bitmap, size_t bits) { return 0; }
int GC_get_stack_base(void *base) { return 0; }
int GC_register_my_thread(const void *base) { return 0; }
int GC_unregister_my_thread(void) { return 0; }
unsigned GC_new_proc(void *f) { return 1; }

void GC_allow_register_threads(void) {}
int GC_collect_a_little(void) { return 0; }
void *GC_custom_push_proc(word d, void *p, void *top, void *limit) { return top; }
void *GC_custom_push_range(void *from, void *to, void *top, void *limit) { return top; }
void GC_deinit(void) {}
void GC_disable(void) {}
void GC_enable(void) {}
void GC_enable_incremental(void) {}
void GC_end_stubborn_change(const void *p) {}
void GC_dirty_inner(const void *p) {}
void GC_foreach_heap_section(void *data, void *f) {}
void *GC_gcj_vector_mark_proc(void *top, void *limit, word d, word *from, word *to, int words) { return top; }
void GC_gcollect(void) {}
int GC_general_register_disappearing_link(void **link, const void *of) { return 0; }
word GC_get_gc_no(void) { return 0; }
void *GC_get_push_other_roots(void) { return NULL; }
unsigned long long GC_get_time_limit_ns(void) { return 0; }
void GC_ignore_warn_proc(char *text, word value) {}
void GC_init_gcj_malloc(int index, void *f) {}
void GC_init_gcj_vector(int index, void *f) {}
int GC_invoke_finalizers(void) { return 0; }
int GC_is_disabled(void) { return 0; }
int GC_is_incremental_mode(void) { return 0; }
void *GC_mark_and_push(void *p, void *top, void *limit, void **from) { return top; }
void GC_push_all(void *from, void *to) {}
void GC_push_proc(word d, void *p) {}
void GC_register_finalizer_no_order(void *p, void *f, void *data, void **before, void **data_before) { if (before) *before = NULL; if (data_before) *data_before = NULL; }
void GC_set_disable_automatic_collection(int off) {}
void GC_set_finalize_on_demand(int on) {}
void GC_set_finalizer_notifier(void *f) {}
void GC_set_mark_stack_empty(void *f) {}
void GC_set_no_dls(int on) {}
void GC_set_on_collection_event(void *f) {}
void GC_set_on_heap_resize(void *f) {}
void GC_set_push_other_roots(void *f) {}
void GC_set_time_limit(unsigned long ms) {}
void GC_set_time_limit_ns(unsigned long long ns) {}
void GC_set_warn_proc(void *f) {}
int GC_should_invoke_finalizers(void) { return 0; }
void GC_start_incremental_collection(void) {}
void GC_start_world_external(void) {}
void GC_stop_world_external(void) {}
int GC_unregister_disappearing_link(void **link) { return 0; }
