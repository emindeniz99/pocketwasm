// WASI 0.2 for programs over the functions of Services.cs, as a component: cli, clocks, random, filesystem and io.
#define OLD 1
#include "files.h"
APP(sleep) void sleep_(i64 nanoseconds);
// http2.c has these when HTTP2 is there. Otherwise no node is a request.
static int bodyRead(Node *file, u8 *to, u32 length, i64 at);
static int bodyWrite(Node *file, const u8 *from, u32 length);
static int hasCome(Node *n);
static void mustGoOut(Node *n);
// Errors of a request, beside those of files.
enum { OF_HTTP = 256 };

#define IO "wasi:io/streams" V
#define POLL "wasi:io/poll" V
#define ERROR "wasi:io/error" V

IMPORT("[export]" ERROR, "[resource-new]error") int newError(Node *n);
IMPORT("[export]" POLL, "[resource-new]pollable") int newPollable(Node *n);
IMPORT("[export]" IO, "[resource-new]input-stream") int newInput(Node *n);
IMPORT("[export]" IO, "[resource-new]output-stream") int newOutput(Node *n);
IMPORT("[export]" TYPES, "[resource-new]directory-entry-stream") int newEntries(Node *n);

EXPORT("wasi:clocks/wall-clock" V, "now") void *wallNow(void) { return now(); }
EXPORT("wasi:clocks/wall-clock" V, "resolution") void *wallResolution(void) { R64(0) = 0; R(8) = 1000; return result; }
EXPORT("wasi:clocks/monotonic-clock" V, "resolution") i64 resolution(void) { return 1000; }

EXPORT("wasi:random/insecure-seed" V, "insecure-seed") void *seed(void) { return hashSeed(); }

// ---- waiting. A pollable is ready at any time, from a moment on, or when an answer of http is there.

#ifdef HTTP2
__attribute__((import_module("app:services/http"), import_name("wait"))) extern void wait_(i64 nanoseconds);
#else
#define wait_ sleep_
#endif

static int pollable(i64 when) { Node *n = make(); n->at = when; return newPollable(n); }
EXPORT("wasi:clocks/monotonic-clock" V, "subscribe-instant") int atInstant(u64 when) { return pollable(when > INT64_MAX ? INT64_MAX : (i64)when); }
EXPORT("wasi:clocks/monotonic-clock" V, "subscribe-duration") int afterDuration(u64 length) { u64 when = time(1) + length; return pollable(when < length || when > INT64_MAX ? INT64_MAX : (i64)when); }
EXPORT(POLL, "[dtor]pollable") void dropPollable(Node *n) { if (n->kind) letGo(n->next); drop(n); }

static i64 left(Node *n) { return n->kind ? hasCome(n) ? 0 : INT64_MAX : n->at == 0 ? 0 : n->at - time(1); }
// Sleeps once. A game that does not let programs sleep comes back at once, and then the moment counts as there.
static void until(Node *n) { i64 t = left(n); if (t > 0) { sleep_(t); n->at = 0; } }
// An answer of http ends each wait, so look again.
static void untilAnswer(Node **all, u32 count) {
	i64 t = INT64_MAX;
	int clock = 0;
	for (u32 i = 0; i < count; i++) { i64 l = left(all[i]); if (all[i]->kind == 0) clock = 1; if (l < t) t = l; }
	if (!clock) for (u32 i = 0; i < count; i++) mustGoOut(all[i]);
	wait_(t);
}
EXPORT(POLL, "[method]pollable.ready") int ready(Node *n) { return left(n) <= 0; }
EXPORT(POLL, "[method]pollable.block") void block(Node *n) { if (n->kind) while (left(n) > 0) untilAnswer(&n, 1); else until(n); }
EXPORT(POLL, "poll") void *poll(Node **all, u32 count) {
	if (count == 0) __builtin_trap();
	u32 *found = give(count * 4, 4), n = 0;
	while (n == 0) {
		Node *first = all[0];
		int http = 0;
		for (u32 i = 0; i < count; i++) { http |= all[i]->kind; if (left(all[i]) <= 0) found[n++] = i; else if (all[i]->at < first->at) first = all[i]; }
		if (n == 0) { if (http) untilAnswer(all, count); else until(first); }
	}
	R(0) = (u32)found; R(4) = n;
	return result;
}

// ---- streams: a file from a place on, or one of the streams of the program. Only the body of an answer waits, and all else is always ready.

