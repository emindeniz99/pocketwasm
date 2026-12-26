#include <math.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
static uint64_t bits(double d) { uint64_t r; memcpy(&r, &d, 8); return r; }
static double of(uint64_t b) { double r; memcpy(&r, &b, 8); return r; }
/* Numerics.Nearest, as il2cpp writes it */
__attribute__((noinline)) double nearest(double x) { double most = fabs(x); if (!(most < 4503599627370496.0)) return x + 0.0; most = most + 4503599627370496.0 - 4503599627370496.0; return (int64_t)bits(x) < 0 ? -most : most; }
__attribute__((noinline)) double plus(double x) { return x + 0.0; }
/* Math.Truncate of il2cpp: ModF */
__attribute__((noinline)) double truncate_(double x) { modf(x, &x); return x; }
int main(void) {
  volatile uint64_t s = 0x7FF4000000000000ull; double x = of(s);
  printf("nearest %016llx, x + 0.0 alone %016llx, modf %016llx, trunc %016llx, x * 1.0 %016llx\n", bits(nearest(x)), bits(plus(x)), bits(truncate_(x)), bits(trunc(x)), bits(x * 1.0));
}
