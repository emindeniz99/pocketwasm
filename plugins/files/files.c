// A file system in WebAssembly for the class Services, over a door to the device that knows only the bytes of three files: 0 has blocks, 1 and 2 are an index, written in turns. 3 to 5 are what stood in them when both indexes were damaged.
// It gives the functions of the module "app", which plugins such as plugins/wasi make an interface of. What each one takes and gives stands at it in this file. The names that begin with a point are for the game, and no program gets them.
// It has a memory of its own, and no stack in it: a call that ends in the middle would leave its part of the stack behind. So what needs an address is static.
#include <stdint.h>
#define GIVES(name) __attribute__((export_name(name)))
typedef uint8_t u8; typedef uint16_t u16; typedef uint32_t u32; typedef int64_t i64;

// The function of C#. a, at, p and length mean what each number says. whose: p is a place in this memory (0), in that of the program (1), or in the bytes that the game reads or writes now (2). What the device refuses is an error below 0.
__attribute__((import_module("app"), import_name("door"))) extern i64 c_door(int what, int a, i64 at, u32 p, u32 length, int whose);
enum { TEXT, TIME, RANDOM, EXIT = 4, STREAM_READ, STREAM_WRITE, LIMIT, COPY, CHECK, READ, WRITE, SIZE };
#ifdef CUT
#include "cut.h"
#else
#define door c_door
#endif
enum { OURS, THEIRS, GAME };
#define AT(pointer) ((u32)(pointer))

enum { BADF = 8, EXIST = 20, ILSEQ = 25, INVAL = 28, ISDIR = 31, MFILE = 33, NAMETOOLONG = 37, NOENT = 44, NOSPC = 51, NOTDIR = 54, NOTEMPTY = 55, ROFS = 69, SPIPE = 70, NOTCAPABLE = 76 };
enum { CREATE = 1, FOLDER = 2, NEW = 4, EMPTY = 8, READS = 16, WRITES = 32 };
enum { BLOCK = 4096, LONGEST = 765, MOST_INDEX = 64 << 20 };
#define FARTHEST (1LL << 60) // so that a sum of two is still right
#define SIGN 0x31534657 // "WFS1"

// 0: the most bytes, 1: how many may be open, 2: whether there is a folder, 3: whether it may only be read.
static i64 limit(int which) { return door(LIMIT, which, 0, 0, 0, OURS); }
static i64 now(void) { return door(TIME, 0, 0, 0, 0, OURS); }

// ---- memory: pieces of 16 bytes and twice as many each

extern u8 __heap_base;
static u8 *end;
static void *freed[28];
static int class(u32 n) { int k = 0; while ((16u << k) < n) k++; return k; }
static void *take(u32 n) {
	int k = class(n); void *p = freed[k];
	if (p) freed[k] = *(void **)p;
	else {
		if (!end) end = &__heap_base;
		p = end; end += 16u << k;
		u32 have = __builtin_wasm_memory_size(0) << 16;
		if (AT(end) > have && __builtin_wasm_memory_grow(0, (AT(end) - have + 65535) >> 16) == (u32)-1) __builtin_trap();
	}
	__builtin_memset(p, 0, 16u << k);
	return p;
}
static void drop(void *p, u32 n) { if (p) { int k = class(n); *(void **)p = freed[k]; freed[k] = p; } }
static void *more(void *old, u32 was, u32 n) {
	if (old && class(was) == class(n)) return old;
	void *p = take(n);
	if (old) { __builtin_memcpy(p, old, was < n ? was : n); drop(old, was); }
	return p;
}

// ---- what there is

// One that was removed while it is open has no parent and lives until it is closed. blocks: the numbers of its blocks from 1 on, 0 for one with nothing but zeros.
typedef struct Node { struct Node *parent; u8 *name; u32 length, *blocks, count, room; int number, users, place; i64 size, read, written; u8 folder, gone, changed; } Node;
// names: what is in a folder, as it was when the program asked for the first one. Without a node it is a stream.
// at, i: where the last name that it asked for stands, and which one it was.
typedef struct { Node *node; u8 *names; u32 listed, at; int i; i64 place, note; u8 is, reads, writes; } Open;
static Node root, **all;
static Open *files;
static int count, next, begun, openRoom, fault, hasFolder;
static i64 used, most;

// Something changes. When a call ends in the middle, for its steps are used up, the next one begins with what is on the disk.
static int busy;
// The time of the change. Whoever changes something asks for it first: the game may answer with a function that reads files itself.
static i64 stamp;
static void ask(void) { stamp = now(); }

// Of each block of file 0 what it is. FRESH: no index names it yet. LATER: free when the next index is on the disk, for the one that is there names it.
enum { FREE, USED, FRESH, LATER };
static u8 *map;
static u32 blocks, first, later;

// The index that counts: its version, and in which file it is. have: how long both files are.
static u32 version, have[3];
static int slot, dirty, unsure;
// dirty: file 0 has something that may not be on the disk. unsure: so may the index that counts, for whoever wrote it ended before it knew. 2: that was a call of this start.
static u8 zeros[BLOCK], page[BLOCK];
static u32 head[4];

static i64 size_(int file, i64 new) { return door(SIZE, file, new, 0, 0, OURS); }
static int write_(int file, i64 at, u32 from, u32 length, int whose) { if (!file) dirty = 1; return door(WRITE, file, at, from, length, whose); }

static int equal(const u8 *a, const u8 *b, u32 n) { while (n--) if (*a++ != *b++) return 0; return 1; }

