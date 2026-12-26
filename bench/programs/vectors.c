// Loops that a compiler turns into vectors: each does n rounds over 4,096 values. bench/vectors.sh builds it with and without SIMD.
#define N 4096
static float x[N], y[N], z[N];
static int a[N], b[N];
static unsigned char p[N], q[N];
#define OUT(name) __attribute__((export_name(#name)))

OUT(floats) double floats(int n) { // positions and speeds, as particles have them
	for (int i = 0; i < N; i++) { x[i] = i; y[i] = i * 0.5f; }
	for (int k = 0; k < n; k++) for (int i = 0; i < N; i++) x[i] = x[i] * 0.99f + y[i] * 0.016f;
	double s = 0; for (int i = 0; i < N; i += 97) s += x[i];
	return s;
}

OUT(sum) double sum(int n) {
	int s = 0;
	for (int i = 0; i < N; i++) a[i] = i * 7;
	for (int k = 0; k < n; k++) { a[k & N - 1]++; for (int i = 0; i < N; i++) s += a[i]; }
	return s;
}

OUT(bytes) double bytes(int n) { // two pictures into one
	int s = 0;
	for (int i = 0; i < N; i++) { p[i] = i; q[i] = i * 3; }
	for (int k = 0; k < n; k++) for (int i = 0; i < N; i++) p[i] = (p[i] + q[i] + 1) >> 1;
	for (int i = 0; i < N; i++) s += p[i];
	return s;
}

OUT(largest) double largest(int n) {
	int s = 0;
	for (int i = 0; i < N; i++) b[i] = i * 7919 % 10007;
	for (int k = 0; k < n; k++) { int m = 0; b[k & N - 1] ^= 1; for (int i = 0; i < N; i++) m = b[i] > m ? b[i] : m; s += m; }
	return s;
}
