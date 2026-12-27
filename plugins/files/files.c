// A file system in WebAssembly for the class Services, over a door to the device that knows only the bytes of three files: 0 has blocks, 1 and 2 are an index: all names, and behind them what changed since. 3 to 5 are what stood in them when nobody could read them.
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

enum { BADF = 8, EXIST = 20, ILSEQ = 25, INVAL = 28, IO = 29, ISDIR = 31, MFILE = 33, NAMETOOLONG = 37, NOENT = 44, NOSPC = 51, NOTDIR = 54, NOTEMPTY = 55, NOTSUP = 58, ROFS = 69, SPIPE = 70, NOTCAPABLE = 76 };
enum { CREATE = 1, FOLDER = 2, NEW = 4, EMPTY = 8, READS = 16, WRITES = 32 };
enum { BLOCK = 4096, LONGEST = 765, MOST_INDEX = 16 << 20, MOST_NAMES = 64 << 20 };
#define FARTHEST (1LL << 60) // so that a sum of two is still right
// "WFS1". Each later form has another digit there and keeps the head, so that this one knows it, says so and touches nothing.
#define SIGN 0x31534657
#define ISOURS(sign) (((sign) & 0xFFFFFF) == (SIGN & 0xFFFFFF))
#define UP(length) (((length) + BLOCK - 1) & -BLOCK)

// 0: the most bytes, 1: how many may be open, 2: whether there is a folder, 3: whether it may only be read, 4: the number of the program that calls.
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

// One that was removed while it is open has no parent and lives until it is closed. blocks: the numbers of its blocks in file 0, or 0, where the cover is, for one with nothing but zeros. entry: how long it is in the index.
// changed: the index does not have it as it is; 2: only since this call began. known: the index has it. up: for a moment the number of its parent, or its place in a list.
typedef struct Node { struct Node *parent; u8 *name; u32 length, *blocks, count, room, entry; int number, users, up; i64 size, read, written; u8 folder, gone, changed, known; } Node;
// names: the numbers of what is in a folder, as it was when the program asked for the first one. Without a node it is a stream.
typedef struct { Node *node; u32 *names, listed, room; i64 place, note; u8 is, reads, writes; } Open;
// What a program has open. Each has its own.
typedef struct Set { struct Set *next; Open *files; int of, room; } Set;
static Node root, **all;
static Set *sets, *set;
static int count, next, begun, fault, hasFolder;
static i64 used, most, lengths;

// Something changes. When a call ends in the middle, the next one begins with what is on the disk. broke: something was lost by that, and Flush has to say it.
static int busy, broke;
// The steps of the program do not end this call any more: they have to be enough for its cost, and what it takes beyond is counted when it ends. So a change that begins comes to its end.
static void hold(i64 cost) { door(CHECK, 1, cost, 0, 0, OURS); busy = 1; }
// The time of the change. Whoever changes something asks for it first: the game may answer with a function that reads files itself.
static i64 stamp;
static void ask(void) { stamp = now(); }

// Of each block of file 0 what it is. FRESH: no index names it yet. LATER: free when the next index is on the disk, for the one that is there names it.
// WET: it was written, and may not be on the disk. LISTED: it stands in touched, which has all that changed since the last index.
enum { FREE, USED, FRESH, LATER, WET = 4, LISTED = 8 };
#define IS(block) (map[block] & 3)
static u8 *map;
static u32 blocks, first, later, *touched, touches;

// The index that counts: its version, and in which file it is.
static u32 version;
static int slot;
// Of both files: how long they are; where the first change stands and where the next one goes; the sum of the last one, on which that of the next one builds; and whether all changes are there.
static u32 have[3], base[3], at_[3], chain[3];
static u8 whole[3];
// How long an index of all is that is there now.
static u32 had;
// dirty: file 0 has something that may not be on the disk. lost: it said once that it is not, and then a disk may have forgotten it. unsure: the index that this start found may not be on the disk, for whoever wrote it ended before it knew; 2: the disk said so.
static int dirty, lost, unsure;
// found: no change was made since the start. What it found may stand in the memory of the system only: a disk that refused and forgot it says yes to whoever asks the next time. So it goes there again before the first change counts on it.
static int found;
// The disk took a change and refused to say that it has it. So it may be there at the next start, though the program heard an error. It has to go before anything else is written.
static int doubt; static u32 doubtAt;
// Block 0 of file 0 is a cover with a number, which goes up with the content, and the index has the one that it belongs to. So nobody takes an index and blocks of two times for one state. headed: the cover has the next number already.
static u32 content, cover[4]; static int headed;
static u8 zeros[BLOCK], page[BLOCK], other[BLOCK];
static u32 head[4];

static i64 size_(int file, i64 new) { return door(SIZE, file, new, 0, 0, OURS); }

static int equal(const u8 *a, const u8 *b, u32 n) { while (n--) if (*a++ != *b++) return 0; return 1; }

