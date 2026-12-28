// The module for Program.cs: each function is a case. Check/make.sh compiles it.
#define EXPORT(name) __attribute__((export_name(name)))
#define IMPORT(module, name) __attribute__((import_module(module), import_name(name)))
#ifdef WASI
typedef struct { const char *at; int size; } Part;
IMPORT("wasi_snapshot_preview1", "fd_write") int fd_write(int stream, const Part *parts, int count, int *written);
IMPORT("wasi_snapshot_preview1", "proc_exit") _Noreturn void proc_exit(int code);
EXPORT("_start") void begin(void)
{
	int n;
	// A letter of two bytes stands in both parts.
	Part out[2] = { { "one\ntw\xc3", 7 }, { "\xb6\nthree", 7 } }, bad = { "bad\n", 4 };
	fd_write(1, out, 2, &n);
	fd_write(2, &bad, 1, &n);
	proc_exit(WASI - 1);
}
#else
IMPORT("game", "add") int add(int a, int b);
static int count, begun;
static float seconds;
EXPORT("_initialize") void initialize(void) { begun = 100; }
EXPORT("start") void start(void) { begun++; }
EXPORT("begun") int is_begun(void) { return begun; }
EXPORT("frame") void frame(void) { count = add(count, 1); }
EXPORT("frame_float") void frame_float(float s) { seconds += s; }
EXPORT("frame_double") double frame_double(double s) { return seconds += s; }
EXPORT("frame_wrong") void frame_wrong(int s) { count = s; }
EXPORT("frame_third") void frame_third(void) { if (++count == 3) __builtin_trap(); }
EXPORT("frames") int frames(void) { return count; }
EXPORT("seconds") float all_seconds(void) { return seconds; }
EXPORT("forever") void forever(void) { while (1) ++*(volatile int *)&count; }
EXPORT("frame_long") void frame_long(void) { for (volatile int i = 0; i < 300000; i++) { } count++; }
#ifdef NEWER
EXPORT("loop") int loop(int n) { return 7; }
#else
EXPORT("loop") int loop(int n) { unsigned s = 1; for (int i = 0; i < n; i++) s = s * 31 + i; return s; }
#endif
EXPORT("grow") int grow(int pages) { return __builtin_wasm_memory_grow(0, pages); }
#endif
