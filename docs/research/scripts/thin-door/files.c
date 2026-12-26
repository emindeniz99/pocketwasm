// A file system for plugins/wasi in WebAssembly, over a door to the device that knows only the bytes of three files: 0 has blocks, 1 and 2 are an index, written in turns.
// It gives the functions for files of Services.cs, with the same names, arguments and errors. It has a memory of its own, so what stands in the memory of the program goes through copy.
#include <stdint.h>
#define GIVES(name) __attribute__((export_name(#name)))
typedef uint8_t u8; typedef uint16_t u16; typedef uint32_t u32; typedef int64_t i64; typedef uint64_t u64;

// The function of the app; a sleep is the second. a, at, p and length mean what each number says; theirs: p is a place in the memory of the program and not in this one. What the device refuses is an error below 0.
__attribute__((import_module("app"), import_name("door"))) extern i64 door(int what, int a, i64 at, const void *p, u32 length, int theirs);
enum { TEXT, TIME, RANDOM, EXIT = 4, STREAM_READ, STREAM_WRITE, LIMIT, COPY, READ, WRITE, SIZE };
// Bytes of file 0, 1 or 2.
static int d_read(int file, i64 at, void *to, u32 length, int theirs) { return door(READ, file, at, to, length, theirs); }
static int d_write(int file, i64 at, const void *from, u32 length, int theirs) { return door(WRITE, file, at, from, length, theirs); }
// The size in bytes. new: what it becomes, or -1, or -2: it is on the disk when this ends.
static i64 d_size(int file, i64 new) { return door(SIZE, file, new, 0, 0, 0); }
static void d_copy(void *to, const void *from, u32 length, int toThem) { door(COPY, toThem, (u32)(toThem ? to : from), toThem ? from : to, length, 0); }
// 0: the most bytes, 1: how many may be open, 2: whether there is a folder, 3: whether it may only be read.
static i64 limit(int which) { return door(LIMIT, which, 0, 0, 0, 0); }
static i64 now(void) { return door(TIME, 0, 0, 0, 0, 0); }

enum { BADF = 8, EXIST = 20, ILSEQ = 25, INVAL = 28, IO = 29, ISDIR = 31, MFILE = 33, NAMETOOLONG = 37, NOENT = 44, NOSPC = 51, NOTDIR = 54, NOTEMPTY = 55, ROFS = 69, SPIPE = 70, NOTCAPABLE = 76 };
enum { CREATE = 1, FOLDER = 2, NEW = 4, EMPTY = 8, READS = 16, WRITES = 32 };
enum { BLOCK = 4096, FREE = 0, USED = 1, LATER = 2 };
#define FARTHEST (1LL << 60)
#define SIGN 0x31534657

// ---- memory: pieces of 16 bytes and twice as many each

extern u8 __heap_base;
static u8 *end;
static void *freed[28];
static int class(u32 n) { int k = 0; while ((16u << k) < n) k++; return k; }
static void *take(u32 n) {
	int k = class(n);
	u32 *p = freed[k];
	if (p) { freed[k] = *(void **)p; }
	else {
		if (!end) end = &__heap_base;
		p = (u32 *)end; end += 16u << k;
		while ((u32)end > __builtin_wasm_memory_size(0) << 16)
			if (__builtin_wasm_memory_grow(0, ((u32)end - (__builtin_wasm_memory_size(0) << 16) + 65535) >> 16) == (u32)-1) __builtin_trap();
	}
	__builtin_memset(p, 0, 16u << k);
	return p;
}
static void drop(void *p, u32 n) { if (p) { int k = class(n); *(void **)p = freed[k]; freed[k] = p; } }
static void *more(void *old, u32 was, u32 n) {
	if (old && class(was) == class(n)) return old;
	void *p = take(n);
	if (old) { __builtin_memcpy(p, old, was); drop(old, was); }
	return p;
}

// ---- files and folders

typedef struct Node { struct Node *parent; u8 *name; u32 length, *blocks, count; int number, users, place; i64 size, read, written; u8 folder, gone, changed; } Node;
typedef struct { Node *node, **names; int listed; i64 place, note; u8 is, stream, reads, writes; } Open;
static Node root, **all;
static int count, next, begun, openRoom;
// Something changes. When a call ends in the middle, for its steps are used up, the next one begins with what is on the disk.
static int busy;
static Open *files;
static i64 used, most;
static u32 version;
static u8 *map; // of each block of file 0, whether it is free. LATER: it is, once the next index is on the disk: the one that is there still names it.
static u32 blocks, first;
static const u8 zeros[BLOCK];

