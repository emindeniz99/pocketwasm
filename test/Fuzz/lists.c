/* lists.c: plugins/files/files.c as a program for a computer with pointers of 32 bits, with AddressSanitizer and libFuzzer. lists.sh takes its allocator away, so that each piece is a block of malloc, and puts this door in the place of the one in C#.
 * An input is what stands in the three files on the device, damaged in any way, and then what a game and a program do. The sums in the lists are made right first, unless a bit says not to: random bytes would never come behind them.
 * Looked at: no byte outside of a piece, no loop without an end, no piece goes back as a larger one, and what a flush confirmed is there after a start.
 */
#include <setjmp.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define NOLOOK __attribute__((no_sanitize("address", "undefined")))
#define FAIL(...) do { fprintf(stderr, "WRONG " __VA_ARGS__); fputc('\n', stderr); abort(); } while (0)

/* ---- the pieces of files.c, all of which go when an input ends */
typedef struct Piece { struct Piece *next, *before; unsigned class_; } Piece;
static Piece pieces = { &pieces, &pieces, 0 };
static size_t all_pieces;
static jmp_buf out;
static int classOf(unsigned n) { int k = 0; while ((16u << k) < n) k++; return k; }
static void *own_take(unsigned n) {
	/* The module has 256 MB at most, in the limits of a game. */
	if ((all_pieces += n) > 200 << 20) { all_pieces = 0; longjmp(out, 2); }
	Piece *p = calloc(1, sizeof(Piece) + n); if (!p) longjmp(out, 2);
	p->class_ = classOf(n); p->next = pieces.next; p->before = &pieces; pieces.next->before = p; pieces.next = p;
	return p + 1;
}
static void own_drop(void *at, unsigned n) {
	if (!at) return;
	Piece *p = (Piece *)at - 1;
	/* As a smaller one it only wastes room; as a larger one the next who gets it writes behind its end. */
	if (p->class_ < (unsigned)classOf(n)) FAIL("a piece of class %u goes back as one of %u bytes", p->class_, n);
	p->next->before = p->before; p->before->next = p->next; free(p);
}
/* It moves always: a pointer to the old place shows. */
static void *own_more(void *old, unsigned was, unsigned n) {
	void *p = own_take(n); if (old) { memcpy(p, old, was < n ? was : n); own_drop(old, was); } return p;
}

/* A start that begins anew takes the whole memory again. */
static void own_clear(void) { while (pieces.next != &pieces) { Piece *p = pieces.next; p->next->before = &pieces; pieces.next = p->next; free(p); } all_pieces = 0; }

#define times times_of_files
#define remove remove_of_files
#pragma clang section bss = "files_bss" data = "files_data"
#include "files.here.c"
__attribute__((used)) static int something = 1; /* so that there is such a section when files.c has none */
#pragma clang section bss = "" data = ""

/* ---- the device */
enum { MOST = 1 << 21 };
static u8 *disk[6]; static size_t length_[6];
static u8 theirs[65536], *own; static u32 ownSize;
static const char *path_; static int refuses, isReadOnly; static long steps;

typedef unsigned long long u64_;
__attribute__((no_sanitize("coverage"))) i64 c_door(int what, int a, i64 at, u32 p, u32 n, int whose) {
	u8 *b = whose == OURS || what == COPY ? (u8 *)(uintptr_t)p : 0;
	if ((steps -= 100 + n / 16) < 0) longjmp(out, 3);
	if (whose == THEIRS && what != COPY && (p > sizeof theirs || n > sizeof theirs - p)) longjmp(out, 1);
	if (whose == GAME && what >= READ && (p > ownSize || n > ownSize - p)) FAIL("door %d takes %u at %u of the %u bytes of the game", what, n, p, ownSize);
	if (!b) b = n ? (whose == THEIRS ? theirs : own) + p : theirs;
	switch (what) {
	case TEXT: { u32 l = a == 2 && path_ ? strlen(path_) : 0; if (a < 2) return -1; for (u32 i = 0; i < n && i < 2 * l; i++) b[i] = i & 1 ? 0 : path_[i >> 1]; return l; }
	case TIME: return 1700000000000000000LL;
	case LIMIT: return a == 0 ? 1 << 20 : a == 1 ? 8 : a == 4 ? 1 : a == 2 ? 1 : isReadOnly;
	case COPY: {
		u8 *mine = (u8 *)(uintptr_t)p;
		if (whose == THEIRS) { if (at < 0 || (u32)at > sizeof theirs || n > sizeof theirs - (u32)at) longjmp(out, 1); if (a) memcpy(theirs + at, mine, n); else memcpy(mine, theirs + at, n); }
		else { if (at < 0 || at + n > ownSize) FAIL("a copy of %u at %lld of the %u bytes of the game", n, (long long)at, ownSize); if (a) memcpy(own + at, mine, n); else memcpy(mine, own + at, n); }
		return 0; }
	case CHECK: return 0;
	case READ: a = (u32)a % 6; if (at < 0) return -IO; { size_t has = (u64_)at < length_[a] ? length_[a] - at : 0; if (has > n) has = n; if (has) memcpy(b, disk[a] + at, has); if (n > has) memset(b + has, 0, n - has); return n; }
	case WRITE: a = (u32)a % 6; if (refuses && !--refuses) return refuses = 1, -NOSPC; if (at < 0 || at + n > MOST) return -NOSPC;
		if (at + n > length_[a]) { memset(disk[a] + length_[a], 0, at + n - length_[a]); length_[a] = at + n; } memcpy(disk[a] + at, b, n); return n;
	case SIZE: a = (u32)a % 6; if (at == -2 && refuses && !--refuses) return refuses = 1, -IO; if (at >= 0 && (size_t)at < length_[a]) length_[a] = at; return length_[a];
	}
	longjmp(out, 4);
}