static void touch(u32 block, int how) {
	if (!(map[block] & LISTED)) { touched = more(touched, touches * 4, touches * 4 + 4); touched[touches++] = block; }
	map[block] |= LISTED | how;
}
static void mark(u32 block, int how) {
	if (block >= blocks) { u32 n = blocks ? blocks : 256; while (n <= block) n *= 2; map = more(map, blocks, n); blocks = n; }
	later += (how == LATER) - (IS(block) == LATER);
	map[block] = (map[block] & ~3) | how;
	if (how == FREE && block < first) first = block;
	if (how == FRESH || how == LATER) touch(block, 0);
}
static u32 block(void) { while (first < blocks && IS(first)) first++; u32 b = first; mark(b, FRESH); return b; }
static void lose(u32 block) { mark(block, IS(block) == FRESH ? FREE : LATER); }

// Reads a part of a file and writes it again, for a disk that forgot it.
static int again(int file, i64 at, u32 length) {
	int r = door(READ, file, at, AT(other), length, OURS);
	return r < 0 ? r : (int)door(WRITE, file, at, AT(other), length, OURS);
}

// Comes before everything that a dead battery could mix up with what was there: the first write into a block that is free now, and into the file of the next index.
static int ready(int changes) {
	int r;
	if (changes && found) { found = 0; unsure = 2; }
	if (doubt) {
		if ((r = door(WRITE, doubt, doubtAt, AT(zeros), 16, OURS)) < 0 || (r = size_(doubt, -2)) < 0) return r;
		doubt = 0;
	}
	if (unsure) {
		if (unsure > 1) for (u32 at = 0; at < at_[slot]; at += BLOCK) if ((r = again(slot, at, BLOCK)) < 0) return r;
		if ((r = size_(slot, -2)) < 0) { unsure = 2; return r; }
		unsure = 0;
	}
	return 0;
}

static int write_(int file, i64 at, u32 from, u32 length, int whose) {
	int r;
	if (!file) {
		if ((r = ready(1)) < 0) return r;
		dirty = 1;
		if (!headed) {
			cover[0] = SIGN; cover[1] = content + 1; cover[2] = ~cover[1];
			if ((r = door(WRITE, 0, 0, AT(cover), 16, OURS)) < 0) return r;
			headed = 1;
		}
		for (u32 b = at / BLOCK; b <= (at + length - 1) / BLOCK; b++) touch(b, WET);
	}
	r = door(WRITE, file, at, from, length, whose);
	if (r >= 0 && (file == 1 || file == 2) && at + length > have[file]) have[file] = at + length;
	return r;
}

// The content is on the disk when this ends. After a refusal Linux takes the bytes for written, so they go there again.
static int flushed(void) {
	int r;
	if (!dirty) return 0;
	if (lost) {
		if (headed && (r = again(0, 0, 16)) < 0) return r;
		for (u32 i = 0; i < touches; i++) if (map[touched[i]] & WET && IS(touched[i]) && (r = again(0, (i64)touched[i] * BLOCK, BLOCK)) < 0) return r;
	}
	if ((r = size_(0, -2)) < 0) { lost = 1; return r; }
	for (u32 i = 0; i < touches; i++) map[touched[i]] &= ~WET;
	dirty = lost = 0;
	return 0;
}

static void cut(Node *one, u32 n) {
	for (u32 i = n; i < one->count; i++) if (one->blocks[i]) lose(one->blocks[i]);
	if (n < one->count) one->count = n;
}
static void lengthen(Node *one, u32 n) {
	if (n > one->room) { one->blocks = more(one->blocks, one->room * 4, n * 4); one->room = n; }
	for (; one->count < n; one->count++) one->blocks[one->count] = 0;
}
static u32 blocksOf(i64 size) { return (size + BLOCK - 1) / BLOCK; }

// What a file or folder counts: its blocks, and 2,048 for its name, which stands in two indexes with a quarter more for changes.
static i64 weight(i64 size) { return 2048 + ((size + BLOCK - 1) & -BLOCK); }
static void sized(Node *one, i64 size) { used += weight(size) - weight(one->size); one->size = size; one->written = stamp; one->changed = 1; }

// ---- the index. A part of it: SIGN, version, length, sum, then for each file or folder its number, that of its parent or 0, times, size, 1 for a folder and 2 for one that is gone, the length of the name, how many rows of blocks, 0, the name in whole words,
// the rows: the first block and how many. At the end the number of the cover. The first part has all, in the order of the numbers. Each one behind it begins with a block of its own, so that writing it touches nothing that counts, and has what changed.
// Its sum has that of the part before in it: what stands there from an older time does not fit.

static u32 sum(const u32 *p, u32 n) { u32 h = 2166136261u; for (n >>= 2; n--; p++) h = (h ^ *p) * 16777619u; return h; }
static u32 *put(u32 *p, i64 v) { p[0] = v; p[1] = v >> 32; return p + 2; }
static i64 get(const u32 *p) { return p[0] | (i64)p[1] << 32; }
static int isRow(Node *n, u32 k) { return !k || n->blocks[k] != (n->blocks[k - 1] ? n->blocks[k - 1] + 1 : 0); }
static u32 entryOf(Node *n) { u32 r = 48 + ((n->length + 3) & ~3); for (u32 k = 0; k < n->count; k++) if (isRow(n, k)) r += 8; return r; }
static int isNews(Node *n) { return n->gone ? n->known : n->changed || !n->known; }