static int equal(const u8 *a, const u8 *b, u32 n) { while (n--) if (*a++ != *b++) return 0; return 1; }
static i64 weight(i64 size) { return 2048 + ((size + BLOCK - 1) & -BLOCK); }
static int fits(Node *one, i64 size) { i64 m = weight(size) - (one ? weight(one->size) : 0); return m <= 0 || used + m <= most; }
static Node *find(Node *in, const u8 *name, u32 length) {
	for (int i = 0; i < count; i++) if (all[i]->parent == in && all[i]->length == length && equal(all[i]->name, name, length)) return all[i];
	return 0;
}
static int hasSome(Node *in) { for (int i = 0; i < count; i++) if (all[i]->parent == in) return 1; return 0; }
static void add(Node *one) {
	all = more(all, count * sizeof(Node *), (count + 1) * sizeof(Node *)); all[count++] = one;
	used += weight(one->size); if (one->number > next) next = one->number;
}
static void mark(u32 block, int how) {
	if (block >= blocks) { u32 n = blocks ? blocks : 256; while (n <= block) n *= 2; map = more(map, blocks, n); blocks = n; }
	map[block] = how; if (how == FREE && block < first) first = block;
}
static u32 block(void) { while (first < blocks && map[first]) first++; u32 b = first; mark(b, USED); return b; }
static void cut(Node *one, u32 n) {
	for (u32 i = n; i < one->count; i++) if (one->blocks[i]) mark(one->blocks[i] - 1, LATER);
	if (n < one->count) one->count = n;
}
static void sized(Node *one, i64 size) { used += weight(size) - weight(one->size); one->size = size; one->written = now(); one->changed = 1; }

// ---- the index: SIGN, version, length, sum; for each its number, the place of its parent, times, size, what it is, the length of the name, how many rows of blocks, the name in whole words, the rows

static u32 sum(const u32 *p, u32 n) { u32 h = 2166136261u; for (n >>= 2; n--; p++) h = (h ^ *p) * 16777619u; return h; }

static u32 *put(u32 *p, i64 v) { p[0] = v; p[1] = v >> 32; return p + 2; }
static i64 get(const u32 *p) { return p[0] | (i64)p[1] << 32; }

static int save(void) {
	u32 size = 16;
	for (int i = 0; i < count; i++) { all[i]->place = i; size += 48 + ((all[i]->length + 3) & ~3); for (u32 k = 0; k < all[i]->count; k++) if (!k || all[i]->blocks[k] != (all[i]->blocks[k - 1] ? all[i]->blocks[k - 1] + 1 : 0)) size += 8; }
	u32 *b = take(size), *p = b + 4;
	for (int i = 0; i < count; i++) {
		Node *n = all[i];
		*p++ = n->number; *p++ = n->parent && n->parent != &root ? n->parent->place : -1;
		p = put(put(put(p, n->read), n->written), n->size);
		*p++ = n->gone + 2 * n->folder; *p++ = n->length;
		u32 *rows = p++; p++;
		__builtin_memcpy(p, n->name, n->length); p += (n->length + 3) >> 2;
		for (u32 k = 0; k < n->count; k++) {
			if (!k || n->blocks[k] != (n->blocks[k - 1] ? n->blocks[k - 1] + 1 : 0)) { *p++ = n->blocks[k]; *p++ = 0; ++*rows; }
			p[-1]++;
		}
	}
	b[0] = SIGN; b[1] = version + 1; b[2] = size; b[3] = sum(p - (size - 16) / 4, size - 16) ^ b[1];
	int file = 1 + ((version + 1) & 1), r = d_write(file, 0, b, size, 0);
	i64 f = r < 0 ? r : d_size(file, -2);
	drop(b, size);
	if (f < 0) return f;
	version++;
	u32 last = 0;
	for (u32 i = 0; i < blocks; i++) { if (map[i] == LATER) mark(i, FREE); if (map[i]) last = i + 1; }
	// What is behind the last one goes back to the device, when that is worth it.
	if (d_size(0, -1) > ((i64)last + 64) * BLOCK) d_size(0, (i64)last * BLOCK);
	return 0;
}

