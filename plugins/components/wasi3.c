// WASI 0.3 for programs over the functions of Services.cs, as a component: cli, clocks, random and filesystem. A stream has a thread of its own here, which waits for the program; no thread of the system.
#define OLD 0
#include "files.h"

EXPORT("wasi:clocks/system-clock" V, "now") void *systemNow(void) { return now(); }
EXPORT("wasi:clocks/system-clock" V, "get-resolution") i64 systemResolution(void) { return 1000; }
EXPORT("wasi:clocks/monotonic-clock" V, "get-resolution") i64 resolution(void) { return 1000; }
EXPORT("wasi:random/insecure-seed" V, "get-insecure-seed") void *seed(void) { return hashSeed(); }

// ---- waiting: the call says for what, and gets control again when it is there or the program does not want it any more

#define CLOCK "wasi:clocks/monotonic-clock" V
#define BUILTIN(name) IMPORT("$root", name)
BUILTIN("[waitable-set-new]") u32 newSet(void);
BUILTIN("[waitable-set-drop]") void dropSet(u32 set);
BUILTIN("[waitable-join]") void join(u32 one, u32 set);
BUILTIN("[subtask-drop]") void dropCall(u32 call);
BUILTIN("[subtask-cancel]") int cancelCall(u32 call);
BUILTIN("[context-get-0]") u32 kept(void);
BUILTIN("[context-set-0]") void keepIt(u32 it);
IMPORT("[export]$root", "[task-cancel]") void cancelled(void);
IMPORT("[export]" CLOCK, "[task-return]wait-for") void waited(void);
IMPORT("[export]" CLOCK, "[task-return]wait-until") void waitedUntil(void);
IMPORT("app:services/async-raw", "[async-lower]sleep") u32 sleepAside(i64 nanoseconds);

enum { DONE = 0, WAIT = 2, CANCEL = 6, RETURNED = 2 };

static u32 begin(u64 length, void (*done)(void)) {
	u32 call = length == 0 ? RETURNED : sleepAside(length > INT64_MAX ? INT64_MAX : length);
	if ((call & 15) == RETURNED) { done(); return DONE; }
	Node *n = make();
	n->file = call >> 4; n->code = newSet();
	join(n->file, n->code);
	keepIt((u32)n);
	return WAIT | n->code << 4;
}
static u32 goOn(int event, void (*done)(void)) {
	Node *n = (Node *)kept();
	join(n->file, 0);
	if (event == CANCEL) { cancelCall(n->file); cancelled(); }
	else done();
	dropCall(n->file); dropSet(n->code); drop(n);
	return DONE;
}
__attribute__((export_name("[async-lift]" CLOCK "#wait-for"))) u32 waitForTime(u64 length) { return begin(length, waited); }
__attribute__((export_name("[callback][async-lift]" CLOCK "#wait-for"))) u32 waitForMore(int event, u32 a, u32 b) { return goOn(event, waited); }
__attribute__((export_name("[async-lift]" CLOCK "#wait-until"))) u32 waitUntil(u64 when) { u64 now = time(1); return begin(when > now ? when - now : 0, waitedUntil); }
__attribute__((export_name("[callback][async-lift]" CLOCK "#wait-until"))) u32 waitUntilMore(int event, u32 a, u32 b) { return goOn(event, waitedUntil); }

// ---- streams and futures. All streams of bytes have one type, so one set of functions is enough for them.