static Node *stream(Node *file, i64 at) { Node *n = make(); n->next = file; n->at = at; return n; }
static Node *standard(int number) { Node *f = make(); f->file = number; f->refs = 1; Node *n = stream(f, -1); return n; }
static void dropStream(Node *n) { letGo(n->next); drop(n); }
EXPORT(IO, "[dtor]input-stream") void dropInput(Node *n) { dropStream(n); }
EXPORT(IO, "[dtor]output-stream") void dropOutput(Node *n) { dropStream(n); }
EXPORT("wasi:cli/stdin" V, "get-stdin") int getStdin(void) { return newInput(standard(0)); }
EXPORT("wasi:cli/stdout" V, "get-stdout") int getStdout(void) { return newOutput(standard(1)); }
EXPORT("wasi:cli/stderr" V, "get-stderr") int getStderr(void) { return newOutput(standard(2)); }
EXPORT(IO, "[method]input-stream.subscribe") int whenInput(Node *n) {
	if (!n->next->kind) return pollable(0);
	Node *p = make();
	p->next = keep(n->next); p->kind = EXCHANGE; p->flags = 1;
	return newPollable(p);
}
EXPORT(IO, "[method]output-stream.subscribe") int whenOutput(Node *n) { return pollable(0); }

// An error of a stream. e: 0 when it is at its end. at: where the variant stands.
static void *broken(int e, int at) {
	over = 1;
	R8(0) = 1; R8(at) = e == 0;
	if (e) { Node *n = make(); n->code = e; R(at + 4) = newError(n); }
	return result;
}
EXPORT(ERROR, "[dtor]error") void dropError(Node *n) { drop(n); }
EXPORT(ERROR, "[method]error.to-debug-string") void *debug(Node *n) {
	static u8 words[] = "error 00";
	words[6] = '0' + n->code % OF_HTTP / 10; words[7] = '0' + n->code % OF_HTTP % 10;
	R(0) = (u32)words; R(4) = 8;
	return result;
}
EXPORT(TYPES, "filesystem-error-code") void *codeOf(Node *n) { R8(0) = n->code < OF_HTTP; R8(1) = named(n->code); return result; }

enum { CHUNK = 1 << 16 };
// How many bytes came, NONE, or an error below 0.
static int readSome(Node *n, u8 *to, u32 length, int waits) {
	int r;
	while ((r = n->next->kind ? bodyRead(n->next, to, length, n->at) : move(n->next->file, to, length, 0, n->at)) == NONE && waits) wait_(INT64_MAX);
	if (r > 0 && n->at >= 0) n->at += r;
	return r;
}
static void *readList(Node *n, u64 length, int waits) {
	u32 most = length < CHUNK ? length : CHUNK;
	u8 *to = give(most, 1);
	int r = readSome(n, to, most, waits);
	if (r == NONE) r = 0;
	else if (r < 0 || (r == 0 && most > 0)) return broken(-r, 4);
	R8(0) = 0; R(4) = (u32)to; R(8) = r;
	return result;
}
static void *skip(Node *n, u64 length, int waits) {
	u32 most = length < CHUNK ? length : CHUNK;
	int r = readSome(n, give(most, 1), most, waits);
	if (r == NONE) r = 0;
	else if (r < 0 || (r == 0 && most > 0)) return broken(-r, 8);
	R8(0) = 0; R64(8) = r;
	return result;
}
EXPORT(IO, "[method]input-stream.read") void *readStream(Node *n, u64 length) { return readList(n, length, 0); }
EXPORT(IO, "[method]input-stream.blocking-read") void *blockingRead(Node *n, u64 length) { return readList(n, length, 1); }
EXPORT(IO, "[method]input-stream.skip") void *skipStream(Node *n, u64 length) { return skip(n, length, 0); }
EXPORT(IO, "[method]input-stream.blocking-skip") void *blockingSkip(Node *n, u64 length) { return skip(n, length, 1); }