static int load(int file, u32 *was) {
	i64 have = d_size(file, -1);
	u32 h[4];
	if (have < 16 || d_read(file, 0, h, 16, 0) != 16 || h[0] != SIGN || h[2] < 16 || h[2] > have || h[2] & 3 || h[1] <= *was) return 0;
	u32 *b = take(h[2]), *p = b + 4, *e = b + h[2] / 4;
	if (d_read(file, 0, b, h[2], 0) != (int)h[2] || (sum(p, h[2] - 16) ^ h[1]) != h[3]) { drop(b, h[2]); return 0; }
	all = 0; count = next = 0; used = 0; map = 0; blocks = first = 0;
	while (p + 12 <= e) {
		Node *n = take(sizeof(Node));
		n->number = p[0]; n->place = p[1]; n->read = get(p + 2); n->written = get(p + 4); n->size = get(p + 6); n->gone = p[8] & 1; n->folder = p[8] >> 1; n->length = p[9];
		u32 rows = p[10]; p += 12;
		n->name = take(n->length); __builtin_memcpy(n->name, p, n->length); p += (n->length + 3) >> 2;
		n->count = (n->size + BLOCK - 1) / BLOCK; n->blocks = take(n->count * 4);
		for (u32 k = 0; rows--; p += 2) for (u32 i = 0; i < p[1] && k < n->count; i++, k++) if (p[0]) { n->blocks[k] = p[0] + i; mark(p[0] + i - 1, USED); }
		add(n);
	}
	for (int i = 0; i < count; i++) all[i]->parent = all[i]->gone ? 0 : (u32)all[i]->place < (u32)count ? all[all[i]->place] : &root;
	drop(b, h[2]); *was = h[1];
	return 1;
}

static void forget(Node *one) {
	if (one->users) return;
	cut(one, 0); used -= weight(one->size); next = 0;
	int k = 0;
	for (int i = 0; i < count; i++) if (all[i] != one) { all[k++] = all[i]; if (all[i]->number > next) next = all[i]->number; }
	count = k; drop(one->name, one->length); drop(one, sizeof(Node));
}

static void reset(void) {
	begun = busy = 0; version = 0; end = 0; count = next = 0; all = 0; map = 0; blocks = first = 0; used = 0;
	__builtin_memset(freed, 0, sizeof freed);
}

static int start(void) {
	if (busy) reset();
	if (begun) return 0;
	most = limit(0); openRoom = 8; files = take(8 * sizeof(Open));
	for (int i = 0; i < 3; i++) files[i] = (Open){ .is = 1, .stream = 1, .reads = i == 0, .writes = i > 0 };
	if (limit(2)) {
		load(1, &version); load(2, &version);
		root.folder = 1; root.read = root.written = now();
		files[3] = (Open){ .is = 1, .node = &root };
		for (int i = count; i-- > 0; ) if (all[i]->gone) forget(all[i]);
	}
	begun = 1;
	return 0;
}

// ---- one step on the disk, all of it or nothing: a file or folder gets this place, and what goes is deleted

static int step_(Node *one, Node *parent, u8 *name, u32 length, Node *gone, int isNew) {
	Node *was = 0, *from = 0; u8 *old = 0; u32 oldLength = 0;
	if (isNew) add(one);
	if (one) { was = one->parent; old = one->name; oldLength = one->length; one->parent = parent; one->name = take(length); __builtin_memcpy(one->name, name, length); one->length = length; }
	if (gone) { from = gone->parent; gone->parent = 0; gone->gone = 1; if (!gone->users) for (u32 i = 0; i < gone->count; i++) if (gone->blocks[i]) mark(gone->blocks[i] - 1, LATER); }
	int r = save();
	if (r < 0) {
		if (one) { drop(one->name, length); one->parent = was; one->name = old; one->length = oldLength; }
		if (isNew) { count--; used -= weight(one->size); next = 0; for (int i = 0; i < count; i++) if (all[i]->number > next) next = all[i]->number; }
		if (gone) { gone->parent = from; gone->gone = 0; for (u32 i = 0; i < gone->count; i++) if (gone->blocks[i]) mark(gone->blocks[i] - 1, USED); }
		return r;
	}
	if (one) drop(old, oldLength);
	if (gone && !gone->users) { gone->count = 0; forget(gone); }
	return 0;
}
static int step(Node *one, Node *parent, u8 *name, u32 length, Node *gone, int isNew) { busy = 1; int r = step_(one, parent, name, length, gone, isNew); busy = 0; return r; }
static Node *node(int folder) { Node *n = take(sizeof(Node)); n->folder = folder; n->number = next + 1; n->read = n->written = now(); return n; }

