// Small programs in C as a plugin would have them, for speed.sh. Each returns a number that depends on all its work.
#define EXPORT(name) __attribute__((export_name(#name)))
typedef unsigned int u32;
typedef unsigned char u8;

static u32 seed;
static u32 next(void) { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed; }

EXPORT(loop) int loop(int n) { int s = 0; for (int i = 0; i < n; i++) s = (s + i) ^ (i << 1); return s; }

EXPORT(fib) int fib(int n) { return n < 2 ? n : fib(n - 1) + fib(n - 2); }

static u8 flags[1 << 20];
EXPORT(sieve) int sieve(int rounds) {
	int count = 0;
	for (; rounds > 0; rounds--) {
		for (int i = 0; i < 100000; i++) flags[i] = 1;
		count = 0;
		for (int i = 2; i < 100000; i++) if (flags[i]) { count++; for (int k = i + i; k < 100000; k += i) flags[k] = 0; }
	}
	return count;
}

static double root(double x) { return __builtin_sqrt(x); }
static struct { double x, y, z, vx, vy, vz, mass; } bodies[5];
EXPORT(planets) double planets(int steps) {
	for (int i = 0; i < 5; i++) { bodies[i].x = i * 1.5 + 1; bodies[i].y = i * 0.7; bodies[i].z = 3 - i; bodies[i].vx = i * 0.1; bodies[i].vy = 0.2 - i * 0.05; bodies[i].vz = 0.01 * i; bodies[i].mass = 1.0 / (i + 1); }
	for (; steps > 0; steps--) {
		for (int i = 0; i < 5; i++) for (int k = i + 1; k < 5; k++) {
			double dx = bodies[i].x - bodies[k].x, dy = bodies[i].y - bodies[k].y, dz = bodies[i].z - bodies[k].z, d = dx * dx + dy * dy + dz * dz, m = 0.001 / (d * root(d));
			bodies[i].vx -= dx * bodies[k].mass * m; bodies[i].vy -= dy * bodies[k].mass * m; bodies[i].vz -= dz * bodies[k].mass * m;
			bodies[k].vx += dx * bodies[i].mass * m; bodies[k].vy += dy * bodies[i].mass * m; bodies[k].vz += dz * bodies[i].mass * m;
		}
		for (int i = 0; i < 5; i++) { bodies[i].x += 0.001 * bodies[i].vx; bodies[i].y += 0.001 * bodies[i].vy; bodies[i].z += 0.001 * bodies[i].vz; }
	}
	return bodies[0].x + bodies[1].y + bodies[4].z;
}

static float a[64][64], b[64][64], c[64][64];
EXPORT(matrix) double matrix(int rounds) {
	for (int i = 0; i < 64; i++) for (int k = 0; k < 64; k++) { a[i][k] = i + k; b[i][k] = i - k; }
	for (; rounds > 0; rounds--) for (int i = 0; i < 64; i++) for (int k = 0; k < 64; k++) { float s = 0; for (int j = 0; j < 64; j++) s += a[i][j] * b[j][k]; c[i][k] = s; }
	return c[3][5] + c[60][61];
}

static u8 text[1 << 16];
EXPORT(checksum) int checksum(int rounds) {
	seed = 1;
	for (int i = 0; i < 65536; i++) text[i] = next();
	u32 x = ~0u;
	for (; rounds > 0; rounds--) for (int i = 0; i < 65536; i++) { x ^= text[i]; for (int k = 0; k < 8; k++) x = x >> 1 ^ (0xEDB88320u & -(x & 1)); }
	return ~x;
}

static int numbers[20000];
static int less(int x, int y) { return x < y; }
static int (*volatile compare)(int, int) = less;
static void quick(int low, int high) {
	int i = low, k = high, middle = numbers[(low + high) >> 1];
	while (i <= k) {
		while (compare(numbers[i], middle)) i++;
		while (compare(middle, numbers[k])) k--;
		if (i <= k) { int t = numbers[i]; numbers[i++] = numbers[k]; numbers[k--] = t; }
	}
	if (low < k) quick(low, k);
	if (i < high) quick(i, high);
}
EXPORT(sort) int sort(int n) {
	seed = 7;
	for (int i = 0; i < n; i++) numbers[i] = next() >> 8;
	quick(0, n - 1);
	int bad = 0;
	for (int i = 1; i < n; i++) bad += numbers[i - 1] > numbers[i];
	return numbers[n / 2] - bad;
}

static struct { float x, y, vx, vy, life; int kind; } particles[1000];
EXPORT(particles) double update(int steps) {
	seed = 3;
	for (int i = 0; i < 1000; i++) { particles[i].x = next() % 100; particles[i].y = next() % 100; particles[i].vx = (int)(next() % 7) - 3; particles[i].vy = 0; particles[i].life = 1 + next() % 5; particles[i].kind = next() % 3; }
	for (; steps > 0; steps--) for (int i = 0; i < 1000; i++) {
		if (particles[i].life <= 0) { particles[i].x = next() % 100; particles[i].y = 0; particles[i].vy = 5; particles[i].life = 4; continue; }
		switch (particles[i].kind) { case 0: particles[i].vy -= 0.16f; break; case 1: particles[i].vy *= 0.99f; break; default: particles[i].vx *= 0.98f; }
		particles[i].x += particles[i].vx * 0.016f; particles[i].y += particles[i].vy * 0.016f; particles[i].life -= 0.016f;
		if (particles[i].y < 0) { particles[i].y = 0; particles[i].vy = -particles[i].vy; }
	}
	float s = 0; for (int i = 0; i < 1000; i++) s += particles[i].x + particles[i].y;
	return s;
}