typedef struct { u32 reads, writes; } Pair;
#define PAIR(name) static Pair name(void) { u64 both = name##Raw(); return (Pair){both, both >> 32}; }
#define IN "[export]wasi:cli/stdin" V
#define OUT "[export]wasi:cli/stdout" V
#define FILES "[export]" TYPES
IMPORT(IN, "[stream-new-0]read-via-stream") u64 newBytesRaw(void);
IMPORT(IN, "[stream-write-0]read-via-stream") int putBytes(u32 stream, void *from, u32 count);
IMPORT(IN, "[stream-drop-writable-0]read-via-stream") void endBytes(u32 stream);
IMPORT(OUT, "[stream-read-0]write-via-stream") int getBytes(u32 stream, void *to, u32 count);
IMPORT(OUT, "[stream-drop-readable-0]write-via-stream") void leaveBytes(u32 stream);
IMPORT(FILES, "[stream-new-0][method]descriptor.read-directory") u64 newNamesRaw(void);
IMPORT(FILES, "[stream-write-0][method]descriptor.read-directory") int putNames(u32 stream, void *from, u32 count);
IMPORT(FILES, "[stream-drop-writable-0][method]descriptor.read-directory") void endNames(u32 stream);
IMPORT(FILES, "[future-new-1][method]descriptor.read-via-stream") u64 newFileEndRaw(void);
IMPORT(FILES, "[future-write-1][method]descriptor.read-via-stream") int putFileEnd(u32 future, void *from);
IMPORT(FILES, "[future-drop-writable-1][method]descriptor.read-via-stream") void dropFileEnd(u32 future);
IMPORT(IN, "[future-new-1]read-via-stream") u64 newProgramEndRaw(void);
IMPORT(IN, "[future-write-1]read-via-stream") int putProgramEnd(u32 future, void *from);
IMPORT(IN, "[future-drop-writable-1]read-via-stream") void dropProgramEnd(u32 future);
PAIR(newBytes) PAIR(newNames) PAIR(newFileEnd) PAIR(newProgramEnd)

// ---- threads. C keeps variables on a stack in memory, and each thread has its own. Before one waits it gives the first stack back, because what runs next takes the place as it finds it.

BUILTIN("[thread-new-indirect-v0]") u32 newThread(void (*start)(void *), void *with);
BUILTIN("[thread-resume-later]") void later(u32 thread);

// A stream and its thread: a page of memory with its stack.
typedef struct Flow {
	struct Flow *next;
	Node *file; // Null for a stream of the program, whose number is in number.
	int number, error;
	i64 at;
	u32 stream, end, said[5];
} Flow;
enum { PAGE = 1 << 16, STACK = 2048, ROOM = PAGE - STACK };
static Flow *freeFlows;
extern u8 __stack_high;

static void stack(void *top) { __asm__ volatile("local.get %0\nglobal.set __stack_pointer" ::"r"(top)); }
#define ASIDE(call) (stack(&__stack_high), aside = (call), stack((u8 *)f + STACK), aside)
#define BUFFER(f) ((u8 *)(f) + STACK)

static Flow *flow(Node *file, int number, i64 at, int error, u32 stream, u32 end, void (*work)(void *)) {
	Flow *f = freeFlows;
	if (f) freeFlows = f->next; else f = (Flow *)grow(1);
	*f = (Flow){.file = file ? keep(file) : 0, .number = number, .at = at, .error = error, .stream = stream, .end = end};
	later(newThread(work, f));
	return f;
}

// Says how it ended, and lets go of everything.
static void finish(Flow *f) {
	int aside;
	f->said[0] = f->error != 0; f->said[1] = 0;
	if (f->file) {
		*(u8 *)&f->said[1] = named(f->error);
		ASIDE(putFileEnd(f->end, f->said));
		dropFileEnd(f->end);
		letGo(f->file);
	} else {
		// Of the three errors there the first one is that something failed.
		ASIDE(putProgramEnd(f->end, f->said));
		dropProgramEnd(f->end);
	}
	f->next = freeFlows; freeFlows = f;
}

// ---- from a file or the program's input to a stream

static __attribute__((noinline)) void readAll(Flow *f) {
	int aside, r = 0;
	// Writing nothing waits until somebody wants to read, so nothing is taken from the input that nobody wants.
	while (f->error == 0 && (ASIDE(putBytes(f->stream, BUFFER(f), 0)) & 15) == 0) {
		r = move(f->number, BUFFER(f), ROOM, 0, f->at);
		if (r <= 0) { f->error = -r; break; }
		if (f->at >= 0) f->at += r;
		int done = 0, said = 0;
		while (done < r && (said & 15) == 0) { said = ASIDE(putBytes(f->stream, BUFFER(f) + done, r - done)); done += said >> 4; }
		if (said & 15) break;
	}
	endBytes(f->stream);
	finish(f);
}
static void readThread(void *f) { stack((u8 *)f + STACK); readAll(f); stack(&__stack_high); }

// ---- from a stream to a file or the program's output