static void mark(u32 block, int how) {
	if (block >= blocks) { u32 n = blocks ? blocks : 256; while (n <= block) n *= 2; map = more(map, blocks, n); blocks = n; }
	later += (how == LATER) - (map[block] == LATER);
	map[block] = how; if (how == FREE && block < first) first = block;
}
static u32 block(void) { while (first < blocks && map[first]) first++; u32 b = first; mark(b, FRESH); return b; }
static void lose(u32 block) { mark(block, map[block] == FRESH ? FREE : LATER); }
static void cut(Node *one, u32 n) {
	for (u32 i = n; i < one->count; i++) if (one->blocks[i]) lose(one->blocks[i] - 1);
	if (n < one->count) one->count = n;
}
static void lengthen(Node *one, u32 n) {
	if (n > one->room) { one->blocks = more(one->blocks, one->room * 4, n * 4); one->room = n; }
	for (; one->count < n; one->count++) one->blocks[one->count] = 0;
}
static u32 blocksOf(i64 size) { return (size + BLOCK - 1) / BLOCK; }

// What a file or folder counts: its blocks, and 2,048 for its name, which stands in two indexes.
static i64 weight(i64 size) { return 2048 + ((size + BLOCK - 1) & -BLOCK); }
static void sized(Node *one, i64 size) { used += weight(size) - weight(one->size); one->size = size; one->written = stamp; one->changed = 1; }

// ---- the index: SIGN, version, length, sum; for each its number, the place of its parent, times, size, whether it is a folder, the length of the name, how many rows of blocks, the name in whole words, the rows: the first block and how many

static u32 sum(const u32 *p, u32 n) { u32 h = 2166136261u; for (n >>= 2; n--; p++) h = (h ^ *p) * 16777619u; return h; }
static u32 *put(u32 *p, i64 v) { p[0] = v; p[1] = v >> 32; return p + 2; }
static i64 get(const u32 *p) { return p[0] | (i64)p[1] << 32; }
static int isRow(Node *n, u32 k) { return !k || n->blocks[k] != (n->blocks[k - 1] ? n->blocks[k - 1] + 1 : 0); }

static int save(void) {
	u32 size = 16, places = 0, last = 0, work = 0; i64 r;
	for (int i = 0; i < count; i++) {
		Node *n = all[i];
		if (n->gone) continue;
		n->place = places++; size += 48 + ((n->length + 3) & ~3); work += n->count;
		for (u32 k = 0; k < n->count; k++) if (isRow(n, k)) size += 8;
		if (size > MOST_INDEX) return -NOSPC;
	}
	// The steps for all that follows are there, or nothing of it begins.
	door(CHECK, 0, 200000LL * (1 + !!unsure + !!dirty) + 20000 + size * 5LL + work * 40LL, 0, 0, OURS);
	// What the index counts on comes first, and the one before it: when the battery dies now, that one has to be there.
	if (unsure) { if ((r = size_(slot, -2)) < 0) return r; unsure = 0; }
	if (dirty) { if ((r = size_(0, -2)) < 0) return r; dirty = 0; }
	// Both files get the room for it before it is written. So one that is not longer, such as one that says that a file goes, needs none, and on a full disk a program can always delete.
	for (int k = 1; k < 3; k++) while (have[k] < size) {
		if ((r = write_(k, have[k], AT(zeros), BLOCK - have[k] % BLOCK, OURS)) < 0) return r;
		have[k] += r;
	}
	u32 *b = take(size), *p = b + 4;
	for (int i = 0; i < count; i++) {
		Node *n = all[i];
		if (n->gone) continue;
		*p++ = n->number; *p++ = n->parent != &root ? n->parent->place : -1;
		p = put(put(put(p, n->read), n->written), n->size);
		*p++ = n->folder; *p++ = n->length;
		u32 *rows = p++; p++;
		__builtin_memcpy(p, n->name, n->length); p += (n->length + 3) >> 2;
		for (u32 k = 0; k < n->count; k++) { if (isRow(n, k)) { *p++ = n->blocks[k]; *p++ = 0; ++*rows; } p[-1]++; }
	}
	b[0] = SIGN; b[1] = version + 1; b[2] = size; b[3] = sum(b + 4, size - 16) ^ b[1];
	r = write_(3 - slot, 0, AT(b), size, OURS);
	if (r >= 0) r = size_(3 - slot, -2);
	drop(b, size);
	// Nobody shall find one that did not happen.
	if (r < 0) { write_(3 - slot, 0, AT(zeros), 16, OURS); return r; }
	version++; slot = 3 - slot;
	for (int i = 0; i < count; i++) all[i]->changed = 0;
	for (u32 i = 0; i < blocks; i++) { if (map[i] == LATER) mark(i, FREE); else if (map[i]) map[i] = USED; if (map[i]) last = i + 1; }
	// What is behind the last one goes back to the device, when that is worth it.
	if (size_(0, -1) > ((i64)last + 64) * BLOCK) size_(0, (i64)last * BLOCK);
	return 0;
}

// Whether there is room for a file to have this size, or for a new file or folder: 0. What was freed takes its room until the next index names it no more, so that one comes now when the room is needed.
static int fits(Node *one, i64 size) {
	i64 m = weight(size) - (one ? weight(one->size) : 0);
	if (m <= 0) return 1;
	if (used + m > most) return 0;
	if (later && used + m + (i64)later * BLOCK > most) save();
	return 1;
}

// ---- the start

