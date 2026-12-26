// The exports that WASI 0.2 and 0.3 have in common. The names of the exports and the places of the results are those of the canonical ABI.
#include "app.h"

// ROOT: the name of the only folder. V: the version. VOID: where the error of a function without a result stands, and a result of one byte. REST: where the information about a file goes on behind its type. CWD: the function for the folder at the start.
#ifndef ROOT
#define ROOT "/"
#endif
#if OLD
#define V "@0.2.12"
#define VOID 1
#define REST 16
#define CWD "initial-cwd"
#else
#define V "@0.3.3"
#define VOID 4
#define REST 24
#define CWD "get-initial-cwd"
#endif
#define TYPES "wasi:filesystem/types" V
IMPORT("[export]" TYPES, "[resource-new]descriptor") int newDescriptor(Node *n);

// Where results stand that do not fit into one register. R(4) is the word at byte 4.
static u64 result[16];
#define R(at) (*(u32 *)((u8 *)result + (at)))
#define R8(at) (*((u8 *)result + (at)))
#define R64(at) (result[(at) / 8])

// A result without a value, or an error of a file. at: where the error stands, behind the largest value that could be there.
static void *said(int e, int at) { over = 1; R8(0) = e != 0; if (e) R8(at) = named(e); return result; }

// ---- arguments, time, random bytes

static void list(int which, int pairs) {
	int n = 0, length;
	while (text(which, n, 0, 0) >= 0) n++;
	u32 *all = give(n * (pairs ? 16 : 8), 4);
	for (int i = 0; i < n; i++) {
		length = text(which, i, 0, 0);
		u8 *to = give(length, 1);
		text(which, i, to, length);
		if (!pairs) { all[2 * i] = (u32)to; all[2 * i + 1] = length; continue; }
		int name = 0;
		while (name < length && to[name] != '=') name++;
		int value = name < length ? name + 1 : name;
		all[4 * i] = (u32)to; all[4 * i + 1] = name; all[4 * i + 2] = (u32)to + value; all[4 * i + 3] = length - value;
	}
	R(0) = (u32)all; R(4) = n;
}
EXPORT("wasi:cli/environment" V, "get-arguments") void *getArguments(void) { list(0, 0); return result; }
EXPORT("wasi:cli/environment" V, "get-environment") void *getEnvironment(void) { list(1, 1); return result; }
EXPORT("wasi:cli/environment" V, CWD) void *cwd(void) { R8(0) = 0; return result; }

// It stays the same while the program runs.
static void *hashSeed(void) {
	static u64 seed[2];
	if (!seed[0]) random_(seed, 16);
	return seed;
}

EXPORT("wasi:cli/exit" V, "exit") void leave(int failed) { exit_(failed); }
EXPORT("wasi:cli/exit" V, "exit-with-code") void leaveWith(int code) { exit_(code); }

static void *now(void) { u64 t = time(0); R64(0) = t / 1000000000; R(8) = t % 1000000000; return result; }
EXPORT("wasi:clocks/monotonic-clock" V, "now") i64 mark(void) { return time(1); }

static void *bytes(u64 length) {
	if (length > 1 << 28) __builtin_trap();
	void *to = give(length, 1);
	random_(to, length);
	R(0) = (u32)to; R(4) = length;
	return result;
}
static u64 number(void) { u64 r; random_(&r, 8); return r; }
EXPORT("wasi:random/random" V, "get-random-bytes") void *randomBytes(u64 length) { return bytes(length); }
EXPORT("wasi:random/random" V, "get-random-u64") u64 randomNumber(void) { return number(); }
EXPORT("wasi:random/insecure" V, "get-insecure-random-bytes") void *insecureBytes(u64 length) { return bytes(length); }
EXPORT("wasi:random/insecure" V, "get-insecure-random-u64") u64 insecureNumber(void) { return number(); }

// ---- no terminals

#define NONE(module, name, f) EXPORT(module, name) void *f(void) { R8(0) = 0; return result; }
NONE("wasi:cli/terminal-stdin" V, "get-terminal-stdin", noStdin)
NONE("wasi:cli/terminal-stdout" V, "get-terminal-stdout", noStdout)
NONE("wasi:cli/terminal-stderr" V, "get-terminal-stderr", noStderr)

// ---- files

EXPORT("wasi:filesystem/preopens" V, "get-directories") void *directories(void) {
	u32 *one = give(12, 4);
	R(0) = (u32)one; R(4) = (kind(3) & 7) == FOLDER;
	if (R(4)) { one[0] = newDescriptor(root()); one[1] = (u32) ROOT; one[2] = sizeof ROOT - 1; }
	return result;
}
// By what kind gives: a stream, a folder, a file.
static const u8 typeNames[] = {0, 0, 1, 2, 5};
#define METHOD(name) EXPORT(TYPES, "[method]descriptor." name)
EXPORT(TYPES, "[dtor]descriptor") void dropDescriptor(Node *n) { letGo(n); }