static void put(Flow *f, u32 length) {
	u8 *from = BUFFER(f);
	while (length > 0 && f->error == 0) {
		int r = move(f->number, from, length, 1, f->at);
		if (r < 0) { f->error = -r; return; }
		if (f->at >= 0) f->at += r;
		from += r; length -= r;
	}
}
static __attribute__((noinline)) void writeAll(Flow *f) {
	int aside;
	// Reading nothing waits until the program writes. Its write ends with the second read, and it does not run before this is through, so what it wrote is out even when its next step is an error.
	while (f->error == 0 && (ASIDE(getBytes(f->stream, BUFFER(f), 0)) & 15) == 0) put(f, (u32)ASIDE(getBytes(f->stream, BUFFER(f), ROOM)) >> 4);
	leaveBytes(f->stream);
	finish(f);
}
static void writeThread(void *f) { stack((u8 *)f + STACK); writeAll(f); stack(&__stack_high); }

// ---- the names in a folder to a stream

typedef struct { u32 type[4]; const u8 *name; u32 length; } Entry;
static __attribute__((noinline)) void readNames(Flow *f) {
	enum { MOST = 64, LONGEST = 24 + 1024 };
	int aside, i = 2, r = 0;
	if (f->error == 0) {
		// The first one looks the folder up again. It and the next are the folder itself and the one around it.
		r = entry(f->number, 0, BUFFER(f), 0);
		if (r < 0) f->error = -r;
	}
	while (r >= 0 && f->error == 0) {
		Entry *all = (Entry *)BUFFER(f);
		u8 *at = (u8 *)&all[MOST];
		int count = 0;
		for (; count < MOST && at + LONGEST <= BUFFER(f) + ROOM; count++, i++) {
			r = entry(f->number, i, at, LONGEST);
			if (r < 0) break;
			all[count] = (Entry){{typeNames[at[20]]}, at + 24, r - 24};
			at += (r + 7) & -8;
		}
		if (r < -1) f->error = -r;
		int done = 0, said = 0;
		while (done < count && (said & 15) == 0) { said = ASIDE(putNames(f->stream, all + done, count - done)); done += said >> 4; }
		if (said & 15) break;
	}
	endNames(f->stream);
	finish(f);
}
static void namesThread(void *f) { stack((u8 *)f + STACK); readNames(f); stack(&__stack_high); }

// ---- the functions that make them

static void *both(Pair stream, Pair end) { over = 1; R(0) = stream.reads; R(4) = end.reads; return result; }
EXPORT("wasi:cli/stdin" V, "read-via-stream") void *input(void) {
	Pair stream = newBytes(), end = newProgramEnd();
	flow(0, 0, -1, 0, stream.writes, end.writes, readThread);
	return both(stream, end);
}
static u32 output(int number, u32 stream) {
	Pair end = newProgramEnd();
	flow(0, number, -1, 0, stream, end.writes, writeThread);
	return end.reads;
}
EXPORT("wasi:cli/stdout" V, "write-via-stream") u32 toOutput(u32 stream) { return output(1, stream); }
EXPORT("wasi:cli/stderr" V, "write-via-stream") u32 toErrors(u32 stream) { return output(2, stream); }

METHOD("read-via-stream") void *readVia(Node *n, i64 at) {
	Pair stream = newBytes(), end = newFileEnd();
	flow(n, n->file, at, at < 0 ? INVALID : isFile(n), stream.writes, end.writes, readThread);
	return both(stream, end);
}
static u32 toFile(Node *n, u32 stream, i64 at, int error) {
	Pair end = newFileEnd();
	flow(n, n->file, at, error ? error : isFile(n), stream, end.writes, writeThread);
	return end.reads;
}
METHOD("write-via-stream") u32 writeVia(Node *n, u32 stream, i64 at) { return toFile(n, stream, at, at < 0 ? INVALID : 0); }
METHOD("append-via-stream") u32 appendVia(Node *n, u32 stream) { return toFile(n, stream, -2, 0); }
METHOD("read-directory") void *readFolder(Node *n) {
	Pair stream = newNames(), end = newFileEnd();
	flow(n, n->file, 0, 0, stream.writes, end.writes, namesThread);
	return both(stream, end);
}