// ---- content

static int transfer(Node *n, i64 from, u32 at, u32 length, int write, int theirs) {
	u32 done = 0;
	while (done < length) {
		u32 i = (from + done) / BLOCK, in = (from + done) % BLOCK, part = BLOCK - in;
		if (part > length - done) part = length - done;
		u32 b = n->blocks[i], new = 0;
		if (!b && !write) {
			if (theirs) d_copy((void *)(at + done), zeros, part, 1); else __builtin_memset((void *)(at + done), 0, part);
			done += part; continue;
		}
		if (!b) {
			b = new = block() + 1;
			// The rest of a new block has what a file before left there.
			int r = in ? d_write(0, (i64)(b - 1) * BLOCK, zeros, in, 0) : 0;
			if (r >= 0 && in + part < BLOCK) r = d_write(0, (i64)(b - 1) * BLOCK + in + part, zeros, BLOCK - in - part, 0);
			if (r < 0) { mark(b - 1, FREE); return r; }
			n->blocks[i] = b;
		}
		// A row of blocks at once.
		u32 begin = i;
		while (part < length - done) {
			u32 rest = length - done - part, k = i + 1;
			if (n->blocks[k]) { if (n->blocks[k] != b + (k - begin)) break; }
			else if (!write || rest < BLOCK || b - 1 + (k - begin) < blocks && map[b - 1 + (k - begin)]) break;
			else { mark(b - 1 + (k - begin), USED); n->blocks[k] = b + (k - begin); }
			part += rest < BLOCK ? rest : BLOCK; i = k;
		}
		i64 place = (i64)(b - 1) * BLOCK + in;
		int r = write ? d_write(0, place, (void *)(at + done), part, theirs) : d_read(0, place, (void *)(at + done), part, theirs);
		if (r < 0) return r;
		done += part;
	}
	return done;
}

static int putBytes_(Node *n, i64 from, u32 at, u32 length, int theirs) {
	i64 to = from + length > n->size ? from + length : n->size;
	u32 c = (to + BLOCK - 1) / BLOCK;
	if (c > n->count) { n->blocks = more(n->blocks, n->count * 4, c * 4); for (u32 i = n->count; i < c; i++) n->blocks[i] = 0; }
	u32 had = n->count; n->count = c;
	int r = transfer(n, from, at, length, 1, theirs);
	if (r < 0) { cut(n, had); sized(n, n->size); return r; }
	sized(n, to);
	return r;
}
static int putBytes(Node *n, i64 from, u32 at, u32 length, int theirs) { busy = 1; int r = putBytes_(n, from, at, length, theirs); busy = 0; return r; }

static void resize_(Node *n, i64 size) {
	u32 c = (size + BLOCK - 1) / BLOCK;
	if (size < n->size) {
		cut(n, c);
		// So that a later size does not show them again.
		if (size % BLOCK && n->blocks[c - 1]) d_write(0, (i64)(n->blocks[c - 1] - 1) * BLOCK + size % BLOCK, zeros, BLOCK - size % BLOCK, 0);
	} else if (c > n->count) { n->blocks = more(n->blocks, n->count * 4, c * 4); for (u32 i = n->count; i < c; i++) n->blocks[i] = 0; n->count = c; }
	sized(n, size);
}
static void resize(Node *n, i64 size) { busy = 1; resize_(n, size); busy = 0; }

static int shut_(Node *n) {
	if (--n->users) return 0;
	if (n->gone) { forget(n); return save(); }
	if (!n->changed) return 0;
	i64 r = d_size(0, -2);
	if (r >= 0) r = save();
	if (r >= 0) n->changed = 0;
	return r < 0 ? r : 0;
}
static int shut(Node *n) { busy = 1; int r = shut_(n); busy = 0; return r; }

// ---- names