// Whether bytes are UTF-8, with no surrogates and nothing too long in it.
static int isText(const u8 *s, u32 n) {
	for (u32 i = 0; i < n; ) {
		u32 c = s[i++], k = c < 0x80 ? 0 : c >= 0xC2 && c < 0xE0 ? 1 : (c & 0xF0) == 0xE0 ? 2 : c >= 0xF0 && c < 0xF5 ? 3 : 9;
		if (k == 9 || i + k > n) return 0;
		if (k > 1 && ((c == 0xE0 && s[i] < 0xA0) || (c == 0xED && s[i] > 0x9F) || (c == 0xF0 && s[i] < 0x90) || (c == 0xF4 && s[i] > 0x8F))) return 0;
		while (k--) if ((s[i++] & 0xC0) != 0x80) return 0;
	}
	return 1;
}
static int isDots(const u8 *s, u32 n) { return n < 3 && (!n || (s[0] == '.' && s[n - 1] == '.')); }
static int isName(const u8 *s, u32 n) {
	for (u32 i = 0; i < n; i++) if (!s[i] || s[i] == '/') return 0;
	return n <= LONGEST && !isDots(s, n) && isText(s, n);
}

static void add(Node *one) {
	all = more(all, count * sizeof(Node *), (count + 1) * sizeof(Node *)); all[count++] = one;
	used += weight(one->size); if (one->number > next) next = one->number;
}

static void clear(void) {
	end = 0; __builtin_memset(freed, 0, sizeof freed);
	begun = busy = count = next = openRoom = dirty = unsure = 0; all = 0; files = 0; map = 0; blocks = first = later = version = 0; used = 0; slot = 1;
}

// Reads the head of an index: 1 when there may be one, 0 when not. holds: whether something was written there, and not only the room for one, or a part of the first one before the game ended.
static int holds;
static int look(int file) {
	i64 r = size_(file, -1);
	if (r == -NOENT && limit(3)) r = 0;
	if (r < 0) return r;
	have[file] = r > 0xFFFFF000 ? 0xFFFFF000 : r;
	if (r < 16) return 0;
	if ((r = door(READ, file, 0, AT(head), 16, OURS)) < 0) return r;
	// 0 is also what save puts over one that did not happen.
	holds |= head[0] && !(head[0] == SIGN && head[1] == 1);
	return head[0] == SIGN && head[2] >= 16 && head[2] <= have[file] && head[2] <= MOST_INDEX && !(head[2] & 3);
}

// Whether what stands there can be: somebody may have changed it, and whatever its sum says it counts as damaged then.
static int names(const u32 *p, const u32 *e, u32 there) {
	u32 holes = 0;
	while (p < e) {
		if (e - p < 12) return 0;
		Node *n = take(sizeof(Node));
		n->number = p[0]; n->place = p[1]; n->read = get(p + 2); n->written = get(p + 4); n->size = get(p + 6); n->folder = p[8] & 1; n->length = p[9];
		u32 rows = p[10], words = (n->length + 3) >> 2, k = 0, c; p += 12;
		if (n->number < 1 || n->number > 1 << 30 || n->length > LONGEST || words > e - p || !isName((const u8 *)p, n->length)) return 0;
		n->name = take(n->length); __builtin_memcpy(n->name, p, n->length); p += words;
		if (n->size < 0 || n->size > (i64)(there + (1u << 20)) * BLOCK || (n->folder && n->size) || rows > (e - p) / 2) return 0;
		c = blocksOf(n->size); lengthen(n, c);
		for (; rows--; p += 2) {
			if (p[1] > c - k) return 0;
			for (u32 i = 0; i < p[1]; i++, k++) {
				// A block that the file does not have any more reads as zeros.
				u32 b = p[0] && p[0] + i - 1 < there ? p[0] + i : 0;
				if (!b && ++holes > 1 << 20) return 0;
				if (b) { if (b <= blocks && map[b - 1]) return 0; mark(b - 1, USED); }
				n->blocks[k] = b;
			}
		}
		if (k != c) return 0;
		add(n);
	}
	for (int i = 0; i < count; i++) {
		int up = all[i]->place;
		if (up >= count || up < -1 || (up >= 0 && !all[up]->folder)) return 0;
		all[i]->parent = up < 0 ? &root : all[up];
	}
	// Folders that are in each other would have no end.
	for (int i = 0; i < count; i++) {
		int steps = 0; Node *n;
		for (n = all[i]; n != &root && !n->changed; n = n->parent) if (++steps > count) return 0;
		for (n = all[i]; n != &root && !n->changed; n = n->parent) n->changed = 1;
	}
	for (int i = 0; i < count; i++) all[i]->changed = 0;
	return 1;
}

static int load(int file) {
	int r = look(file); i64 s;
	if (r <= 0) return r;
	s = size_(0, -1);
	if (s == -NOENT && limit(3)) s = 0;
	if (s < 0) return s;
	clear();
	u32 v = head[1], length = head[2], check = head[3] ^ v, *b = take(length);
	if ((r = door(READ, file, 0, AT(b), length, OURS)) < 0) return r;
	if (sum(b + 4, length - 16) != check || !names(b + 4, b + length / 4, s / BLOCK > 1u << 30 ? 1u << 30 : s / BLOCK)) return 0;
	drop(b, length); version = v; slot = file; dirty = unsure = 1;
	return 1;
}