/* ---- the module as it is before its first call */
extern u8 __start_files_bss[], __stop_files_bss[], __start_files_data[], __stop_files_data[];
static u8 *bss, *data;
NOLOOK static void copy(u8 *to, const u8 *from_, size_t n) { for (volatile size_t i = 0; i < n; i++) to[i] = from_[i]; }
static void restart(void) {
	if (!bss) { bss = malloc(__stop_files_bss - __start_files_bss); data = malloc(__stop_files_data - __start_files_data); copy(bss, __start_files_bss, __stop_files_bss - __start_files_bss); copy(data, __start_files_data, __stop_files_data - __start_files_data); }
	else { copy(__start_files_bss, bss, __stop_files_bss - __start_files_bss); copy(__start_files_data, data, __stop_files_data - __start_files_data); }
	own_clear();
}

/* One call of the module, which can end in the middle as one of WebAssembly does. */
#define TRY(r, call) do { steps = 2000000; r = setjmp(out) ? -1000 : (call); } while (0)

/* The names and contents as one number, or 0 when the files cannot be read. The order does not count. */
static u32 look_(int *many) {
	volatile i64 r; u32 h = 1; *many = 0;
	own = 0; ownSize = 0; TRY(r, names_(0)); if (r < 0) return 0;
	u32 n = r; char *list = malloc(n + 1); own = (u8 *)list; ownSize = n; TRY(r, names_(1)); if (r != n) FAIL("the names have %u bytes and then %lld", n, (long long)r);
	list[n] = 0;
	for (char *p = list; n && p <= list + n; p += strlen(p) + 1) {
		path_ = p; own = 0; ownSize = 0; TRY(r, get_(0)); if (r == -1000 || r < 0) { continue; }
		u32 size_of = r; u8 *b = calloc(1, size_of ? size_of : 1) /* as an array of C#: holes stay as they are */; own = b; ownSize = size_of; TRY(r, get_(1));
		u32 one_ = 2166136261u; for (char *c = p; *c; c++) one_ = (one_ ^ (u8)*c) * 16777619u; one_ = (one_ ^ size_of) * 16777619u;
		if (r == size_of) for (u32 i = 0; i < size_of; i++) one_ = (one_ ^ b[i]) * 16777619u;
		h += one_; ++*many; free(b);
	}
	free(list); own = 0; ownSize = 0; path_ = 0;
	return h ? h : 1;
}

/* The parts of a list lie at the start of a block each on the device, and one behind the other in an input: 4,000 zeros between them would hide what counts. Their lengths and sums are made right. */
static size_t parts(int f, const u8 *in, size_t n) {
	u32 before = 0; size_t used_ = 0, at = 0;
	while (n - used_ >= 20 && at < MOST / 2) {
		u32 *p = (u32 *)(disk[f] + at), rest = n - used_, size_of; memcpy(&size_of, in + used_ + 8, 4);
		if (size_of < 20 || size_of > rest) size_of = 20 + size_of % (rest - 19);
		size_of &= ~3u; memset(p, 0, UP(size_of)); memcpy(p, in + used_, size_of); p[2] = size_of;
		u32 s = sum(p + 4, size_of - 16); p[3] = before = (at ? (s ^ before) * 16777619u : s) ^ p[1];
		used_ += size_of; at += UP(size_of);
	}
	return at;
}

static const char *const words[] = { "a", "b", "d/a", "d/b", "d/e/f", "save", "d", "a/b", "", "/", "..", "d/", "0123456789012345678901234567890123456789" };