typedef struct { Node *parent, *node; u8 *name; u32 length; int folder; } Path;
static u8 texts[2][4096];

// Whether bytes are UTF-8, and no surrogates and nothing too long in it.
static int isText(const u8 *s, u32 n) {
	for (u32 i = 0; i < n; ) {
		u32 c = s[i++], k = c < 0x80 ? 0 : c >= 0xC2 && c < 0xE0 ? 1 : (c & 0xF0) == 0xE0 ? 2 : c >= 0xF0 && c < 0xF5 ? 3 : 9;
		if (k == 9 || i + k > n) return 0;
		if (k > 1 && (c == 0xE0 && s[i] < 0xA0 || c == 0xED && s[i] > 0x9F || c == 0xF0 && s[i] < 0x90 || c == 0xF4 && s[i] > 0x8F)) return 0;
		while (k--) if ((s[i++] & 0xC0) != 0x80) return 0;
	}
	return 1;
}

static int resolve(Node *from, u8 *s, u32 n, Path *p) {
	*p = (Path){ .parent = from };
	if (!n || from->gone) return NOENT;
	if (s[0] == '/') return NOTCAPABLE;
	for (u32 i = 0; i < n; i++) if (!s[i]) return INVAL;
	for (u32 at = 0; at <= n; ) {
		u32 to = at, letters = 0;
		while (to < n && s[to] != '/') { if ((s[to] & 0xC0) != 0x80) letters += s[to] >= 0xF0 ? 2 : 1; to++; }
		u8 *part = s + at; u32 length = to - at; at = to + 1;
		int up = length == 2 && part[0] == '.' && part[1] == '.', here = !length || length == 1 && part[0] == '.';
		p->folder = up || here;
		if (here) continue;
		if (letters > 255) return NAMETOOLONG;
		if (p->name) {
			Node *in = find(p->parent, p->name, p->length);
			if (!in) return NOENT;
			if (!in->folder) return NOTDIR;
			p->parent = in; p->name = 0;
		}
		if (!up) { p->name = part; p->length = length; }
		else if (p->parent == from) return NOTCAPABLE;
		else p->parent = p->parent->parent;
	}
	p->node = p->name ? find(p->parent, p->name, p->length) : p->parent;
	return 0;
}
static Open *one(int i) { start(); return (u32)i < (u32)openRoom && files[i].is ? files + i : 0; }
static int path(int folder, const void *at, u32 length, Path *p, int which) {
	Open *o = one(folder);
	if (!o) return BADF;
	if (!o->node || !o->node->folder) return NOTDIR;
	if (length > 4096) return NAMETOOLONG;
	d_copy(texts[which], at, length, 0);
	return isText(texts[which], length) ? resolve(o->node, texts[which], length, p) : ILSEQ;
}
static int named(int folder, const void *at, u32 length, Node **n) {
	*n = 0;
	if (length == (u32)-1) { Open *o = one(folder); if (!o) return BADF; *n = o->node; return 0; }
	Path p; int e = path(folder, at, length, &p, 0);
	*n = p.node;
	return e ? e : !p.node ? NOENT : p.folder && !p.node->folder ? NOTDIR : 0;
}

// ---- the functions of Services.cs

GIVES(kind) int kind(int file) { Open *o = one(file); return !o ? -BADF : (o->stream ? 2 : o->node->folder ? 3 : 4) + (o->reads ? READS : 0) + (o->writes ? WRITES : 0); }

GIVES(open) int open_(int folder, const void *at, u32 length, int how) {
	Path p; int e = path(folder, at, length, &p, 0), i = 4;
	if (e) return -e;
	while (i < openRoom && files[i].is) i++;
	if (i >= limit(1)) return -MFILE;
	Node *n = p.node;
	if (n && (how & (CREATE | NEW)) == (CREATE | NEW)) return -EXIST;
	if (!n && !(how & CREATE)) return -NOENT;
	if ((p.folder || how & FOLDER) && (!n || !n->folder)) return n ? -NOTDIR : how & FOLDER ? -INVAL : -NOENT;
	int only = limit(3);
	if (n && n->folder) { if (how & (WRITES | EMPTY | CREATE)) return -ISDIR; how = 0; }
	else {
		if (only && (!n || how & (WRITES | EMPTY))) return -ROFS;
		if ((how & (WRITES | EMPTY)) == EMPTY) return -INVAL;
		if (!n) {
			if (!fits(0, 0)) return -NOSPC;
			n = node(0);
			int r = step(n, p.parent, p.name, p.length, 0, 1);
			if (r < 0) { drop(n, sizeof(Node)); return r; }
		}
		n->users++;
		if (how & EMPTY && n->size > 0) resize(n, 0);
	}
	if (i == openRoom) { files = more(files, openRoom * sizeof(Open), 2 * openRoom * sizeof(Open)); for (int k = openRoom; k < 2 * openRoom; k++) files[k] = (Open){ 0 }; openRoom *= 2; }
	files[i] = (Open){ .is = 1, .node = n, .reads = !!(how & READS), .writes = !!(how & WRITES) };
	return i;
}

