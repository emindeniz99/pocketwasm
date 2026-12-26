/* modf as phones have it: a NaN comes back with the same bits, where glibc makes a signalling one quiet. il2cpp calls it for Math.Truncate. */
#include <math.h>

double modf(double x, double *whole) {
  if (isnan(x)) return *whole = x;
  *whole = trunc(x);
  return copysign(isinf(x) ? 0.0 : x - *whole, x);
}
