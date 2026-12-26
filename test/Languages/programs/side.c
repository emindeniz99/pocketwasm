// A library with everything that a loader has to fill in: variables of its own and of the program, pointers to both, functions of the program, its own table, a constructor, and the stack.
#include <string.h>

extern int score;
int twice(int x);
void *malloc(unsigned long);
static int calls;
int bonus = 100;
int *where = &bonus;
static int ready;
__attribute__((constructor)) static void start(void) { ready = 1000; }
static int plus(int x) { return x + 1; }
static int minus(int x) { return x - 1; }
int (*const list[])(int) = {plus, minus, twice};
int rule(int x) {
	volatile int stack[8] = {x, x + 1};
	int sum = 0;
	for (int i = 0; i < 3; i++) sum += list[i](stack[i & 1]);
	int *more = malloc(8);
	memset(more, 0, 8);
	return sum + score + *where + ready + ++calls * 10000 + more[1] + (&twice == list[2] ? 7 : 0);
}