GIVES(close) int close_(int file, int as) {
	Open *o = one(file);
	if (!o || as != -1 && !one(as)) return -BADF;
	if (as == file) return 0;
	Open goes = as == -1 ? *o : files[as];
	if (as != -1) files[as] = *o;
	files[file] = (Open){ 0 };
	drop(goes.names, goes.listed * sizeof(Node *));
	return goes.node && !goes.node->folder ? shut(goes.node) : 0;
}

GIVES(note) i64 note(int file, i64 new) { Open *o = one(file); if (!o) return -BADF; i64 was = o->note; if (new >= 0) o->note = new; return was; }

GIVES(move) int move(int file, u32 at, u32 length, int write, i64 offset) {
	Open *o = one(file);
	if (!o) return -BADF;
	if (o->node && o->node->folder) return -ISDIR;
	if (!(write ? o->writes : o->reads)) return -BADF;
	if (o->stream) return offset >= 0 ? -SPIPE : (int)door(write ? STREAM_WRITE : STREAM_READ, file, 0, (void *)at, length, 1);
	if (offset < -2 || offset > FARTHEST) return -INVAL;
	i64 from = offset == -1 ? o->place : offset == -2 ? o->node->size : offset;
	int n = length;
	if (write) {
		if (n) { if (!fits(o->node, from + length)) return -NOSPC; n = putBytes(o->node, from, at, length, 1); }
	} else {
		i64 left = o->node->size - from;
		n = left <= 0 ? 0 : left < length ? left : length;
		if (n) n = transfer(o->node, from, at, n, 0, 1);
	}
	if (n < 0) return n;
	if (offset < 0) o->place = from + n;
	return n;
}

GIVES(seek) i64 seek(int file, i64 offset, int from) {
	Open *o = one(file);
	if (!o || !o->node || o->node->folder) return o && o->stream ? -SPIPE : -BADF;
	if ((u32)from > 2 || offset > FARTHEST) return -INVAL;
	i64 to = offset + (from == 0 ? 0 : from == 1 ? o->place : o->node->size);
	return to < 0 || to > FARTHEST ? -INVAL : (o->place = to);
}

GIVES(size) i64 size(int file, i64 new) {
	Open *o = one(file);
	if (!o || !o->node || o->node->folder) return -BADF;
	Node *n = o->node;
	if (new == -2 && !limit(3)) { i64 r = d_size(0, -2); if (r >= 0 && n->changed && !n->gone) { busy = 1; r = save(); busy = 0; if (r >= 0) n->changed = 0; } if (r < 0) return r; }
	if (new < 0) return n->size;
	if (!o->writes) return -INVAL;
	if (new > FARTHEST || !fits(n, new)) return -NOSPC;
	resize(n, new);
	return new;
}