// Puts what nobody can read aside, in the place of the one before, for the team to look at. A device without room for it keeps nothing: the game goes on.
static void aside(void) {
	for (int i = 0; i < 3; i++) {
		i64 size = size_(i, -1), r = size_(i + 3, 0);
		for (i64 at = 0; at < size && r >= 0; at += BLOCK) {
			u32 n = size - at < BLOCK ? size - at : BLOCK;
			r = door(READ, i, at, AT(page), n, OURS);
			if (r >= 0) r = write_(i + 3, at, AT(page), n, OURS);
		}
		if (r < 0 || size_(i + 3, -2) < 0) size_(i + 3, 0);
	}
	// The blocks last: an index without them would be one more that is damaged.
	for (int i = 3; i-- > 0; ) size_(i, 0);
	have[1] = have[2] = 0;
}

static int begins(void) {
	clear();
	most = limit(0); if (most > 1LL << 32) most = 1LL << 32;
	hasFolder = limit(2); holds = 0;
	if (hasFolder) {
		int x = look(1); u32 a = head[1];
		if (x < 0) return x;
		int y = look(2); u32 b = head[1];
		if (y < 0) return y;
		// The newer one, and the other one when that is no index: whole and wrong is as good as not there.
		int newer = y && (!x || (int)(b - a) > 0) ? 2 : 1, r = load(newer);
		if (!r) r = load(3 - newer);
		if (r < 0) return r;
		if (!r) {
			clear();
			if (holds && !limit(3)) aside();
		}
		root.folder = 1; root.read = root.written = stamp; root.users = 1;
	}
	openRoom = 8; files = take(openRoom * sizeof(Open));
	for (int i = 0; i < 3; i++) files[i] = (Open){ .is = 1, .reads = i == 0, .writes = i > 0 };
	if (hasFolder) files[3] = (Open){ .is = 1, .node = &root };
	begun = 1;
	return 0;
}
static int start(void) {
	if (begun && !busy) return 0;
	int was = busy;
	ask(); fault = begins();
	if (was && unsure) unsure = 2;
	return fault;
}

// ---- changes

static Node *find(Node *in, const u8 *name, u32 length) {
	for (int i = 0; i < count; i++) if (all[i]->parent == in && all[i]->length == length && equal(all[i]->name, name, length)) return all[i];
	return 0;
}
static int hasSome(Node *in) { for (int i = 0; i < count; i++) if (all[i]->parent == in) return 1; return 0; }

static void discard(Node *one) { drop(one->name, one->length); drop(one->blocks, one->room * 4); drop(one, sizeof(Node)); }
static void forget(Node *one) {
	int k = 0;
	cut(one, 0); used -= weight(one->size);
	for (int i = 0; i < count; i++) if (all[i] != one) all[k++] = all[i];
	count = k; discard(one);
}

static Node *node(int folder) { Node *n = take(sizeof(Node)); n->folder = folder; n->number = next + 1; n->read = n->written = stamp; return n; }

// One step on the disk, all of it or nothing: a file or folder gets this place, and what goes is deleted, a file or an empty folder. Either may be 0.
static int step(Node *one, Node *parent, const u8 *name, u32 length, Node *gone, int isNew) {
	Node *was = 0, *from = 0; u8 *old = 0; u32 oldLength = 0;
	if (isNew) add(one);
	if (one) {
		was = one->parent; old = one->name; oldLength = one->length;
		one->parent = parent; one->name = take(length); __builtin_memcpy(one->name, name, length); one->length = length;
	}
	int goes = gone && !gone->users;
	if (gone) { from = gone->parent; gone->parent = 0; gone->gone = 1; }
	if (goes) for (u32 i = 0; i < gone->count; i++) if (gone->blocks[i]) mark(gone->blocks[i] - 1, LATER);
	int r = save();
	if (r < 0) {
		if (isNew) { count--; used -= weight(one->size); cut(one, 0); discard(one); }
		else if (one) { drop(one->name, length); one->parent = was; one->name = old; one->length = oldLength; }
		if (gone) { gone->parent = from; gone->gone = 0; }
		if (goes) for (u32 i = 0; i < gone->count; i++) if (gone->blocks[i]) mark(gone->blocks[i] - 1, USED);
		return r;
	}
	if (one) drop(old, oldLength);
	if (goes) { gone->count = 0; forget(gone); }
	return 0;
}

// Reads or writes a part of a file whose list of blocks is long enough. What is new stands in the list when it is written.
static int transfer(Node *n, i64 from, u32 at, u32 length, int write, int whose) {
	for (u32 done = 0, part; done < length; done += part) {
		u32 i = (from + done) / BLOCK, in = (from + done) % BLOCK, left = length - done, b = n->blocks[i], k = 1; int r;
		part = BLOCK - in < left ? BLOCK - in : left;
		// A block of zeros, or a part of a new one, whose rest has to be zeros.
		if (!b && (!write || part < BLOCK)) {
			if (!write) { if (whose == THEIRS) door(COPY, 1, at + done, AT(zeros), part, whose); continue; }
			__builtin_memset(page, 0, BLOCK);
			door(COPY, 0, at + done, AT(page + in), part, whose);
			b = block();
			if ((r = write_(0, (i64)b * BLOCK, AT(page), BLOCK, OURS)) < 0) { mark(b, FREE); return r; }
			n->blocks[i] = b + 1; continue;
		}
		int new = !b;
		if (new) b = block() + 1;
		// Those that lie behind each other go at once.
		for (; part < left && part < 1 << 20; k++) {
			u32 rest = left - part;
			if (new ? n->blocks[i + k] || rest < BLOCK || (b - 1 + k < blocks && map[b - 1 + k]) : n->blocks[i + k] != b + k) break;
			if (new) mark(b - 1 + k, FRESH);
			part += rest < BLOCK ? rest : BLOCK;
		}
		i64 place = (i64)(b - 1) * BLOCK + in;
		r = write ? write_(0, place, at + done, part, whose) : (int)door(READ, 0, place, at + done, part, whose);
		while (new && k--) { if (r < 0) mark(b - 1 + k, FREE); else n->blocks[i + k] = b + k; }
		if (r < 0) return r;
	}
	return length;
}