static int writeAll(Node *n, const u8 *from, u32 length) {
	while (length > 0) {
		// -2: at the end of the file, wherever that is.
		int r = n->next->kind ? bodyWrite(n->next, from, length) : move(n->next->file, from, length, 1, n->at);
		if (r < 0) return -r;
		if (n->at >= 0) n->at += r;
		from += r; length -= r;
	}
	return 0;
}
static void *wrote(int e) { if (e) return broken(e, 4); over = 1; R8(0) = 0; return result; }
EXPORT(IO, "[method]output-stream.check-write") void *checkWrite(Node *n) { R8(0) = 0; R64(8) = CHUNK; return result; }
EXPORT(IO, "[method]output-stream.write") void *writeStream(Node *n, u8 *from, u32 length) { return wrote(writeAll(n, from, length)); }
EXPORT(IO, "[method]output-stream.blocking-write-and-flush") void *writeFlush(Node *n, u8 *from, u32 length) { return wrote(writeAll(n, from, length)); }
EXPORT(IO, "[method]output-stream.flush") void *flush(Node *n) { return wrote(0); }
EXPORT(IO, "[method]output-stream.blocking-flush") void *blockingFlush(Node *n) { return wrote(0); }
static void *zeroes(Node *n, u64 length) {
	if (length > CHUNK) __builtin_trap();
	u8 *from = give(length, 1);
	__builtin_memset(from, 0, length);
	return wrote(writeAll(n, from, length));
}
EXPORT(IO, "[method]output-stream.write-zeroes") void *writeZeroes(Node *n, u64 length) { return zeroes(n, length); }
EXPORT(IO, "[method]output-stream.blocking-write-zeroes-and-flush") void *flushZeroes(Node *n, u64 length) { return zeroes(n, length); }
static void *splice(Node *n, Node *from, u64 length, int waits) {
	u32 most = length < CHUNK ? length : CHUNK;
	u8 *b = give(most, 1);
	int r = readSome(from, b, most, waits);
	if (r == NONE) r = 0;
	else if (r < 0 || (r == 0 && most > 0)) return broken(-r, 8);
	int e = writeAll(n, b, r);
	if (e) return broken(e, 8);
	R8(0) = 0; R64(8) = r;
	return result;
}
EXPORT(IO, "[method]output-stream.splice") void *spliceStream(Node *n, Node *from, u64 length) { return splice(n, from, length, 0); }
EXPORT(IO, "[method]output-stream.blocking-splice") void *blockingSplice(Node *n, Node *from, u64 length) { return splice(n, from, length, 1); }

// ---- files

METHOD("read-via-stream") void *readVia(Node *n, i64 at) { int e = at < 0 ? INVALID : isFile(n); return opened(e, e ? 0 : newInput(stream(keep(n), at))); }
METHOD("write-via-stream") void *writeVia(Node *n, i64 at) { int e = at < 0 ? INVALID : isFile(n); return opened(e, e ? 0 : newOutput(stream(keep(n), at))); }
METHOD("append-via-stream") void *appendVia(Node *n) { int e = isFile(n); return opened(e, e ? 0 : newOutput(stream(keep(n), -2))); }
METHOD("read") void *readFile(Node *n, u64 length, i64 at) {
	u32 most = length < CHUNK ? length : CHUNK;
	u8 *to = give(most, 1);
	int r = at < 0 ? -INVALID : move(n->file, to, most, 0, at);
	if (r < 0) return said(-r, 4);
	R8(0) = 0; R(4) = (u32)to; R(8) = r; R8(12) = (u32)r < most;
	return result;
}
METHOD("write") void *writeFile(Node *n, u8 *from, u32 length, i64 at) {
	int r = at < 0 ? -INVALID : move(n->file, from, length, 1, at);
	if (r < 0) return said(-r, 8);
	over = 1; R8(0) = 0; R64(8) = r;
	return result;
}
METHOD("read-directory") void *readFolder(Node *n) {
	u8 b[32];
	// The first one looks the folder up again. It and the next are the folder itself and the one around it.
	int r = entry(n->file, 0, b, 0);
	return opened(r < 0 ? -r : 0, r < 0 ? 0 : newEntries(stream(keep(n), 2)));
}
EXPORT(TYPES, "[dtor]directory-entry-stream") void dropEntries(Node *n) { dropStream(n); }
EXPORT(TYPES, "[method]directory-entry-stream.read-directory-entry") void *readEntry(Node *n) {
	enum { ROOM = 24 + 1024 };
	u8 *b = give(ROOM, 8);
	int r = entry(n->next->file, n->at, b, ROOM);
	if (r < -1) return said(-r, 4);
	R8(0) = 0; R8(4) = r >= 0;
	if (r >= 0) { n->at++; R8(8) = typeNames[b[20]] + OLD; R(12) = (u32)b + 24; R(16) = r - 24; }
	return result;
}

#ifdef HTTP2
#include "http2.c"
#else
static int bodyRead(Node *file, u8 *to, u32 length, i64 at) { __builtin_trap(); }
static int bodyWrite(Node *file, const u8 *from, u32 length) { __builtin_trap(); }
static int hasCome(Node *n) { return 1; }
static void mustGoOut(Node *n) { }
#endif