GIVES(change) int change(int what, int folder, const void *at, u32 length, int folder2, const void *at2, u32 length2) {
	Path p, q; int e = path(folder, at, length, &p, 0);
	if (e) return -e;
	if (limit(3)) return -ROFS;
	if ((u32)what > 3 || !p.name) return -INVAL;
	Node *n = p.node, *gone = 0;
	if (what == 1) {
		if (n) return -EXIST;
		if (!fits(0, 0)) return -NOSPC;
		n = node(1);
		int r = step(n, p.parent, p.name, p.length, 0, 1);
		if (r < 0) drop(n, sizeof(Node));
		return r;
	}
	if (!n) return -NOENT;
	if (what == 0 && n->folder) return -ISDIR;
	if (!n->folder && (p.folder || what == 2)) return -NOTDIR;
	if (what < 3) { gone = n; n = 0; }
	else {
		e = path(folder2, at2, length2, &q, 1);
		if (e) return -e;
		if (q.folder && !n->folder) return -NOTDIR;
		gone = q.node;
		if (gone == n) return 0;
		if (!q.name) return -INVAL;
		for (Node *up = q.parent; up; up = up->parent) if (up == n) return -INVAL;
		if (gone && gone->folder != n->folder) return n->folder ? -NOTDIR : -ISDIR;
		if (gone && gone->folder && hasSome(gone)) return -NOTEMPTY;
	}
	if (what == 2 && hasSome(gone)) return -NOTEMPTY;
	return step(n, q.parent, q.name, q.length, gone, 0);
}

static int give(const void *b, u32 length, u32 to, u32 room) { d_copy((void *)to, b, room < length ? room : length, 1); return length; }

GIVES(entry) int entry(int folder, int i, u32 to, u32 room) {
	Open *o = one(folder);
	if (!o) return -BADF;
	if (!o->node || !o->node->folder) return -NOTDIR;
	if (!o->names || !i) {
		drop(o->names, o->listed * sizeof(Node *)); int k = 0;
		for (int n = 0; n < count; n++) k += all[n]->parent == o->node;
		o->names = take((o->listed = k) * sizeof(Node *)); k = 0;
		for (int n = 0; n < count; n++) if (all[n]->parent == o->node) o->names[k++] = all[n];
	}
	if (i < 0 || i - 2 >= o->listed) return -1;
	Node *n = i == 0 ? o->node : i == 1 ? o->node->parent ? o->node->parent : o->node : o->names[i - 2];
	u32 length = i < 2 ? i + 1 : n->length;
	static u8 b[24 + 4096];
	*(i64 *)b = i + 1; *(i64 *)(b + 8) = n->number + 1; *(u32 *)(b + 16) = length; *(u32 *)(b + 20) = n->folder ? 3 : 4;
	__builtin_memcpy(b + 24, i < 2 ? (const u8 *)".." : n->name, length);
	return give(b, 24 + length, to, room);
}

GIVES(info) int info(int folder, const void *at, u32 length, u32 to) {
	Node *n; int e = named(folder, at, length, &n);
	if (e) return -e;
	i64 b[8] = { 1, n ? n->number + 1 : 0, !n ? 2 : n->folder ? 3 : 4, 1, n ? n->size : 0, n ? n->read : 0, n ? n->written : 0, n ? n->written : 0 };
	give(b, 64, to, 64);
	return 0;
}

GIVES(times) int times(int folder, const void *at, u32 length, i64 read, i64 written) {
	Node *n; int e = named(folder, at, length, &n);
	if (e || !n) return -(e ? e : BADF);
	if (limit(3)) return -ROFS;
	i64 r = n->read, w = n->written;
	if (read >= 0) n->read = read;
	if (written >= 0) n->written = written;
	busy = 1; e = save(); busy = 0;
	if (e < 0) { n->read = r; n->written = w; }
	return e;
}

// ---- texts, time, random bytes. C# gives a text as it has it, two bytes a letter

// UTF-8 of n letters, for whoever drops 3 * n + 1 bytes.
static u8 *narrow(const u16 *s, int n, u32 *length) {
	u8 *b = take(3 * n + 1), *p = b;
	for (int k = 0; k < n; k++) {
		u32 c = s[k];
		if (c >= 0xD800 && c < 0xDC00 && k + 1 < n && s[k + 1] >> 10 == 0x37) c = 0x10000 + ((c & 0x3FF) << 10) + (s[++k] & 0x3FF);
		else if (c >> 11 == 0x1B) c = 0xFFFD;
		if (c < 0x80) *p++ = c;
		else {
			if (c < 0x800) *p++ = 0xC0 | c >> 6;
			else { if (c < 0x10000) *p++ = 0xE0 | c >> 12; else { *p++ = 0xF0 | c >> 18; *p++ = 0x80 | (c >> 12 & 63); } *p++ = 0x80 | (c >> 6 & 63); }
			*p++ = 0x80 | (c & 63);
		}
	}
	*length = p - b;
	return b;
}
GIVES(text) int text(int which, int i, u32 to, u32 room) {
	int n = door(TEXT, which, i, 0, 0, 0);
	if (n < 0) return n;
	u16 *s = take(2 * n + 2); u32 length;
	door(TEXT, which, i, s, 2 * n, 0);
	u8 *b = narrow(s, n, &length);
	if (room) d_copy((void *)to, b, room < length ? room : length, 1);
	drop(s, 2 * n + 2); drop(b, 3 * n + 1);
	return length;
}
GIVES(time) i64 time_(int clock) { return door(TIME, clock, 0, 0, 0, 0); }
GIVES(random) void random_(void *to, u32 length) { door(RANDOM, 0, 0, to, length, 1); }
__attribute__((import_module("app"), import_name("sleep"))) extern void app_sleep(i64 nanoseconds);
GIVES(sleep) void sleep_(i64 n) { app_sleep(n); }
GIVES(exit) void exit_(int code) { door(EXIT, code, 0, 0, 0, 0); }