// How many changes stand behind an index, in bytes, before it is written anew.
static u32 mostChanges(void) { return had / 4 > 8 * BLOCK ? had / 4 : 8 * BLOCK; }

static u32 *part(u32 size, int all_) {
	u32 *b = take(UP(size)), *p = b + 4;
	for (int i = 0; i < count; i++) {
		Node *n = all[i];
		if (all_ ? n->gone : !isNews(n)) continue;
		*p++ = n->number;
		if (n->gone) { p[7] = 2; p += 11; continue; }
		*p++ = n->parent->number;
		p = put(put(put(p, n->read), n->written), n->size);
		*p++ = n->folder; *p++ = n->length;
		u32 *rows = p++; p++;
		__builtin_memcpy(p, n->name, n->length); p += (n->length + 3) >> 2;
		for (u32 k = 0; k < n->count; k++) { if (isRow(n, k)) { *p++ = n->blocks[k]; *p++ = 0; ++*rows; } p[-1]++; }
	}
	*p = content + headed;
	b[0] = SIGN; b[1] = version + 1; b[2] = size;
	return b;
}
// Writes a part into a file: at 0 all, or a change behind the last one.
static int lay(int file, u32 at, u32 *b, u32 s) {
	b[3] = (at ? (s ^ chain[file]) * 16777619u : s) ^ b[1];
	int r = write_(file, at, AT(b), at ? UP(b[2]) : b[2], OURS);
	if (r < 0) return r;
	at_[file] = at + UP(b[2]); if (!at) base[file] = at_[file];
	chain[file] = b[3];
	return 0;
}

