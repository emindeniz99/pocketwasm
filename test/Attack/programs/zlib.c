// Compresses and expands texts of many kinds with every level and strategy, and prints the checksums.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "zlib.h"

static unsigned seed = 1;
static unsigned rnd(void) { seed ^= seed << 13; seed ^= seed >> 17; return seed ^= seed << 5; }

int main(void) {
	enum { N = 40000 };
	static unsigned char in[N], packed[N * 2], back[N];
	for (int kind = 0; kind < 6; kind++) {
		for (int i = 0; i < N; i++) in[i] = kind == 0 ? 0 : kind == 1 ? rnd() >> 24 : kind == 2 ? "the quick brown fox "[i % 20] : kind == 3 ? (i > 300 && rnd() % 8 ? in[i - 1 - rnd() % 300] : rnd() % 64 + 32) : kind == 4 ? i * i >> 8 : (rnd() & rnd() & rnd()) >> 24;
		for (int level = 0; level <= 9; level++) for (int strategy = 0; strategy <= 4; strategy += level == 6 ? 1 : 4) {
			z_stream z = {0};
			int size = N >> rnd() % 4;
			if (deflateInit2(&z, level, Z_DEFLATED, level % 2 ? 15 : 31, 1 + level % 9, strategy)) return 1;
			z.next_in = in; z.avail_in = size; z.next_out = packed; int r = Z_OK;
			while (r != Z_STREAM_END) { z.avail_out = 1 + rnd() % 5000; r = deflate(&z, Z_FINISH); if (r < 0 && r != Z_BUF_ERROR) return 2; }
			unsigned long length = z.total_out; deflateEnd(&z);
			z_stream y = {0}; memset(back, 1, N);
			if (inflateInit2(&y, 47)) return 3;
			y.next_in = packed; y.next_out = back; y.avail_out = N; r = Z_OK;
			for (unsigned long left = length; r != Z_STREAM_END && left;) { unsigned k = 1 + rnd() % 3000; if (k > left) k = left; y.avail_in = k; r = inflate(&y, Z_NO_FLUSH); left -= k - y.avail_in; if (r < 0) return 4; }
			inflateEnd(&y);
			printf("%d %d %d: %lu %08lx %08lx %s\n", kind, level, strategy, length, crc32(0, packed, length), adler32(1, back, size), memcmp(in, back, size) ? "WRONG" : "ok");
		}
	}
	return 0;
}
