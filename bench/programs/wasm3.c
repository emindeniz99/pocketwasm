// What Loads.cs does, for wasm3, the interpreter in C that is a goal for the speed of this core: wasm3 plain.wasm quickjs.wasm games.js [ONLY]. bench/speed.sh wasm3 builds it.
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include "wasm3.h"

static IM3Environment env;
static IM3Runtime runtime;
static IM3Module module;
static const char *only;

static char *all(const char *name, size_t *size) {
	FILE *f = fopen(name, "rb");
	if (!f) return NULL;
	fseek(f, 0, SEEK_END); *size = ftell(f); rewind(f);
	char *b = malloc(*size + 1);
	if (fread(b, 1, *size, f) != *size) exit(1);
	b[*size] = 0; fclose(f);
	return b;
}

static double now(void) { struct timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return t.tv_sec * 1e3 + t.tv_nsec / 1e6; }
static void stop(const char *what, M3Result e) { if (e) { fprintf(stderr, "wasm3: %s: %s\n", what, e); exit(1); } }

// The module keeps pointing into the bytes, so nobody frees them.
static M3Result open_(const char *bytes, size_t size) {
	if (runtime) m3_FreeRuntime(runtime);
	runtime = m3_NewRuntime(env, 4 << 20, NULL);
	M3Result e = m3_ParseModule(env, &module, (const uint8_t *)bytes, size);
	return e ? e : m3_LoadModule(runtime, module);
}

static M3Result call(const char *name, int n, const int *x, double *result) {
	IM3Function f;
	M3Result e = m3_FindFunction(&f, runtime, name);
	if (e) return e;
	const void *arguments[4];
	for (int i = 0; i < n; i++) arguments[i] = &x[i];
	if ((e = m3_Call(f, n, arguments))) return e;
	uint64_t r = 0; const void *to[] = { &r };
	if (m3_GetRetCount(f) == 0) { *result = 0; return NULL; }
	if ((e = m3_GetResults(f, 1, to))) return e;
	M3ValueType t = m3_GetRetType(f, 0);
	double d; memcpy(&d, &r, 8);
	*result = t == c_m3Type_f64 ? d : t == c_m3Type_i64 ? (double)(int64_t)r : (int32_t)r;
	return NULL;
}

static double run(const char *name, int n, int a, int b, int c, int d) { int x[] = { a, b, c, d }; double r; stop(name, call(name, n, x, &r)); return r; }

static double eval(const char *s) {
	int length = strlen(s), at = (int)run("wasm_malloc", 1, length + 1, 0, 0, 0);
	size_t size;
	memcpy(m3_GetMemory(module, &size, 0) + at, s, length + 1);
	return run("qjs_get_float64", 1, (int)run("qjs_eval", 4, at, length, at + length, 0), 0, 0, 0);
}

static const char *kjs; static size_t kjsSize;
static double start(const char *x) { stop("QuickJS", open_(kjs, kjsSize)); run("_initialize", 0, 0, 0, 0, 0); run("qjs_init", 0, 0, 0, 0, 0); return 0; }
static int argument;
static double c(const char *name) { return run(name, 1, argument, 0, 0, 0); }
static double r0(const char *name) { return run(name, 0, 0, 0, 0, 0); }

static void time_(const char *what, int rounds, double (*f)(const char *), const char *x) {
	if (only && !strstr(what, only)) return;
	double best = 1e9, r = 0;
	for (int i = 0; i < rounds; i++) {
		double t = now(); r = f(x); t = now() - t;
		if (t < best) best = t;
		if (t > 700 && i > 0) break;
	}
	if (isnan(r)) printf("%s\t%.3f\tNaN\n", what, best);
	else printf("%s\t%.3f\t%.17g\n", what, best, r);
}

int main(int n, char **a) {
	size_t size; char text[200000], what[100];
	if (n > 4) only = a[4];
	env = m3_NewEnvironment();
	char *plain = all(a[1], &size);
	stop("plain", open_(plain, size));
	struct { const char *name; int x; } programs[] = { { "loop", 3000000 }, { "fib", 24 }, { "sieve", 3 }, { "planets", 3000 }, { "matrix", 2 }, { "checksum", 1 }, { "sort", 5000 }, { "particles", 50 } };
	for (int i = 0; i < 8; i++) { argument = programs[i].x; snprintf(what, 100, "C %s", programs[i].name); time_(what, 7, c, programs[i].name); }
	kjs = all(a[2], &kjsSize);
	time_("QuickJS starts", 5, start, "");
	start("");
	// The same text as in Loads.cs.
	eval("function run(n){let s=0;let i=0;do{s=((s+i)|0)^(i<<1);i=(i+1)|0}while(i<n);return s} function fib(n){return n<2?n:fib(n-1)+fib(n-2)} function obj(n){let a=[];for(let i=0;i<n;i++)a.push({x:i,y:i*2});let s=0;for(const o of a)s+=o.x+o.y;return s} 0");
	time_("JS fib(20)", 7, eval, "fib(20)");
	time_("JS 20,000 objects", 4, eval, "obj(20000)");
	char *games = strstr(all(a[3], &size), "(function");
	for (int end = strlen(games) - 1; end > 0 && strchr(" \n;", games[end]); end--) games[end] = 0;
	snprintf(text, sizeof text, "var G=(%s);0", games); eval(text);
	const char *names[] = { "entities", "vectors", "particles", "path", "events", "inventory", "results", "behaviour", "parse" };
	for (int i = 0; i < 9; i++) { snprintf(what, 100, "JS %s", names[i]); snprintf(text, 300, "Number(G.game_%s(Math.ceil(G.game_%s.steps/20)))", names[i], names[i]); time_(what, 4, eval, text); }
	const char *jz[] = { "fib", "loop", "objects", "text", "event" };
	for (int i = 0; i < 5; i++) {
		char *slash = strrchr(a[1], '/'); snprintf(text, 1000, "%.*s/jz-%s.wasm", (int)(slash - a[1]), a[1], jz[i]);
		char *file = all(text, &size); double r;
		if (!file) continue;
		M3Result e = open_(file, size);
		if (!e) { call("_start", 0, NULL, &r); e = call("run", 0, NULL, &r); }
		if (e) { fprintf(stderr, "JZ %s: %s\n", jz[i], e); continue; }
		snprintf(what, 100, "JZ %s", jz[i]); time_(what, 7, r0, "run");
	}
	return 0;
}
