// What both plugins for components need: the functions of the class Services, memory, errors and the times of files.
#include <stdint.h>
#include <stddef.h>
typedef uint8_t u8; typedef uint16_t u16; typedef uint32_t u32; typedef int64_t i64; typedef uint64_t u64;

// The functions of the module "app" as an interface of components: services.wit. A list there is a place and a length here.
#define APP(name) __attribute__((import_module("app:services/raw"), import_name(#name))) extern
APP(text) int text(int which, int i, void *to, int room);
APP(time) i64 time(int clock);
APP(random) void random_(void *to, u32 length);
APP(exit) void exit_(int code);
APP(kind) int kind(int file);
APP(open) int open_(int folder, const void *path, u32 length, int how);
APP(close) int close_(int file, int as);
APP(move) int move(int file, const void *at, u32 length, int write, i64 offset);
APP(size) i64 size(int file, i64 new);
APP(change) int change(int what, int folder, const void *path, u32 length, int folder2, const void *path2, u32 length2);
APP(entry) int entry(int folder, u32 i, void *to, u32 room);
APP(info) int info(int folder, const void *path, u32 length, void *to);
APP(times) int times(int folder, const void *path, u32 length, i64 read, i64 written);

#define IMPORT(module, name) __attribute__((import_module(module), import_name(name))) extern
#define EXPORT(module, name) __attribute__((export_name(module "#" name)))

enum { CREATE = 1, DIRECTORY = 2, EXCLUSIVE = 4, TRUNCATE = 8, READS = 16, WRITES = 32 };
enum { STREAM = 2, FOLDER = 3, FILE_ = 4 };

// ---- memory. What a call takes and gives stands behind the data and goes when the next call begins. It is there after a call only as long as somebody reads the result.

extern u8 __heap_base;
static u8 *first, *top, *limit;

// The rest of the memory at the start is for what calls take. Before anything asks for more pages, or those would count for it too.
static void firstRoom(void) { if (!first) { first = top = &__heap_base; limit = (u8 *)(__builtin_wasm_memory_size(0) << 16); } }

// More pages. Where they begin.
static u8 *grow(u32 pages) {
	firstRoom();
	size_t was = __builtin_wasm_memory_grow(0, pages);
	if (was == (size_t)-1) __builtin_trap();
	return (u8 *)(was << 16);
}

static void *take(u32 bytes, u32 align) {
	if (bytes > 1 << 30) __builtin_trap();
	firstRoom();
	u32 room = (bytes + 0xFFFF + align) >> 16;
	if ((uintptr_t)top + align + bytes > (uintptr_t)limit) {
		// What was given out stays where it is. Next time all of it finds room here.
		u32 least = (u32)(limit - first) >> 16;
		if (room < least) room = least;
		u8 *more = grow(room);
		if (more != limit) first = top = more;
		limit = more + (room << 16);
	}
	u8 *at = (u8 *)(((uintptr_t)top + align - 1) & -align);
	top = at + bytes;
	return at;
}

// Whether the last call is over: then its memory is free.
static int over;
__attribute__((export_name("cabi_realloc"))) void *cabi_realloc(void *old, u32 had, u32 align, u32 bytes) {
	if (over) { top = first; over = 0; }
	void *r = take(bytes, align);
	if (old) __builtin_memcpy(r, old, had < bytes ? had : bytes);
	return r;
}
static void *give(u32 bytes, u32 align) { over = 1; return take(bytes, align); }

// ---- small things that live longer. Free ones are a list.

typedef struct Node { struct Node *next; int kind, file, refs, flags, code; i64 at; } Node;
static Node nodes[1024], *freeNodes;
static int madeNodes;

static Node *make(void) {
	Node *n = freeNodes;
	if (n) freeNodes = n->next;
	else if (madeNodes < 1024) n = &nodes[madeNodes++];
	else __builtin_trap();
	*n = (Node){0};
	return n;
}

static void drop(Node *n) { n->next = freeNodes; freeNodes = n; }

// An open file. Streams keep it open too.
static Node *keep(Node *file) { file->refs++; return file; }
// A request of http2.c stands where a file does, for its streams.
enum { EXCHANGE = 1 };
// What reading a body says when nothing of it has come yet. No file says it.
enum { NONE = -100 };
#ifdef HTTP2
static void endExchange(Node *n);
#else
#define endExchange(n) __builtin_trap()
#endif
static void letGo(Node *file) { if (--file->refs == 0) { if (file->kind) { endExchange(file); return; } if (file->file > 3) close_(file->file, -1); drop(file); } }

// The root. The descriptor of each program for it is one node.
static Node *root(void) { Node *n = make(); n->file = 3; n->refs = 1; n->flags = 1 | 32; return n; }

// ---- errors. Services has the numbers of WASI preview 1, components a list of names. OLD: whether this is 0.2, whose lists have one name more at the start.
static int named(int e) {
	int r;
	switch (e) {
	case 2: return 0;
	case 8: r = 2; break;
	case 20: r = 6; break;
	case 25: r = 8; break;
	case 28: r = 11; break;
	case 31: r = 13; break;
	case 33: r = 21; break;
	case 37: r = 17; break;
	case 44: r = 19; break;
	case 51: r = 22; break;
	case 54: r = 23; break;
	case 55: r = 24; break;
	case 58: r = 26; break;
	case 69: r = 32; break;
	case 70: r = 33; break;
	case 76: r = 30; break;
	default: r = 12; break;
	}
	return r + OLD;
}
enum { INVALID = 28, UNSUPPORTED = 58, BAD = 8, NOT_FOLDER = 54 };

// ---- files

static int openAt(Node *folder, const u8 *path, u32 length, u32 how, u32 flags, Node **file) {
	// A program that says nothing wants to read, and one that makes a file wants to write.
	if ((flags & 3) == 0) flags |= 1;
	if (how & CREATE) flags |= 2;
	int r = open_(folder->file, path, length, (how & 15) | (flags & 1 ? READS : 0) | (flags & 2 ? WRITES : 0));
	if (r < 0) return -r;
	if ((kind(r) & 7) == FOLDER) {
		if (flags & 2) { close_(r, -1); return 31; }
		flags &= 1 | (folder->flags & 32);
	}
	Node *n = *file = make();
	n->file = r; n->refs = 1; n->flags = flags;
	return 0;
}

static int isFile(Node *n) { int k = kind(n->file) & 7; return k == FILE_ ? 0 : k == FOLDER ? 31 : BAD; }

// The time of a new timestamp: as it is, now, or this one.
static i64 newTime(u32 how, i64 seconds, u32 nanoseconds) { return how == 0 ? -1 : how == 1 ? time(0) : seconds * 1000000000 + nanoseconds; }

// There are no links. Who asks where one leads gets the answer for a file that is none.
static int noLink(Node *folder, const u8 *path, u32 length) {
	int r = open_(folder->file, path, length, READS);
	if (r < 0) return -r;
	close_(r, -1);
	return INVALID;
}

// A number for what a file is, and one for its state.
static int hash(Node *folder, const u8 *path, u32 length, u64 *to) {
	u64 b[8];
	int e = info(folder->file, path, length, b);
	if (e < 0) return -e;
	u64 h = b[1] * 0x9E3779B97F4A7C15;
	to[0] = h ^ h >> 32; to[1] = (h ^ b[4]) * 0xC2B2AE3D27D4EB4F ^ b[6];
	return 0;
}