// A file that became shorter may have old bytes behind its end. They go before they would be in it again.
static int blank(Node *n) {
	u32 in = n->size % BLOCK, b = in ? n->blocks[n->size / BLOCK] : 0;
	return b ? write_(0, (i64)(b - 1) * BLOCK + in, AT(zeros), BLOCK - in, OURS) : 0;
}

static int bytes(Node *n, i64 from, u32 at, u32 length) {
	i64 to = from + length > n->size ? from + length : n->size;
	u32 had = n->count; int r = from > n->size ? blank(n) : 0;
	if (r >= 0) { lengthen(n, blocksOf(to)); r = transfer(n, from, at, length, 1, THEIRS); }
	if (r < 0) cut(n, had);
	sized(n, r < 0 ? n->size : to);
	return r;
}

static int resize(Node *n, i64 size) {
	int r = size > n->size ? blank(n) : 0;
	if (r < 0) return r;
	cut(n, blocksOf(size)); lengthen(n, blocksOf(size));
	sized(n, size);
	return 0;
}

static int shut(Node *n) {
	if (!n || --n->users) return 0;
	if (n->gone) { forget(n); return 0; }
	return n->changed ? save() : 0;
}

// ---- names

typedef struct { Node *parent, *node; u8 *name; u32 length; int folder; } Path;
static u8 texts[2][4096];
static Path paths[2];

// One part after the other from an open folder on, as POSIX does: what does not exist has no .. either.
static int resolve(Node *from, u8 *s, u32 n, Path *p) {
	*p = (Path){ .parent = from };
	if (!n || from->gone) return NOENT;
	if (s[0] == '/') return NOTCAPABLE;
	for (u32 i = 0; i < n; i++) if (!s[i]) return INVAL;
	for (u32 at = 0; at <= n; ) {
		u32 to = at, letters = 0;
		while (to < n && s[to] != '/') { if ((s[to] & 0xC0) != 0x80) letters += s[to] >= 0xF0 ? 2 : 1; to++; }
		u8 *part = s + at; u32 length = to - at; at = to + 1;
		p->folder = isDots(part, length);
		if (p->folder && length < 2) continue;
		if (letters > 255) return NAMETOOLONG;
		if (p->name) {
			Node *in = find(p->parent, p->name, p->length);
			if (!in) return NOENT;
			if (!in->folder) return NOTDIR;
			p->parent = in; p->name = 0;
		}
		if (!p->folder) { p->name = part; p->length = length; }
		else if (p->parent == from) return NOTCAPABLE;
		else p->parent = p->parent->parent;
	}
	p->node = p->name ? find(p->parent, p->name, p->length) : p->parent;
	return 0;
}

static Open *one(int i) { return start() >= 0 && (u32)i < (u32)openRoom && files[i].is ? files + i : 0; }
// Why there is none.
static int none(void) { return fault < 0 ? fault : -BADF; }

static int path(int folder, u32 at, u32 length, int which) {
	Open *o = one(folder);
	if (!o) return none();
	if (!o->node || !o->node->folder) return -NOTDIR;
	if (length > 4096) return -NAMETOOLONG;
	door(COPY, 0, at, AT(texts[which]), length, THEIRS);
	return isText(texts[which], length) ? -resolve(o->node, texts[which], length, paths + which) : -ILSEQ;
}
// The file or folder of info and times: by its path, or the open one with a length of -1.
static Node *named;
static int name(int folder, u32 at, u32 length) {
	named = 0;
	if (length == (u32)-1) { Open *o = one(folder); if (!o) return none(); named = o->node; return 0; }
	int e = path(folder, at, length, 0);
	if (e) return e;
	named = paths[0].node;
	return !named ? -NOENT : paths[0].folder && !named->folder ? -NOTDIR : 0;
}

// ---- files. What is open has a number: 0, 1 and 2 are the streams for reading, writing and errors, 3 is the root when there is a folder. A path is an open folder, a place and a length. What fails gives an error below 0, with the numbers of WASI

// kind(file): 2 for a stream, 3 for a folder, 4 for a file, with 16 when it can be read and 32 when it can be written.
GIVES("kind") int kind(int file) { Open *o = one(file); return !o ? none() : (!o->node ? 2 : o->node->folder ? 3 : 4) + (o->reads ? READS : 0) + (o->writes ? WRITES : 0); }

