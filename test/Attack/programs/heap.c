// The allocator of wasi-libc with plugins/guests/heap.h between its calls: no block may lose a byte, no list may break, and what is free is given back.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "../../../plugins/guests/heap.h"

enum { Blocks = 3000 };
static unsigned char *at[Blocks]; static size_t sizes[Blocks];
static unsigned long long seed;
static unsigned next(unsigned n) { seed = seed * 6364136223846793005u + 1442695040888963407u; return (unsigned)(seed >> 33) % n; }
static void die(const char *why, int i) { printf("%s, block %d\n", why, i); exit(1); }
static void check(int i, size_t n) { for (size_t k = 0; k < n; k += k < 64 || n - k < 64 ? 1 : 61) if (at[i][k] != (unsigned char)(i * 7 + k)) die("a block has changed", i); }
static void write_(int i, size_t from) { for (size_t k = from; k < sizes[i]; k++) at[i][k] = (unsigned char)(i * 7 + k); }

int main(int n, char **a) {
    seed = n > 1 ? atoi(a[1]) : 1;
    int broken = n > 2;
    if (give_back() >> 16 > 1) die("something is free before malloc", 0);
    unsigned long long all = 0;
    for (int step = 0; step < 30000; step++) {
        int i = next(Blocks); size_t size = next(1u << (4 + next(12))) + (next(400) ? 0 : next(1 << 20));
        if (!at[i]) {
            if (next(4)) { at[i] = malloc(size); }
            else { at[i] = calloc(1, size); for (size_t k = 0; at[i] && k < size; k++) if (at[i][k]) die("calloc without zeros", i); }
            if (!at[i]) die("no memory", i);
            sizes[i] = size; write_(i, 0);
        } else if (next(3)) { check(i, sizes[i]); free(at[i]); at[i] = 0; }
        else { size_t least = size < sizes[i] ? size : sizes[i]; at[i] = realloc(at[i], size + 1); check(i, least); sizes[i] = size + 1; write_(i, least); }
        // Another part of the module takes memory: the heap goes on behind it.
        if (broken && step % 10000 == 5000) { unsigned char *own = (unsigned char *)(__builtin_wasm_memory_grow(0, 3) * 65536); memset(own, 255, 3 * 65536); }
        if (step % 500 == 0) all += give_back();
        if (step % 7500 == 7499) for (int k = 0; k < Blocks; k++) if (at[k] && next(10)) { check(k, sizes[k]); free(at[k]); at[k] = 0; }
    }
    for (int i = 0; i < Blocks; i++) if (at[i]) { check(i, sizes[i]); free(at[i]); }
    size_t size = __builtin_wasm_memory_size(0), last = give_back() >> 16;
    // Of a heap in one part all pages are free now but the first ones with the data and the stack, and two at the ends.
    if (!broken && last + 4 < size) die("not everything was given back", (int)last);
    printf("%d MB given back on the way, %d of %d pages at the end\n", (int)(all >> 20), (int)last, (int)size);
    return 0;
}