// Where the last block of file 0 ends that somebody needs.
static i64 trimmed(void) { u32 last = blocks; while (last > 1 && !IS(last - 1)) last--; return (i64)last * BLOCK; }
static int save(void) {
	u32 size = 20, full = 20; int r, o = 3 - slot, goes = 0;
	if ((r = ready(1)) < 0) return r;
	for (int i = 0; i < count; i++) {
		Node *n = all[i]; int isNew = isNews(n); u32 e = n->gone ? 48 : isNew ? entryOf(n) : n->entry;
		if (!n->gone) full += e;
		if (isNew) size += e;
		if (full > MOST_INDEX) return -NOSPC;
	}
	// What the index counts on comes first.
	if ((r = flushed()) < 0) return r;
	// Both files have the room for all names, before one more comes. So what adds none, such as a file that goes, finds room on a full disk: a change that has none behind the others gives way to all names over what is there.
	for (int k = 1; k < 3; k++) while (have[k] < full) if ((r = write_(k, have[k], AT(zeros), BLOCK - have[k] % BLOCK, OURS)) < 0) return r;
	u32 *b = part(size, 0), s = sum(b + 4, size - 16), place = at_[o]; int alone = !whole[o] || at_[o] - base[o] + UP(size) > mostChanges();
	r = alone ? -NOSPC : lay(o, place, b, s);
	if (r == -NOSPC) { place = 0; u32 *f = part(full, 1); r = lay(o, 0, f, sum(f + 4, full - 16)); drop(f, UP(full)); }
	int written = r >= 0;
	if (written) r = size_(o, -2);
	if (r < 0) {
		// Nobody shall find one that did not happen. A write that failed is no whole one; one that the disk did not confirm may be.
		whole[o] = 0; doubt = o; doubtAt = place;
		if (ready(1) < 0 && !written) doubt = 0;
		drop(b, UP(size));
		return r;
	}
	whole[o] = 1; had = full;
	// The other file gets the change too. Nobody waits for that: it counts on nothing of it.
	int l = slot;
	if (whole[l]) whole[l] = at_[l] - base[l] + UP(size) <= mostChanges() && lay(l, at_[l], b, s) >= 0;
	drop(b, UP(size));
	version++; slot = o; content += headed; headed = 0;
	for (int i = 0; i < count; i++) { Node *n = all[i]; if (isNews(n)) n->entry = entryOf(n); n->changed = 0; n->known = !n->gone; }
	for (u32 i = 0; i < touches; i++) { u32 k = touched[i]; map[k] &= 3; if (map[k] == LATER) { mark(k, FREE); goes = 1; } else if (map[k]) map[k] = USED; }
	touches = 0;
	// What is behind the last one goes back to the device, when that is worth it.
	if (goes && size_(0, -1) > trimmed() + 64 * BLOCK) size_(0, trimmed());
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

static void add(Node *one) { all = more(all, count * sizeof(Node *), (count + 1) * sizeof(Node *)); all[count++] = one; one->number = ++next; used += weight(one->size); }
// The numbers in all go up.
static Node *by(int number) {
	int a = 0, b = count;
	while (a < b) { int m = (a + b) >> 1; if (all[m]->number < number) a = m + 1; else b = m; }
	return a < count && all[a]->number == number ? all[a] : 0;
}
static void discard(Node *one) { drop(one->name, one->length); drop(one->blocks, one->room * 4); drop(one, sizeof(Node)); }
static void remove(Node *one) {
	int k = 0;
	used -= weight(one->size);
	for (int i = 0; i < count; i++) if (all[i] != one) all[k++] = all[i];
	count = k; discard(one);
}

static void nothing(void) { count = next = 0; all = 0; map = 0; blocks = first = later = touches = 0; touched = 0; used = lengths = 0; mark(0, USED); }
static void clear(void) {
	end = 0; __builtin_memset(freed, 0, sizeof freed);
	begun = busy = dirty = lost = unsure = found = doubt = headed = 0; sets = set = 0; version = content = had = 0; slot = 1;
	for (int i = 1; i < 3; i++) have[i] = base[i] = at_[i] = whole[i] = 0;
	nothing();
}

// Reads a file of the index: 1 when its first part is whole, 0 when not. holds: whether something was written there, and not only the room for one, or a part of the first one before the game ended.
static int holds;
static u32 *image[3], long_[3], versions[3];
static int look(int file) {
	i64 r = size_(file, -1);
	if (r == -NOENT && limit(3)) r = 0;
	if (r < 0) return r;
	have[file] = r > 2 * MOST_INDEX ? 2 * MOST_INDEX : r; image[file] = 0;
	if (have[file] < 16) return 0;
	if ((r = door(READ, file, 0, AT(head), 16, OURS)) < 0) return r;
	// 0 is also what stands over one that did not happen.
	holds |= head[0] && !(head[0] == SIGN && head[1] == 1);
	if (!ISOURS(head[0]) || head[2] < 20 || head[2] > have[file]) return 0;
	u32 n = long_[file] = have[file] & ~3, *b = image[file] = take(n);
	if ((r = door(READ, file, 0, AT(b), n, OURS)) < 0) return r;
	for (u32 at = 0; n >= 20 && at <= n - 20; ) {
		u32 *p = b + at / 4, length = p[2];
		if (!ISOURS(p[0]) || length < 20 || length & 3 || length > n - at) break;
		u32 s = sum(p + 4, length - 16);
		if (((at ? (s ^ chain[file]) * 16777619u : s) ^ p[1]) != p[3]) break;
		// A later form, and whole.
		if (p[0] != SIGN) return -NOTSUP;
		versions[file] = p[1]; chain[file] = p[3];
		at_[file] = at += UP(length); if (!base[file]) base[file] = at;
	}
	return base[file] > 0;
}

// Whether what stands in a part can be: somebody may have changed it, and whatever its sum says it counts as damaged then.
static int names(const u32 *p, const u32 *e, int isFirst) {
	while (p < e) {
		if (e - p < 12) return 0;
		int number = p[0]; Node *n = by(number);
		if (isFirst && (n || p[8] & 2)) return 0;
		if (p[8] & 2) { if (!n) return 0; lengths -= n->count; remove(n); p += 12; continue; }
		u32 rows = p[10], words = (p[9] + 3) >> 2, k = 0; i64 size = get(p + 6);
		if (number < 1 || (!n && count && number <= all[count - 1]->number) || p[9] > LONGEST || words > e - p - 12 || !isName((const u8 *)(p + 12), p[9])) return 0;
		if (size < 0 || size > (i64)BLOCK << 22 || (p[8] & 1 && size)) return 0;
		if (!n) { add(n = take(sizeof(Node))); n->number = next = number; }
		else { used -= weight(n->size); lengths -= n->count; n->count = 0; drop(n->name, n->length); }
		n->up = p[1]; n->read = get(p + 2); n->written = get(p + 4); n->size = size; n->folder = p[8] & 1; n->length = p[9]; used += weight(size) - (n->known ? 0 : weight(0)); n->known = 1;
		n->name = take(n->length); __builtin_memcpy(n->name, p + 12, n->length); p += 12 + words;
		u32 c = blocksOf(size);
		if (rows > (e - p) / 2 || (lengths += c) > 1 << 22) return 0;
		lengthen(n, c);
		for (; rows--; p += 2) {
			if (p[1] > c - k) return 0;
			for (u32 i = 0; i < p[1]; i++, k++) n->blocks[k] = p[0] && p[0] < 1u << 30 ? p[0] + i : 0;
		}
		if (k != c) return 0;
	}
	return 1;
}
static int fit(u32 there) {
	for (int i = 0; i < count; i++) {
		Node *n = all[i];
		for (u32 k = 0; k < n->count; k++) {
			u32 b = n->blocks[k];
			if (!b) continue;
			// A block that the file does not have any more reads as zeros.
			if (b >= there) { n->blocks[k] = 0; continue; }
			if (b < blocks && map[b]) return 0;
			mark(b, USED);
		}
		n->parent = n->up ? by(n->up) : &root;
		if (!n->parent || (n->up && !n->parent->folder)) return 0;
		had += n->entry = entryOf(n);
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

static int load(int file, i64 size) {
	nothing(); had = 20;
	for (u32 at = 0; at < at_[file]; ) {
		const u32 *p = image[file] + at / 4, *e = p + p[2] / 4 - 1;
		if (!names(p + 4, e, !at)) return 0;
		content = *e; at += UP(p[2]);
	}
	// The blocks are of this index, or of a change after it that did not come to its end. A cover that nobody can read says nothing.
	int isCover = cover[0] == SIGN && cover[2] == ~cover[1], isNone = !cover[0] && !cover[1] && !cover[2];
	if (isCover ? cover[1] - content > 1 : isNone && content) return 0;
	if (!fit(size / BLOCK > 1u << 30 ? 1u << 30 : size / BLOCK)) return 0;
	version = versions[file]; slot = file; whole[file] = 1;
	dirty = unsure = found = 1;
	// Nobody makes so many files. Before there are no numbers left they begin again, and both files with them.
	if (next > 1 << 30) { for (int i = 0; i < count; i++) all[i]->number = i + 1; next = count; whole[file] = 0; }
	return 1;
}

// Puts what nobody can read aside, in the place of the one before, for the team to look at. A device without room for it keeps nothing: the game goes on.
static void aside(void) {
	for (int i = 0; i < 3; i++) {
		i64 size = size_(i, -1), r;
		// One that is empty was put aside before the game ended, and what stands there is all that is left of it.
		if (size <= 0) continue;
		r = size_(i + 3, 0);
		for (i64 at = 0; at < size && r >= 0; at += BLOCK) {
			u32 n = size - at < BLOCK ? size - at : BLOCK;
			r = door(READ, i, at, AT(page), n, OURS);
			if (r >= 0) r = write_(i + 3, at, AT(page), n, OURS);
		}
		if (r < 0 || size_(i + 3, -2) < 0) size_(i + 3, 0);
	}
	for (int i = 3; i--; ) size_(i, 0);
	have[1] = have[2] = 0;
}

static int begins(void) {
	clear();
	most = limit(0); if (most > 1LL << 32) most = 1LL << 32;
	hasFolder = limit(2); holds = 0;
	if (hasFolder) {
		int x = look(1), y = x < 0 ? 0 : look(2), r;
		if (x < 0 || y < 0) return x < 0 ? x : y;
		i64 size = size_(0, -1);
		if (size == -NOENT && limit(3)) size = 0;
		if (size < 0) return size;
		__builtin_memset(cover, 0, 16);
		if (size && (r = door(READ, 0, 0, AT(cover), 16, OURS)) < 0) return r;
		// The newer one, and the other one when that is no index: whole and wrong is as good as not there.
		int newer = y && (!x || (int)(versions[2] - versions[1]) > 0) ? 2 : 1;
		r = x || y ? load(newer, size) : 0;
		if (!r && x && y) r = load(3 - newer, size);
		if (!r) {
			holds |= x | y;
			u32 a = have[1], b = have[2];
			clear(); have[1] = a; have[2] = b;
			if (holds && !limit(3)) aside();
		} else for (int i = 1; i < 3; i++) drop(image[i], long_[i]);
		root.folder = 1; root.read = root.written = stamp; root.users = 1 << 30;
		// What this start shows is on the disk, also when the app before was killed and the battery dies now. A disk that refuses is asked again before the first change.
		if (unsure && !limit(3) && ready(0) >= 0) flushed();
	}
	begun = 1;
	return 0;
}
static int start(void) {
	if (begun && !busy) return 0;
	if (busy) for (int i = 0; i < count; i++) broke |= all[i]->changed & 1;
	ask(); return fault = begins();
}

// ---- changes

static Node *find(Node *in, const u8 *name, u32 length) {
	for (int i = 0; i < count; i++) if (all[i]->parent == in && all[i]->length == length && equal(all[i]->name, name, length)) return all[i];
	return 0;
}
static int hasSome(Node *in) { for (int i = 0; i < count; i++) if (all[i]->parent == in) return 1; return 0; }

static void forget(Node *one) { cut(one, 0); remove(one); }

static Node *node(int folder) { Node *n = take(sizeof(Node)); n->folder = folder; n->read = n->written = stamp; return n; }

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
	if (goes) for (u32 i = 0; i < gone->count; i++) if (gone->blocks[i]) mark(gone->blocks[i], LATER);
	int wasChanged = one && one->changed;
	if (one) one->changed |= 2;
	int r = save();
	if (one && r < 0) one->changed = wasChanged;
	if (r < 0) {
		if (isNew) { count--; used -= weight(one->size); cut(one, 0); discard(one); }
		else if (one) { drop(one->name, length); one->parent = was; one->name = old; one->length = oldLength; }
		if (gone) { gone->parent = from; gone->gone = 0; }
		if (goes) for (u32 i = 0; i < gone->count; i++) if (gone->blocks[i]) mark(gone->blocks[i], USED);
		return r;
	}
	if (one) drop(old, oldLength);
	if (goes) { gone->count = 0; remove(gone); }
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
			n->blocks[i] = b; continue;
		}
		int new = !b;
		if (new) b = block();
		// Those that lie behind each other go at once.
		for (; part < left && part < 1 << 20; k++) {
			u32 rest = left - part;
			if (new ? n->blocks[i + k] || rest < BLOCK || (b + k < blocks && IS(b + k)) : n->blocks[i + k] != b + k) break;
			if (new) mark(b + k, FRESH);
			part += rest < BLOCK ? rest : BLOCK;
		}
		i64 place = (i64)b * BLOCK + in;
		r = write ? write_(0, place, at + done, part, whose) : (int)door(READ, 0, place, at + done, part, whose);
		while (new && k--) { if (r < 0) mark(b + k, FREE); else n->blocks[i + k] = b + k; }
		if (r < 0) return r;
	}
	return length;
}