static int opens(int how) {
	Path *p = paths; Node *n = p->node; int i = 4, r;
	while (i < openRoom && files[i].is) i++;
	if (i >= limit(1)) return -MFILE;
	if (n && (how & (CREATE | NEW)) == (CREATE | NEW)) return -EXIST;
	if (!n && !(how & CREATE)) return -NOENT;
	if ((p->folder || how & FOLDER) && (!n || !n->folder)) return n ? -NOTDIR : how & FOLDER ? -INVAL : -NOENT;
	if (n && n->folder) { if (how & (WRITES | EMPTY | CREATE)) return -ISDIR; how = 0; }
	else {
		if ((!n || how & (WRITES | EMPTY)) && limit(3)) return -ROFS;
		if ((how & (WRITES | EMPTY)) == EMPTY) return -INVAL;
		if (!n) {
			if (!fits(0, 0)) return -NOSPC;
			if ((r = step(n = node(0), p->parent, p->name, p->length, 0, 1)) < 0) return r;
		}
		if (how & EMPTY && n->size > 0) resize(n, 0);
	}
	if (i == openRoom) { files = more(files, openRoom * sizeof(Open), 2 * openRoom * sizeof(Open)); for (int k = openRoom; k < 2 * openRoom; k++) files[k] = (Open){ 0 }; openRoom *= 2; }
	n->users++;
	files[i] = (Open){ .is = 1, .node = n, .reads = !!(how & READS), .writes = !!(how & WRITES) };
	return i;
}
// open(folder, path, length, how): how 1: make it when it is not there. 2: it has to be a folder. 4: it must not be there. 8: empty it, which needs 32. 16: to read. 32: to write.
GIVES("open") int open_(int folder, u32 at, u32 length, int how) { ask(); int r = path(folder, at, length, 0); if (r) return r; busy = 1; r = opens(how); busy = 0; return r; }

// close(file, as): closes it (as -1), or gives it the number of another open one, which is closed.
GIVES("close") int close_(int file, int as) {
	Open *o = one(file);
	if (!o || (as != -1 && !one(as))) return none();
	if (as == file) return 0;
	busy = 1;
	Node *goes = as == -1 ? o->node : files[as].node; Open *l = as == -1 ? o : files + as;
	drop(l->names, l->listed);
	if (as != -1) files[as] = *o;
	files[file] = (Open){ 0 };
	int r = shut(goes);
	busy = 0;
	return r;
}

// note(file, new): a number that the program can keep with an open file, 0 at first. Gives the one before; a new one less than 0 changes nothing.
GIVES("note") i64 note(int file, i64 new) { Open *o = one(file); if (!o) return none(); i64 was = o->note; if (new >= 0) o->note = new; return was; }

// move(file, at, length, write, offset): reads (write 0) or writes at an offset, or where the last one ended (-1), or at the end of the file (-2). How many bytes; when it reads, 0 at the end. A stream takes no offset.
GIVES("move") int move(int file, u32 at, u32 length, int write, i64 offset) {
	ask();
	Open *o = one(file); int n = length;
	if (!o) return none();
	if (o->node && o->node->folder) return -ISDIR;
	if (!(write ? o->writes : o->reads)) return -BADF;
	if (!o->node) return offset >= 0 ? -SPIPE : (int)door(write ? STREAM_WRITE : STREAM_READ, file, 0, at, length, THEIRS);
	if (offset < -2 || offset > FARTHEST) return -INVAL;
	i64 from = offset == -1 ? o->place : offset == -2 ? o->node->size : offset;
	// A place outside of the memory ends the program, and not in the middle of a change.
	door(CHECK, 0, 0, at, length, THEIRS);
	if (write && n) {
		busy = 1;
		n = fits(o->node, from + length) ? bytes(o->node, from, at, length) : -NOSPC;
		busy = 0;
	} else if (n) {
		i64 left = o->node->size - from;
		n = left <= 0 ? 0 : left < length ? left : length;
		if (n) n = transfer(o->node, from, at, n, 0, THEIRS);
	}
	if (n >= 0 && offset < 0) o->place = from + n;
	return n;
}

// seek(file, offset, from): from the start (0), where it is (1) or the end (2). The new place.
GIVES("seek") i64 seek(int file, i64 offset, int from) {
	Open *o = one(file);
	if (!o || !o->node || o->node->folder) return o && !o->node ? -SPIPE : none();
	if ((u32)from > 2 || offset > FARTHEST) return -INVAL;
	i64 to = offset + (from == 0 ? 0 : from == 1 ? o->place : o->node->size);
	return to < 0 || to > FARTHEST ? -INVAL : (o->place = to);
}

// size(file, new): the size in bytes. new: what it becomes, or -1, or -2: all of it is on the disk when this ends.
GIVES("size") i64 size(int file, i64 new) {
	ask();
	Open *o = one(file); i64 r = 0;
	if (!o || !o->node || o->node->folder) return none();
	Node *n = o->node;
	if (new >= 0 && !o->writes) return -INVAL;
	if ((new < 0 && new != -2) || limit(3)) return n->size;
	busy = 1;
	if (new < 0) r = n->changed && !n->gone ? save() : size_(0, -2);
	else r = new > FARTHEST || !fits(n, new) ? -NOSPC : resize(n, new);
	busy = 0;
	return r < 0 ? r : n->size;
}

static int changes(int what) {
	Path *p = paths, *q = paths + 1; Node *n = p->node, *gone = 0;
	if (what == 1) return n ? -EXIST : !fits(0, 0) ? -NOSPC : step(node(1), p->parent, p->name, p->length, 0, 1);
	if (what < 3) { gone = n; n = 0; }
	else {
		if (q->folder && !n->folder) return -NOTDIR;
		gone = q->node;
		if (gone == n) return 0;
		if (!q->name) return -INVAL;
		for (Node *up = q->parent; up; up = up->parent) if (up == n) return -INVAL;
		if (gone && gone->folder != n->folder) return n->folder ? -NOTDIR : -ISDIR;
	}
	if (gone && gone->folder && hasSome(gone)) return -NOTEMPTY;
	return step(n, q->parent, q->name, q->length, gone, 0);
}
// change(what, folder, path, length, folder2, path2, length2): removes a file (0), makes a folder (1), removes one (2), gives a file or folder another name (3).
GIVES("change") int change(int what, int folder, u32 at, u32 length, int folder2, u32 at2, u32 length2) {
	ask();
	int r = path(folder, at, length, 0); Node *n = paths[0].node;
	if (r) return r;
	if (limit(3)) return -ROFS;
	if ((u32)what > 3 || !paths[0].name) return -INVAL;
	if (what != 1) {
		if (!n) return -NOENT;
		if (what == 0 && n->folder) return -ISDIR;
		if (!n->folder && (paths[0].folder || what == 2)) return -NOTDIR;
	}
	if (what == 3 && (r = path(folder2, at2, length2, 1))) return r;
	busy = 1; r = changes(what); busy = 0;
	return r;
}

