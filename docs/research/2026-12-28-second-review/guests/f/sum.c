// sum.c START TARGET: nine bytes that bring the FNV-1a sum of 64 bits from START to TARGET. Four bytes forward from START (2^28 of them, in a table of 4 GB), five bytes backward from TARGET until one meets the table: about 2^36 steps.
// cc -O2 -fopenmp sum.c -o sum
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#define P 0x100000001B3ULL
#define BITS 29
static uint64_t *table;
static inline uint64_t slot(uint64_t h) { return (h * 0x9E3779B97F4A7C15ULL) >> (64 - BITS); }
static uint64_t forward(uint64_t h, uint32_t i) { for (int k = 0; k < 4; k++) h = (h ^ ((i >> (7 * k)) & 127)) * P; return h; }
int main(int argc, char **argv) {
    uint64_t start = strtoull(argv[1], 0, 16), target = strtoull(argv[2], 0, 16), inverse = 1;
    for (int k = 0; k < 6; k++) inverse *= 2 - P * inverse; // Newton: the inverse of P modulo 2^64
    table = calloc(1ULL << BITS, 8);
    for (uint32_t i = 0; i < 1u << 28; i++) { uint64_t h = forward(start, i), s = slot(h); while (table[s]) s = (s + 1) & ((1ULL << BITS) - 1); table[s] = h; }
    volatile int found = 0;
    #pragma omp parallel for schedule(dynamic, 1)
    for (uint32_t top = 0; top < 65536; top++) {
        if (found) continue;
        for (uint32_t low = 0; low < 1u << 24 && !found; low++) {
            uint64_t j = (uint64_t)top << 24 | low, h = target; // five bytes: j has 40 bits
            for (int k = 4; k >= 0; k--) h = (h * inverse) ^ ((j >> (8 * k)) & 255);
            for (uint64_t s = slot(h); table[s]; s = (s + 1) & ((1ULL << BITS) - 1))
                if (table[s] == h) {
                    #pragma omp critical
                    if (!found) { found = 1;
                        for (uint32_t i = 0; i < 1u << 28; i++) if (forward(start, i) == h) { for (int k = 0; k < 4; k++) printf("%02x", (i >> (7 * k)) & 127); break; }
                        for (int k = 0; k < 5; k++) printf("%02x", (unsigned)((j >> (8 * k)) & 255));
                        printf("\n"); fflush(stdout); }
                    break; }
        }
    }
    return !found;
}