// A file that became shorter may have old bytes behind its end. They go before they would be in it again.
static int blank(Node *n) {
	u32 in = n->size % BLOCK, b = in ? n->blocks[n->size / BLOCK] : 0;
	return b ? write_(0, (i64)b * BLOCK + in, AT(zeros), BLOCK - in, OURS) : 0;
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

// What a change of the index costs at least. A program that has less left does not begin.
static i64 price(void) { return 220000 + 200000LL * (!!dirty + !!unsure); }

static int shut(Node *n) {
	if (!n || --n->users) return 0;
	if (n->gone) { forget(n); return 0; }
	return n->changed ? save() : 0;
}

// ---- names

// folder: it can only be one, for it ends with /, . or ... dot: it ends with ., which is no name for a change.
typedef struct { Node *parent, *node; u8 *name; u32 length; int folder, dot; } Path;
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
		if (length) p->dot = p->folder && length < 2;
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

static Open *one(int i) {
	if (start() < 0) return 0;
	int of = limit(4);
	if (!set || set->of != of) for (set = sets; set && set->of != of; ) set = set->next;
	if (!set) {
		Set *s = take(sizeof(Set)); Open *f = take(8 * sizeof(Open));
		for (int k = 0; k < 3; k++) f[k] = (Open){ .is = 1, .reads = k == 0, .writes = k > 0 };
		if (hasFolder) f[3] = (Open){ .is = 1, .node = &root };
		s->files = f; s->room = 8; s->of = of; s->next = sets; set = sets = s;
	}
	return (u32)i < (u32)set->room && set->files[i].is ? set->files + i : 0;
}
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
	while (i < set->room && set->files[i].is) i++;
	if (i >= limit(1)) return -MFILE;
	if (n && (how & (CREATE | NEW)) == (CREATE | NEW)) return -EXIST;
	if (!n && !(how & CREATE)) return -NOENT;
	if ((p->folder || how & FOLDER) && (!n || !n->folder)) return n ? -NOTDIR : how & FOLDER ? -INVAL : -NOENT;
	if (n && n->folder) { if (how & (WRITES | EMPTY | CREATE)) return -ISDIR; how = 0; }
	else {
		if ((!n || how & (WRITES | EMPTY)) && limit(3)) return -ROFS;
		if ((how & (WRITES | EMPTY)) == EMPTY) return -INVAL;
		hold(n ? 0 : price());
		if (!n) {
			if (!fits(0, 0)) return -NOSPC;
			if ((r = step(n = node(0), p->parent, p->name, p->length, 0, 1)) < 0) return r;
		}
		if (how & EMPTY && n->size > 0) resize(n, 0);
	}
	if (i == set->room) { set->files = more(set->files, i * sizeof(Open), 2 * i * sizeof(Open)); set->room = 2 * i; }
	n->users++;
	set->files[i] = (Open){ .is = 1, .node = n, .reads = !!(how & READS), .writes = !!(how & WRITES) };
	return i;
}
// open(folder, path, length, how): how 1: make it when it is not there. 2: it has to be a folder. 4: it must not be there. 8: empty it, which needs 32. 16: to read. 32: to write.
GIVES("open") int open_(int folder, u32 at, u32 length, int how) { ask(); int r = path(folder, at, length, 0); if (r) return r; r = opens(how); busy = 0; return r; }