// entry(folder, i, to, room): name i in a folder, or -1 behind the last one. 24 bytes, then the name as UTF-8; gives the length of all of it, and writes as much as there is room. 0: i + 1; 8: the number of info; 16: the length of the
// name; 20: a byte, 3 for a folder, 4 for a file. The first two are . and .. Asking for the first one looks the folder up again.
// The names are copies, one behind the other as they go out, because the program may remove some meanwhile.
static u8 *entryAt(u8 *b, i64 i, Node *n, const u8 *name, u32 length) {
	*(i64 *)b = i; *(i64 *)(b + 8) = n->number + 1; *(u32 *)(b + 16) = length; *(u32 *)(b + 20) = n->folder ? 3 : 4;
	__builtin_memcpy(b + 24, name, length);
	return b + ((24 + length + 7) & ~7);
}
GIVES("entry") int entry(int folder, int i, u32 to, u32 room) {
	Open *o = one(folder);
	if (!o) return none();
	Node *f = o->node;
	if (!f || !f->folder) return -NOTDIR;
	if (!o->names || !i) {
		u32 size = 64;
		for (int k = 0; k < count; k++) if (all[k]->parent == f) size += (24 + all[k]->length + 7) & ~7;
		busy = 1;
		drop(o->names, o->listed);
		u8 *b = o->names = take(o->listed = size); i64 at = 1;
		b = entryAt(b, at++, f, (const u8 *)".", 1); b = entryAt(b, at++, f->parent ? f->parent : f, (const u8 *)"..", 2);
		for (int k = 0; k < count; k++) if (all[k]->parent == f) b = entryAt(b, at++, all[k], all[k]->name, all[k]->length);
		o->at = o->i = busy = 0;
	}
	if (i < 0) return -1;
	if (i < o->i) o->at = o->i = 0;
	for (; o->i < i && o->at < o->listed; o->i++) o->at += (24 + *(u32 *)(o->names + o->at + 16) + 7) & ~7;
	if (o->at >= o->listed) return -1;
	u8 *b = o->names + o->at; u32 length = 24 + *(u32 *)(b + 16);
	door(COPY, 1, to, AT(b), room < length ? room : length, THEIRS);
	return length;
}

// info(folder, path, length, to): 64 bytes about a file or folder. A length of -1: about the open one. 0: the device; 8: a number of its own; 16: a byte, 2 for a stream, 3 for a folder and 4 for a file; 24: 1; 32: the size; 40, 48, 56: the
// times of the last access, the last change of the content and of the file, in nanoseconds since 1970.
GIVES("info") int info(int folder, u32 at, u32 length, u32 to) {
	static i64 b[8];
	int e = name(folder, at, length); Node *n = named;
	if (e) return e;
	b[0] = b[3] = 1; b[1] = n ? n->number + 1 : 0; b[2] = !n ? 2 : n->folder ? 3 : 4; b[4] = n ? n->size : 0; b[5] = n ? n->read : 0; b[6] = b[7] = n ? n->written : 0;
	door(COPY, 1, to, AT(b), 64, THEIRS);
	return 0;
}

// times(folder, path, length, read, written): sets the times of info; less than 0 leaves one as it is. A length of -1: of the open one.
GIVES("times") int times(int folder, u32 at, u32 length, i64 read, i64 written) {
	int e = name(folder, at, length); Node *n = named;
	if (e || !n) return e ? e : -BADF;
	if (limit(3)) return -ROFS;
	i64 r = n->read, w = n->written;
	busy = 1;
	if (read >= 0) n->read = read;
	if (written >= 0) n->written = written;
	e = save();
	if (e < 0) { n->read = r; n->written = w; }
	busy = 0;
	return e;
}

// ---- texts, time, random bytes. C# gives a text as it has it, two bytes a letter: its encoders of UTF-8 would bring those for five other sorts of text