// ---- for the game, with places in this memory

GIVES(room) void *room(u32 length) { return take(length); }
GIVES(free) void free_(void *p, u32 length) { drop(p, length); }

// Closes all files. The next call begins anew.
GIVES(end) int end_(void) {
	int e = 0;
	if (!begun) return 0;
	for (int i = 3; i < openRoom; i++) if (files[i].is) { int r = close_(i, -1); if (r < 0) e = r; }
	reset();
	return e;
}

// The path of file i, below the text that is given back with its length in front, or 0 behind the last one.
GIVES(name) void *name(int i) {
	start();
	for (int k = 0; k < count; k++) {
		if (all[k]->folder || all[k]->gone || i--) continue;
		u32 length = 0; for (Node *n = all[k]; n && n != &root; n = n->parent) length += n->length + 1;
		u8 *b = take(4 + length), *p = b + 3 + length; *(u32 *)b = length - 1;
		for (Node *n = all[k]; n && n != &root; n = n->parent) { p -= n->length; __builtin_memcpy(p, n->name, n->length); if (p > b + 4) *--p = '/'; }
		return b;
	}
	return 0;
}

// The size of a file, or -1. to: a place for its bytes, or 0.
static i64 getOf(u8 *path, u32 length, u32 to) {
	Path p; start();
	if (!limit(2) || resolve(&root, path, length, &p) || !p.node || p.node->folder) return -1;
	if (to) { int r = transfer(p.node, 0, to, p.node->size, 0, 0); if (r < 0) return r; }
	return p.node->size;
}
GIVES(get) i64 get_(const u16 *letters, u32 n, u32 to) { u32 length; u8 *path = narrow(letters, n, &length); i64 r = getOf(path, length, to); drop(path, 3 * n + 1); return r; }

// Puts a file in the place of the old one in one step, with the folders before it. 1: a name that cannot be. The limits do not count.
static int putOf(u8 *path, u32 length, u32 from, u32 size) {
	start();
	Node *at = &root, *n;
	for (u32 i = 0; i <= length; ) {
		u32 to = i; while (to < length && path[to] != '/') { if (!path[to]) return 1; to++; }
		u32 k = to - i;
		if (!k || k == 1 && path[i] == '.' || k == 2 && path[i] == '.' && path[i + 1] == '.') return 1;
		n = find(at, path + i, k);
		if (n && n->folder != to < length) return 2;
		if (to == length) {
			Node *new = node(0);
			int r = size ? putBytes(new, 0, from, size, 0) : 0;
			// step counts it whole.
			used -= weight(new->size) - weight(0);
			if (r >= 0) { i64 f = d_size(0, -2); r = f < 0 ? f : 0; }
			new->changed = 0;
			if (r >= 0) r = step(new, at, path + i, k, n, 1);
			if (r < 0) { cut(new, 0); drop(new, sizeof(Node)); }
			return r < 0 ? r : 0;
		}
		if (!n) { n = node(1); int r = step(n, at, path + i, k, 0, 1); if (r < 0) { drop(n, sizeof(Node)); return r; } }
		at = n; i = to + 1;
	}
	return 1;
}
GIVES(put) int put_(const u16 *letters, u32 n, u32 from, u32 size) { u32 length; u8 *path = narrow(letters, n, &length); int r = putOf(path, length, from, size); drop(path, 3 * n + 1); return r; }