// close(file, as): closes it (as -1), or gives it the number of another open one, which is closed.
GIVES("close") int close_(int file, int as) {
	Open *o = one(file);
	if (!o || (as != -1 && !one(as))) return none();
	if (as == file) return 0;
	Open *l = as == -1 ? o : set->files + as; Node *goes = l->node;
	hold(goes && goes->users == 1 && !goes->gone && goes->changed ? price() : 0);
	drop(l->names, l->room);
	if (as != -1) *l = *o;
	*o = (Open){ 0 };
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
		hold(n);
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
	hold(new < 0 ? price() : 0);
	if (new < 0) { r = n->changed && !n->gone ? save() : ready(0); if (r >= 0) r = flushed(); }
	else r = new > FARTHEST || !fits(n, new) ? -NOSPC : resize(n, new);
	busy = 0;
	return r < 0 ? r : n->size;
}

static int changes(int what) {
	Path *p = paths, *q = paths + 1; Node *n = p->node, *gone = 0;
	if (p->dot) return what > 1 ? -INVAL : n ? -EXIST : -NOENT;
	if (what == 1) return n ? -EXIST : !fits(0, 0) ? -NOSPC : step(node(1), p->parent, p->name, p->length, 0, 1);
	if (what < 3) { gone = n; n = 0; }
	else {
		if (q->folder && !n->folder) return -NOTDIR;
		if (q->dot) return q->node ? -INVAL : -NOENT;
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
	hold(price()); r = changes(what); busy = 0;
	return r;
}

// entry(folder, i, to, room): name i in a folder, or -1 behind the last one. 24 bytes, then the name as UTF-8; gives the length of all of it, and writes as much as there is room. 0: i + 1; 8: the number of info; 16: the length of the
// name; 20: a byte, 3 for a folder, 4 for a file. The first two are . and .. Asking for the first one looks the folder up again.
// The first one makes a list of what is there, because the program may remove some meanwhile: those are left out then.
GIVES("entry") int entry(int folder, int i, u32 to, u32 room) {
	static u8 b[24 + LONGEST + 3];
	Open *o = one(folder); Node *f, *n; const u8 *name = (const u8 *)".."; u32 length;
	if (!o) return none();
	f = o->node;
	if (!f || !f->folder) return -NOTDIR;
	if (!o->names || !i) {
		u32 m = 0, *l;
		for (int k = 0; k < count; k++) m += all[k]->parent == f;
		l = take(++m * 4); m = 0;
		for (int k = 0; k < count; k++) if (all[k]->parent == f) l[m++] = all[k]->number;
		drop(o->names, o->room); o->names = l; o->listed = m; o->room = m * 4 + 4;
	}
	if (i < 2) { if (i < 0) return -1; n = i && f->parent ? f->parent : f; length = i + 1; }
	else {
		u32 k = i - 2, from = k;
		for (n = 0; k < o->listed && !((n = by(o->names[k])) && n->parent == f); k++) n = 0;
		if (!n) return -1;
		if (k > from) { __builtin_memmove(o->names + from, o->names + k, (o->listed - k) * 4); o->listed -= k - from; }
		name = n->name; length = n->length;
	}
	*(i64 *)b = i + 1; *(i64 *)(b + 8) = n->number + 1; *(u32 *)(b + 16) = length; *(u32 *)(b + 20) = n->folder ? 3 : 4;
	__builtin_memcpy(b + 24, name, length); length += 24;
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
	i64 r = n->read, w = n->written; int was = n->changed;
	hold(price()); n->changed |= 2;
	if (read >= 0) n->read = read;
	if (written >= 0) n->written = written;
	e = save();
	if (e < 0) { n->read = r; n->written = w; n->changed = was; }
	busy = 0;
	return e;
}

// ---- texts, time, random bytes. C# gives a text as it has it, two bytes a letter: its encoders of UTF-8 would bring those for five other sorts of text

// halves: it had a half of a letter, which no name can have.
static u32 made, halves;
// UTF-8 of text i of a list, for whoever drops as many bytes as wide says, or 0. How long it is stands in made.
static u32 wide;
static u8 *utf8(int which, int i) {
	int n = door(TEXT, which, i, 0, 0, OURS); halves = 0;
	if (n < 0) return 0;
	u16 *s = take(2 * n); u8 *b = take(wide = 3 * n + 1), *p = b;
	door(TEXT, which, i, AT(s), 2 * n, OURS);
	for (int k = 0; k < n; k++) {
		u32 c = s[k];
		if (c >> 10 == 0x36 && k + 1 < n && s[k + 1] >> 10 == 0x37) c = 0x10000 + ((c & 0x3FF) << 10) + (s[++k] & 0x3FF);
		else if (c >> 11 == 0x1B) { c = 0xFFFD; halves = 1; }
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

// What programs wrote and did not close is on the disk when this ends, and so is what the start found.
GIVES(".flush") int flush_(int any) {
	int i = 0, r = 0; (void)any;
	if (busy && start() < 0) return fault;
	if (broke) { broke = 0; return -IO; }
	if (!begun || !hasFolder || limit(3)) return 0;
	while (i < count && (!all[i]->changed || all[i]->gone)) i++;
	busy = 1;
	if (i < count) r = save();
	else if (unsure || doubt) { r = ready(0); if (r >= 0) r = flushed(); }
	busy = 0;
	return r;
}
// A program ended: what it has open is closed, and on the disk.
GIVES(".left") int left_(int of) {
	Set **s = &sets, *l;
	if (begun && !busy) for (; (l = *s); s = &l->next) if (l->of == of) {
		for (int i = 0; i < l->room; i++) {
			Node *n = l->files[i].node;
			drop(l->files[i].names, l->files[i].room);
			if (n && !--n->users && n->gone) forget(n);
		}
		*s = l->next; set = 0; drop(l->files, l->room * sizeof(Open)); drop(l, sizeof(Set));
		break;
	}
	return flush_(0);
}
// Closes all files. The next call begins anew.
GIVES(".end") int end_(int any) { int r = flush_(any); clear(); return r; }

// Whether a comes behind b in the list of names: first the folder, then the name.
static int isBehind(Node *a, Node *b) {
	u32 k = 0;
	if (a->parent != b->parent) return a->parent > b->parent;
	while (k < a->length && k < b->length && a->name[k] == b->name[k]) k++;
	return k < a->length && (k == b->length || a->name[k] > b->name[k]);
}
// How long the paths of all files are, with a 0 between them, folder by folder. all: gives them too.
GIVES(".names") int names_(int all_) {
	int n = 0, r = start(), gap = 1; u32 at = 0;
	if (r < 0 || !count) return r;
	Node **list = take(count * 4), *x; int *begins = take(count * 4 + 4);
	for (int k = 0; k < count; k++) if (!all[k]->gone) { all[k]->up = k + 1; list[n++] = all[k]; begins[k + 1] = -1; }
	begins[0] = -1;
	while (gap < n) gap = gap * 3 + 1;
	for (; gap; gap /= 3) for (int i = gap, k; i < n; i++) {
		x = list[i];
		for (k = i; k >= gap && isBehind(list[k - gap], x); k -= gap) list[k] = list[k - gap];
		list[k] = x;
	}
	// up is the place in all until here, and the place in the list from here on.
	for (int i = n; i--; ) begins[list[i]->parent == &root ? 0 : list[i]->parent->up] = i;
	#define FIRST(folder) begins[(folder) == &root ? 0 : (folder)->up]
	for (Node *in = &root; FIRST(in) >= 0; ) {
		int i = FIRST(in); x = list[i];
		// The next one in this folder, or none.
		FIRST(in) = i + 1 < n && list[i + 1]->parent == in ? i + 1 : -1;
		if (x->folder) in = x;
		else {
			u32 length = 0; for (Node *u = x; u != &root; u = u->parent) length += u->length + 1;
			if ((at += length) > MOST_NAMES) { at = 0; r = -NOSPC; break; }
			if (all_) {
				u32 to = at - 1;
				if (to > length - 1) door(COPY, 1, to - length, AT(zeros), 1, GAME);
				for (Node *u = x; u != &root; u = u->parent) { to -= u->length; door(COPY, 1, to, AT(u->name), u->length, GAME); if (u->parent != &root) door(COPY, 1, --to, AT("/"), 1, GAME); }
			}
		}
		while (in != &root && FIRST(in) < 0) in = in->parent;
	}
	drop(list, count * 4); drop(begins, count * 4 + 4);
	return r < 0 ? r : at ? at - 1 : 0;
}

// The size of a file, or -1 when there is none. all: gives its bytes too.
GIVES(".get") i64 get_(int all_) {
	int r = start(); Path *p = paths;
	if (r < 0) return r;
	if (!hasFolder) return -1;
	u8 *b = utf8(2, 0); u32 w = wide;
	r = resolve(&root, b, made, p);
	drop(b, w);
	if (r || halves || !p->node || p->folder || p->node->folder) return -1;
	r = all_ ? transfer(p->node, 0, 0, p->node->size, 0, GAME) : 0;
	return r < 0 ? r : p->node->size;
}

// The folders before it come with it, in the same step.
static int puts_(const u8 *b, u32 length, u32 size) {
	Node *in = &root, *n = &root, *new; u32 from = 0, to; int r, was = count;
	#define PART(i) for (to = i; to < length && b[to] != '/'; ) to++
	for (u32 i = 0; ; i = to + 1) {
		PART(i);
		if (!isName(b + i, to - i)) return 1;
		if (n) n = find(n, b + i, to - i);
		if (n && n->folder != (to < length)) return 1;
		if (to == length) break;
		if (n) { in = n; from = to + 1; }
	}
	new = node(0); lengthen(new, blocksOf(size)); r = transfer(new, 0, 0, size, 1, GAME); new->size = size;
	if (r < 0) { cut(new, 0); discard(new); return r; }
	for (;; from = to + 1) {
		PART(from);
		if (to == length) break;
		Node *f = node(1); add(f); f->parent = in; f->name = take(f->length = to - from); __builtin_memcpy(f->name, b + from, f->length); in = f;
	}
	r = step(new, in, b + from, to - from, n, 1);
	if (r < 0) while (count > was) { used -= weight(0); discard(all[--count]); }
	return r;
}
// Puts a file in the place of the old one in one step, with the folders before it. 1: a name that cannot be. The limits of the program do not count.
GIVES(".put") int put_(u32 size) {
	ask();
	int r = start();
	if (r < 0) return r;
	u8 *b = utf8(2, 0); u32 w = wide;
	busy = 1; r = halves ? 1 : puts_(b, made, size); busy = 0;
	drop(b, w);
	return r;
}