static u32 made;
// UTF-8 of text i of a list, for whoever drops as many bytes as wide says, or 0. How long it is stands in made.
static u32 wide;
static u8 *utf8(int which, int i) {
	int n = door(TEXT, which, i, 0, 0, OURS);
	if (n < 0) return 0;
	u16 *s = take(2 * n); u8 *b = take(wide = 3 * n + 1), *p = b;
	door(TEXT, which, i, AT(s), 2 * n, OURS);
	for (int k = 0; k < n; k++) {
		u32 c = s[k];
		if (c >> 10 == 0x36 && k + 1 < n && s[k + 1] >> 10 == 0x37) c = 0x10000 + ((c & 0x3FF) << 10) + (s[++k] & 0x3FF);
		else if (c >> 11 == 0x1B) c = 0xFFFD;
		if (c < 0x80) { *p++ = c; continue; }
		if (c < 0x800) *p++ = 0xC0 | c >> 6;
		else { if (c < 0x10000) *p++ = 0xE0 | c >> 12; else { *p++ = 0xF0 | c >> 18; *p++ = 0x80 | (c >> 12 & 63); } *p++ = 0x80 | (c >> 6 & 63); }
		*p++ = 0x80 | (c & 63);
	}
	made = p - b; drop(s, 2 * n);
	return b;
}
// text(which, i, to, room): the length of argument i (which 0) or variable i (1) as UTF-8, or -1. Writes as much of it as there is room.
GIVES("text") int text(int which, int i, u32 to, u32 room) {
	start();
	u8 *b = which == 0 || which == 1 ? utf8(which, i) : 0;
	if (!b) return -1;
	u32 n = made, w = wide;
	door(COPY, 1, to, AT(b), room < n ? room : n, THEIRS);
	drop(b, w);
	return n;
}
// time(clock): nanoseconds since 1970 (clock 0), or since some moment, never going back (any other).
GIVES("time") i64 time_(int clock) { return door(TIME, clock, 0, 0, 0, OURS); }
// random(to, length)
GIVES("random") void random_(u32 to, u32 length) { door(RANDOM, 0, 0, to, length, THEIRS); }
// exit(code)
GIVES("exit") void exit_(int code) { door(EXIT, code, 0, 0, 0, OURS); }

// ---- for the game. Its path is text 0 of list 2, and what it reads or writes are the bytes of whose 2

// Reads what is there. A program's first call would do it too, with its steps.
GIVES(".start") int start_(int any) { (void)any; return start(); }

static int flush(void) {
	int i = 0, r;
	while (i < count && (!all[i]->changed || all[i]->gone)) i++;
	if (i == count && unsure < 2) return 0;
	busy = 1; r = save(); busy = 0;
	return r;
}
// What programs wrote and did not close is on the disk when this ends.
GIVES(".flush") int flush_(int any) { (void)any; return begun && !busy ? flush() : 0; }
// Closes all files. The next call begins anew.
GIVES(".end") int end_(int any) { int r = flush_(any); clear(); return r; }

// How long the paths of all files are, in order and with a 0 between them. all: gives them too.
GIVES(".names") int names_(int all_) {
	int n = 0, r = start(); u32 at = 0;
	if (r < 0) return r;
	u8 **list = take(count * 4);
	for (int k = 0; k < count; k++) {
		if (all[k]->folder || all[k]->gone) continue;
		u32 length = 0; for (Node *u = all[k]; u != &root; u = u->parent) length += u->length + 1;
		u8 *b = take(4 + length), *p = b + 3 + length;
		*(u32 *)b = length - 1;
		for (Node *u = all[k]; u != &root; u = u->parent) { p -= u->length; __builtin_memcpy(p, u->name, u->length); if (p > b + 4) *--p = '/'; }
		list[n++] = b;
	}
	int gap = 1; while (gap < n) gap = gap * 3 + 1;
	for (; gap; gap /= 3) for (int i = gap; i < n; i++) {
		u8 *x = list[i]; int k = i;
		for (; k >= gap; k -= gap) {
			u8 *y = list[k - gap]; u32 a = *(u32 *)x, b = *(u32 *)y, m = 0;
			while (m < a && m < b && x[4 + m] == y[4 + m]) m++;
			if (m == b || (m < a && x[4 + m] > y[4 + m])) break;
			list[k] = y;
		}
		list[k] = x;
	}
	for (int i = 0; i < n; i++) {
		u32 length = *(u32 *)list[i];
		// The path with the 0 behind it.
		if (all_) door(COPY, 1, at, AT(list[i] + 4), i < n - 1 ? length + 1 : length, GAME);
		at += length + 1; drop(list[i], 4 + length + 1);
	}
	drop(list, count * 4);
	return n ? at - 1 : 0;
}

// The size of a file, or -1 when there is none. all: gives its bytes too.
GIVES(".get") i64 get_(int all_) {
	int r = start(); Path *p = paths;
	if (r < 0) return r;
	if (!hasFolder) return -1;
	u8 *b = utf8(2, 0); u32 w = wide;
	r = resolve(&root, b, made, p);
	drop(b, w);
	if (r || !p->node || p->node->folder) return -1;
	r = all_ ? transfer(p->node, 0, 0, p->node->size, 0, GAME) : 0;
	return r < 0 ? r : p->node->size;
}

static int puts_(const u8 *b, u32 length, u32 size) {
	Node *at = &root, *n; int r = 0;
	for (u32 i = 0, to; ; i = to + 1) {
		for (to = i; to < length && b[to] != '/'; ) to++;
		if (!isName(b + i, to - i)) return 1;
		n = find(at, b + i, to - i);
		if (n && n->folder != (to < length)) return 1;
		if (to == length) {
			Node *new = node(0);
			lengthen(new, blocksOf(size)); r = transfer(new, 0, 0, size, 1, GAME);
			if (r < 0) { cut(new, 0); discard(new); return r; }
			new->size = size;
			return step(new, at, b + i, to - i, n, 1);
		}
		if (!n && (r = step(n = node(1), at, b + i, to - i, 0, 1)) < 0) return r;
		at = n;
	}
}
// Puts a file in the place of the old one in one step, with the folders before it. 1: a name that cannot be. The limits of the program do not count.
GIVES(".put") int put_(u32 size) {
	ask();
	int r = start();
	if (r < 0) return r;
	u8 *b = utf8(2, 0); u32 w = wide;
	busy = 1; r = puts_(b, made, size); busy = 0;
	drop(b, w);
	return r;
}