int LLVMFuzzerTestOneInput(const u8 *in, size_t n) {
	static u8 room[6][MOST];
	if (n < 8) return 0;
	restart();
	for (int i = 0; i < 6; i++) { disk[i] = room[i]; length_[i] = 0; }
	memset(theirs, 0, sizeof theirs);
	int how = in[0]; size_t one_ = in[1] | in[2] << 8, two = in[3] | in[4] << 8, blocks_ = in[5], at = 8;
	isReadOnly = (how & 6) == 6; refuses = how & 8 ? in[6] + 1 : 0;
	#define GIVE(f, count) do { size_t k = (count) < n - at ? (count) : n - at; memcpy(disk[f], in + at, k); length_[f] = k; at += k; } while (0)
	GIVE(0, 16); if (length_[0] && blocks_) length_[0] = blocks_ * BLOCK; else if (!blocks_) length_[0] = 0;
	if (length_[0] > 16) memset(disk[0] + 16, 'x', length_[0] - 16);
	for (int f = 1; f < 3; f++) {
		size_t k = f == 1 ? one_ : two; if (k > n - at) k = n - at;
		if (how & 1) GIVE(f, k); else { length_[f] = parts(f, in + at, k); at += k; }
	}
	volatile i64 r; TRY(r, start_(0));
	int many = 0; look_(&many);
	for (int i = 0; at + 4 <= n && i < 40; i++, at += 4) {
		int what = in[at] % 10, a = in[at + 1], b = in[at + 2], c = in[at + 3]; const char *w = words[a % 13]; u32 l = strlen(w);
		memcpy(theirs + 100, w, l); memcpy(theirs + 200, words[b % 13], strlen(words[b % 13]));
		switch (what) {
		case 0: { u32 size_of = b * c; path_ = w; own = malloc(size_of ? size_of : 1); memset(own, b, size_of); ownSize = size_of; TRY(r, put_(size_of)); free(own); own = 0; ownSize = 0; break; }
		case 1: TRY(r, open_(3, 100, l, b)); break;
		case 2: TRY(r, close_(a % 12, c & 1 ? b % 12 : -1)); break;
		case 3: TRY(r, move(a % 12, 1000, b * (c + 1), c & 1, (c & 6) ? c * 100 : -1)); break;
		case 4: TRY(r, change(b & 3, 3, 100, l, 3, 200, strlen(words[b % 13]))); break;
		case 5: TRY(r, size(a % 12, b * c - 2)); break;
		case 6: TRY(r, entry(3 + a % 3, b, 2000, c)); break;
		case 7: TRY(r, info(3, 100, l, 3000)); break;
		case 8: TRY(r, flush_(0)); break;
		default: TRY(r, left_(1)); break;
		}
	}
	refuses = 0;
	TRY(r, left_(1));
	if (r >= 0) TRY(r, flush_(0));
	if (r >= 0 && !isReadOnly) {
		int before, after; u32 h = look_(&before);
		restart(); u32 again = look_(&after);
		if (h && h != again) FAIL("%d files after a flush, %d after a start: %x and %x", before, after, h, again);
	}
	restart();
	return 0;
}

/* lists make FOLDER: some inputs to begin with, from what files.c itself writes. */
#ifdef MAKES
int main(int c, char **v) {
	static u8 empty[8 + 4 * 30], room[8 + 16 + 3 * 65536]; char name[300];
	for (int k = 0; k < 6; k++) {
		for (int i = 0; i < 30; i++) { u8 *p = empty + 8 + i * 4; p[0] = i < k * 5 + 1 ? "\0\0\0\1\3\2\4\0\10\5"[(i * 7 + k) % 10] : 9; p[1] = i * 3 + k; p[2] = 20 + i; p[3] = k * 9 + 1; }
		LLVMFuzzerTestOneInput(empty, sizeof empty);
		u32 l1 = 0, l2 = 0;
		for (int f = 1; f < 3; f++) for (u32 at = 0, size_of; at + 20 <= length_[f] && (size_of = *(u32 *)(disk[f] + at + 8)) >= 20 && size_of < 9000; at += UP(size_of)) { memcpy(room + 24 + l1 + l2, disk[f] + at, size_of); *(f == 1 ? &l1 : &l2) += size_of; }
		room[1] = l1; room[2] = l1 >> 8; room[3] = l2; room[4] = l2 >> 8; room[5] = length_[0] / BLOCK;
		memcpy(room + 8, disk[0], 16); memcpy(room + 24 + l1 + l2, empty + 8, 40);
		snprintf(name, sizeof name, "%s/made-%d", v[1], k); FILE *f = fopen(name, "wb"); fwrite(room, 1, 64 + l1 + l2, f); fclose(f);
		snprintf(name, sizeof name, "%s/empty-%d", v[1], k); f = fopen(name, "wb"); fwrite(empty, 1, sizeof empty, f); fclose(f);
	}
	return c < 2;
}
#endif
