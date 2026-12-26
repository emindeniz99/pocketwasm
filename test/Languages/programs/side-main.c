// The program of side.c: it has a variable and functions that the library uses, and calls the library through pointers.
#include <stdlib.h>
#include <string.h>

int score = 5;
int twice(int x) { return 2 * x; }
typedef int (*Rule)(int);
// Leaves memory that is free and not empty.
__attribute__((export_name("litter"))) void litter(int size) {
	volatile char *p = malloc(size);
	for (int i = 0; i < size; i++) p[i] = -1;
	free((void *)p);
}
__attribute__((export_name("run"))) int run(Rule rule, int x) { return rule(x); }
