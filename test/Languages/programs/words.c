// words.js in C. C has no map and no exceptions: a table with hashes, and setjmp for the error, which wasi-sdk makes of WebAssembly's exceptions.
#include <ctype.h>
#include <setjmp.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef struct { char *word; int count; } Entry;
static Entry table[1024];
static jmp_buf failed;
static char message[64];

static int number(const char *text) {
	for (const char *p = text; *p; p++)
		if (!isdigit((unsigned char)*p)) { snprintf(message, sizeof message, "no number: %s", text); longjmp(failed, 1); }
	return atoi(text);
}

static Entry *find(const char *word) {
	uint32_t h = 2166136261u;
	for (const char *p = word; *p; p++) h = (h ^ (unsigned char)*p) * 16777619u;
	while (table[h % 1024].word && strcmp(table[h % 1024].word, word)) h++;
	return &table[h % 1024];
}

static int order(const void *a, const void *b) {
	const Entry *x = a, *y = b;
	return x->count != y->count ? y->count - x->count : x->word && y->word ? strcmp(x->word, y->word) : 0;
}

int main(void) {
	uint64_t x = 1;
	for (int i = 0; i < 20000; i++) {
		char word[16];
		x = x * 16807 % 2147483647;
		snprintf(word, sizeof word, "w%d", (int)(x % 500));
		Entry *e = find(word);
		if (!e->word) e->word = strdup(word);
		e->count++;
	}
	qsort(table, 1024, sizeof(Entry), order);
	for (int i = 0; i < 3; i++) printf("%s %d\n", table[i].word, table[i].count);
	int n = 0, hash = 0;
	for (; table[n].word; n++) hash = (hash * 31 + table[n].count * (int)strlen(table[n].word)) % 1000003;
	printf("%d words, hash %d\n", n, hash);
	if (!setjmp(failed)) {
		printf("%d\n", number("12") + number("30"));
		printf("%d\n", number("12x"));
	} else puts(message);
	puts("Grüße ✓");
}
