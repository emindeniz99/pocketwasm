// The modules that the pieces of the pages call: functions with the names that the pages use. ../../tools/to-csharp makes Quick.cs of it too.
#define EXPORT(n) __attribute__((export_name(#n)))
__attribute__((import_module("game"), import_name("say"))) void say(const char *text, int length);
static volatile int state;

EXPORT(add) int add(int a, int b) { say("adding", 6); return a + b; }
EXPORT(eval) int eval(int n) { for (int i = 0; i < n; i++) state += i; return n; }
EXPORT(solve) int solve(int n) { for (int i = 0; i < 3000000; i++) state += i; return n * 2; }
EXPORT(first) void first(void) { state = 7; }
EXPORT(count) int count(void) { return ++state; }
#ifdef LATER
__attribute__((import_module("game"), import_name("load"))) int load(const char *name, int length);
EXPORT(page) int page(void) { return load("a page", 6); }
#endif