// A descriptor or a stream, or why there is none.
static void *opened(int e, int handle) { if (e) return said(e, 4); over = 1; R8(0) = 0; R(4) = handle; return result; }

METHOD("open-at") void *openFile(Node *folder, u32 follow, u8 *path, u32 length, u32 how, u32 flags) {
	Node *n = 0;
	int e = openAt(folder, path, length, how, flags, &n);
	return opened(e, e ? 0 : newDescriptor(n));
}
METHOD("advise") void *advise(Node *n, u64 at, u64 length, u32 advice) { return said((i64)at < 0 || (i64)length < 0 ? INVALID : isFile(n) ? BAD : 0, VOID); }
static int synced(Node *n) { i64 r = (kind(n->file) & 7) == FILE_ ? size(n->file, -2) : 0; return r < 0 ? -r : 0; }
METHOD("sync") void *sync(Node *n) { return said(synced(n), VOID); }
METHOD("sync-data") void *syncData(Node *n) { return said(synced(n), VOID); }
METHOD("get-flags") void *getFlags(Node *n) { R8(0) = 0; R8(VOID) = n->flags; return result; }
METHOD("get-type") void *getType(Node *n) { int k = kind(n->file); if (k < 0) return said(-k, VOID); R8(0) = 0; R8(VOID) = typeNames[k & 7] + OLD; return result; }
METHOD("set-size") void *setSize(Node *n, i64 to) { i64 r = to < 0 ? -INVALID : size(n->file, to); return said(r < 0 ? -r : 0, VOID); }
METHOD("set-times") void *setTimes(Node *n, u32 a, u64 aSeconds, u32 aRest, u32 b, u64 bSeconds, u32 bRest) { return said(-times(n->file, 0, -1, newTime(a, aSeconds, aRest), newTime(b, bSeconds, bRest)), VOID); }
METHOD("set-times-at") void *setTimesAt(Node *n, u32 follow, u8 *path, u32 length, u32 a, u64 aSeconds, u32 aRest, u32 b, u64 bSeconds, u32 bRest) {
	return said(-times(n->file, path, length, newTime(a, aSeconds, aRest), newTime(b, bSeconds, bRest)), VOID);
}
static void *stat(Node *n, u8 *path, u32 length) {
	u64 b[8];
	int e = info(n->file, path, length, b);
	if (e < 0) return said(-e, 8);
	over = 1;
	R8(0) = 0; R8(8) = typeNames[*(u8 *)&b[2]] + OLD; R64(REST) = b[3]; R64(REST + 8) = b[4];
	for (int i = 0; i < 3; i++) { u32 at = REST + 16 + 24 * i; R8(at) = 1; R64(at + 8) = b[5 + i] / 1000000000; R(at + 16) = b[5 + i] % 1000000000; }
	return result;
}
METHOD("stat") void *statOpen(Node *n) { return stat(n, 0, -1); }
METHOD("stat-at") void *statAt(Node *n, u32 follow, u8 *path, u32 length) { return stat(n, path, length); }
// The folder itself, which is . or one like it, is there already and no file. Services says only that this is no name.
static int orItself(int e, const u8 *path, u32 length, int itself) { return e == INVALID && path[length - 1] == '.' ? itself : e; }
METHOD("create-directory-at") void *makeFolder(Node *n, u8 *path, u32 length) { return said(orItself(-change(1, n->file, path, length, 0, 0, 0), path, length, 20), VOID); }
METHOD("remove-directory-at") void *removeFolder(Node *n, u8 *path, u32 length) { return said(-change(2, n->file, path, length, 0, 0, 0), VOID); }
METHOD("unlink-file-at") void *removeFile(Node *n, u8 *path, u32 length) { return said(orItself(-change(0, n->file, path, length, 0, 0, 0), path, length, 31), VOID); }
METHOD("rename-at") void *renameAt(Node *n, u8 *path, u32 length, Node *to, u8 *path2, u32 length2) { return said(-change(3, n->file, path, length, to->file, path2, length2), VOID); }
METHOD("link-at") void *linkAt(Node *n, u32 follow, u8 *path, u32 length, Node *to, u8 *path2, u32 length2) { return said(UNSUPPORTED, VOID); }
METHOD("symlink-at") void *symlinkAt(Node *n, u8 *path, u32 length, u8 *path2, u32 length2) { return said(UNSUPPORTED, VOID); }
METHOD("readlink-at") void *readlinkAt(Node *n, u8 *path, u32 length) { return said(noLink(n, path, length), 4); }
METHOD("is-same-object") int isSame(Node *a, Node *b) { u64 x[8], y[8]; return info(a->file, 0, -1, x) == 0 && info(b->file, 0, -1, y) == 0 && x[1] == y[1]; }
static void *hashed(Node *n, u8 *path, u32 length) { int e = hash(n, path, length, &R64(8)); return said(e, 8); }
METHOD("metadata-hash") void *hashOpen(Node *n) { return hashed(n, 0, -1); }
METHOD("metadata-hash-at") void *hashAt(Node *n, u32 follow, u8 *path, u32 length) { return hashed(n, path, length); }
