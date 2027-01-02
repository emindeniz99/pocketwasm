// wasi:http 0.3 for programs that ask, as a component beside wasi3.c. A game gets a request as a whole: a body is read to its end, then the request goes out. The body of an answer comes as the network has it.
#define OLD 0
#define V "@0.3.3"
#define VOID 4
#include "app.h"
// Where results stand that do not fit into one register. R(4) is the word at byte 4.
static u64 result[16];
#define R(at) (*(u32 *)((u8 *)result + (at)))
#define R8(at) (*((u8 *)result + (at)))
#define R64(at) (result[(at) / 8])
#include "threads.h"
#include "http.h"

#define CLIENT "wasi:http/client" V
#define TYPE "[export]" HTTP
// The future with how a request ended for who made it, the body, and the future with the trailers. A type has one set of functions, whatever function names it.
IMPORT(TYPE, "[future-new-2][static]request.new") u64 newSentRaw(void);
IMPORT(TYPE, "[future-write-2][static]request.new") int putSent(u32 future, void *from);
IMPORT(TYPE, "[future-drop-writable-2][static]request.new") void endSent(u32 future);
IMPORT(TYPE, "[future-forward-0][static]request.consume-body") void passOn(u32 from, u32 to);
IMPORT(TYPE, "[future-drop-readable-0][static]request.consume-body") void leaveSent(u32 future);
IMPORT(TYPE, "[stream-read-0][static]request.new") int getBody(u32 stream, void *to, u32 count);
IMPORT(TYPE, "[stream-drop-readable-0][static]request.new") void leaveBody(u32 stream);
IMPORT(TYPE, "[stream-new-1][static]request.consume-body") u64 newBodyRaw(void);
IMPORT(TYPE, "[stream-write-1][static]request.consume-body") int putBody(u32 stream, void *from, u32 count);
IMPORT(TYPE, "[async-lower][stream-write-1][static]request.consume-body") int tryBody(u32 stream, void *from, u32 count);
IMPORT(TYPE, "[stream-cancel-write-1][static]request.consume-body") int cancelBody(u32 stream);
IMPORT(TYPE, "[stream-drop-writable-1][static]request.consume-body") void endBody(u32 stream);
IMPORT(TYPE, "[future-read-1][static]request.new") int getTrailers(u32 future, void *to);
IMPORT(TYPE, "[future-drop-readable-1][static]request.new") void leaveTrailers(u32 future);
IMPORT(TYPE, "[future-new-2][static]request.consume-body") u64 newTrailersRaw(void);
IMPORT(TYPE, "[future-write-2][static]request.consume-body") int putTrailers(u32 future, void *from);
IMPORT(TYPE, "[future-drop-writable-2][static]request.consume-body") void endTrailers(u32 future);
PAIR(newSent) PAIR(newBody) PAIR(newTrailers)

IMPORT("[export]" CLIENT, "[task-return]send") void returnSend(int failed, int one, int a, u64 b, int c, int d, int e, int f);
IMPORT("app:services/async-http", "[async-lower]answer") u32 answerAside(int id);
IMPORT("app:services/async-http", "more") void httpMore(int id, i64 nanoseconds);

// A request, or an answer. id: of an answer of the game, whose body is still there. Otherwise the program made it, with its ends of a stream and two futures.
typedef struct { Line line; Fields *fields; Options *options; int status, id, has; u32 contents, trailers, sent; } Message;
IMPORT(TYPE, "[resource-new]request") int newRequest(Message *m);
IMPORT(TYPE, "[resource-rep]request") Message *requestOf(int handle);
IMPORT(TYPE, "[resource-drop]request") void dropRequestHandle(int handle);
IMPORT(TYPE, "[resource-new]response") int newResponse(Message *m);
IMPORT(TYPE, "[resource-rep]response") Message *responseOf(int handle);
IMPORT(TYPE, "[resource-drop]response") void dropResponseHandle(int handle);

// ---- threads: one that says how a request ended, and one that writes the body of an answer

enum { STACK = 2048, PAGE = (1 << 16) - 8, ROOM = PAGE - STACK };
#define BUFFER(f) ((u8 *)(f) + STACK)
typedef struct { u32 stream, end; int id; u64 said[5]; } Flow;

static __attribute__((noinline)) void settleAll(Flow *f) {
	int aside;
	ASIDE(putSent(f->end, f->said));
	endSent(f->end);
	leaveRoom(f);
}
static void settleThread(void *f) { stack((u8 *)f + STACK); settleAll(f); stack(&__stack_high); }
// e: the place of an error-code, or -1.
static void settle(u32 sent, int e) {
	Flow *f = room(STACK);
	*f = (Flow){.end = sent};
	((u8 *)f->said)[0] = e >= 0;
	if (e >= 0) ((u8 *)f->said)[8] = e;
	later(newThread(settleThread, f));
}

// Whether the program let go of its end, as the low bits of what a write says. Nobody tells a writer that has nothing to write, so it writes nothing, and takes that back.
static int isLeft(u32 stream) { int r = tryBody(stream, 0, 0); return r == -1 ? cancelBody(stream) & 1 : r; }
// How long a request goes on at most that nobody reads any more.
enum { LOOKS = 200000000 };

static __attribute__((noinline)) void writeBody(Flow *f) {
	int aside, r = 0, said = 0;
	for (u32 at = 0; (said & 15) == 0 && (r = httpRead(f->id, 1, at, BUFFER(f), ROOM)) != 0;) {
		if (r == NONE) { ASIDE((httpMore(f->id, LOOKS), 0)); said = isLeft(f->stream); continue; }
		if (r < 0) break;
		at += r;
		for (int done = 0; done < r && (said & 15) == 0; done += said >> 4) said = ASIDE(putBody(f->stream, BUFFER(f) + done, r - done));
	}
	endBody(f->stream);
	httpClose(f->id);
	// There are no trailers. Why the body broke off stands in their place.
	if (r < 0 && r != NONE) { ((u8 *)f->said)[0] = 1; ((u8 *)f->said)[8] = -r - 1; }
	ASIDE(putTrailers(f->end, f->said));
	endTrailers(f->end);
	leaveRoom(f);
}
static void bodyThread(void *f) { stack((u8 *)f + STACK); writeBody(f); stack(&__stack_high); }

// ---- requests and answers

static Message *message(int headers, int has, u32 contents, u32 trailers, u32 *reads) {
	Message *m = NEW(Message);
	Pair sent = newSent();
	m->fields = takeFields(headers); m->has = has; m->contents = contents; m->trailers = trailers; m->sent = sent.writes; m->status = 200; m->line.scheme = -1;
	*reads = sent.reads;
	return m;
}
// What a message still has goes with it.
static void end(Message *m, int e) {
	if (m->id) httpClose(m->id);
	if (m->has) leaveBody(m->contents);
	if (m->trailers) leaveTrailers(m->trailers);
	if (m->sent) settle(m->sent, e);
	clearLine(&m->line); freeFields(m->fields); leaveRoom(m->options); leaveRoom(m);
}
static void *made(int handle, u32 sent) { over = 1; R(0) = handle; R(4) = sent; return result; }
T_("[static]request.new") void *requestNew(int headers, int has, u32 contents, u32 trailers, int hasOptions, int options) {
	u32 sent;
	Message *m = message(headers, has, contents, trailers, &sent);
	if (hasOptions) { *(m->options = NEW(Options)) = *optionsOf(options); dropOptionsHandle(options); }
	return made(newRequest(m), sent);
}
T_("[static]response.new") void *responseNew(int headers, int has, u32 contents, u32 trailers) {
	u32 sent;
	Message *m = message(headers, has, contents, trailers, &sent);
	return made(newResponse(m), sent);
}
T_("[dtor]request") void dropRequest(Message *m) { end(m, CLOSED_); }
T_("[dtor]response") void dropResponse(Message *m) { end(m, CLOSED_); }
static Message *takeOut(Message *from) { Message *m = NEW(Message); *m = *from; *from = (Message){0}; return m; }

static void *consume(Message *m, u32 how) {
	Pair body, trailers;
	if (m->id) {
		leaveSent(how);
		body = newBody(); trailers = newTrailers();
		Flow *f = room(PAGE);
		*f = (Flow){.stream = body.writes, .end = trailers.writes, .id = m->id};
		later(newThread(bodyThread, f));
	} else {
		// The program gets its own ends back, and says itself how it ended.
		if (m->has) body.reads = m->contents; else { body = newBody(); endBody(body.writes); }
		trailers.reads = m->trailers;
		passOn(how, m->sent);
	}
	m->id = m->has = m->trailers = m->sent = 0;
	end(m, 0);
	R(0) = body.reads; R(4) = trailers.reads;
	return result;
}
T_("[static]request.consume-body") void *requestBody(int handle, u32 how) { Message *m = takeOut(requestOf(handle)); dropRequestHandle(handle); return consume(m, how); }
T_("[static]response.consume-body") void *responseBody(int handle, u32 how) { Message *m = takeOut(responseOf(handle)); dropResponseHandle(handle); return consume(m, how); }

M_("request.get-method") void *getMethod(Message *m) { return tellMethod(&m->line); }
M_("request.set-method") int putMethod(Message *m, int kind, u8 *text, u32 length) { return setMethod(&m->line, kind, text, length); }
M_("request.get-path-with-query") void *getPath(Message *m) { return maybe(m->line.hasPath, &m->line.path); }
M_("request.set-path-with-query") int putPath(Message *m, int has, u8 *text, u32 length) { return setPath(&m->line, has, text, length); }
M_("request.get-scheme") void *getScheme(Message *m) { return tellScheme(&m->line); }
M_("request.set-scheme") int putScheme(Message *m, int has, int kind, u8 *text, u32 length) { return setScheme(&m->line, has, kind, text, length); }
M_("request.get-authority") void *getAuthority(Message *m) { return maybe(m->line.hasAuthority, &m->line.authority); }
M_("request.set-authority") int putAuthority(Message *m, int has, u8 *text, u32 length) { return setAuthority(&m->line, has, text, length); }
M_("request.get-headers") int requestHeaders(Message *m) { return newFields(copyFields(m->fields, 1)); }
M_("request.get-options") void *getOptions(Message *m) {
	R8(0) = m->options != 0;
	if (m->options) { Options *o = NEW(Options); *o = *m->options; o->fixed = 1; R(4) = newOptions(o); }
	return result;
}
M_("response.get-status-code") int getStatus(Message *m) { return m->status; }
M_("response.set-status-code") int setStatus(Message *m, int code) { if (code < 100 || code > 599) return 1; m->status = code; return 0; }
M_("response.get-headers") int responseHeaders(Message *m) { return newFields(copyFields(m->fields, 1)); }

M_("fields.copy-all") void *copyAll(Fields *f) { return entries(f); }
M_("fields.get-and-delete") void *getAndDelete(Fields *f, u8 *name, u32 length) {
	int e = change_(f, name, length);
	if (e >= 0) return fieldsSaid(e);
	values(f, name, length, 4);
	removeAll(f, name, length);
	R8(0) = 0;
	return result;
}

static void *setTime(Options *o, int i, int has, u64 time) {
	R8(0) = o->fixed;
	if (o->fixed) R8(4) = 1; else { o->has[i] = has; o->time[i] = time; }
	return result;
}
M_("request-options.get-connect-timeout") void *time0(Options *o) { return getTime(o, 0); }
M_("request-options.set-connect-timeout") void *setTime0(Options *o, int has, u64 time) { return setTime(o, 0, has, time); }
M_("request-options.get-first-byte-timeout") void *time1(Options *o) { return getTime(o, 1); }
M_("request-options.set-first-byte-timeout") void *setTime1(Options *o, int has, u64 time) { return setTime(o, 1, has, time); }
M_("request-options.get-between-bytes-timeout") void *time2(Options *o) { return getTime(o, 2); }
M_("request-options.set-between-bytes-timeout") void *setTime2(Options *o, int has, u64 time) { return setTime(o, 2, has, time); }
M_("request-options.clone") int cloneOptions(Options *o) { Options *r = NEW(Options); *r = *o; r->fixed = 0; return newOptions(r); }

// ---- sending. A thread reads the body, and the call itself waits for the answer. It hears when the program does not want it any more.

// closed: C# does not know the number any more. gone: nobody waits. error: the place in error-code plus one.
typedef struct { Message *m; int id, error, closed, gone, users; u32 call, set; u64 said[5]; } Task;

static void leaveTask(Task *f) { if (--f->users == 0) { end(f->m, f->gone ? CLOSED_ : f->error - 1); leaveRoom(f); } }
static void closeTask(Task *f) { if (!f->closed) { f->closed = 1; httpClose(f->id); } }

static __attribute__((noinline)) void bring(Task *f) {
	int aside, said = 0, e = 0;
	Message *m = f->m;
	while (m->has && !e && !f->closed && (said & 15) == 0) {
		said = ASIDE(getBody(m->contents, BUFFER(f), ROOM));
		int r = f->closed ? 0 : httpWrite(f->id, BUFFER(f), (u32)said >> 4);
		if (r < 0) e = -r;
	}
	int had = m->has;
	if (had) leaveBody(m->contents);
	m->has = 0;
	if (!e && !f->closed) {
		ASIDE(getTrailers(m->trailers, f->said));
		// Trailers are of no use for a game. An error there is one of the program: its body is not whole.
		if (((u8 *)f->said)[0]) e = ((u8 *)f->said)[8] + 1;
		else if (((u8 *)f->said)[8]) dropFieldsHandle(((u32 *)f->said)[3]);
	}
	leaveTrailers(m->trailers);
	m->trailers = 0;
	if (!e && !f->closed) { inPieces(f->id, m->options); int r = sendIt(f->id, &m->line, m->fields, timeOf(m->options), had); if (r < 0) e = -r; }
	// Closing ends the wait for the answer.
	if (e && !f->closed) { f->error = e; closeTask(f); }
	leaveTask(f);
}
static void bringThread(void *f) { stack((u8 *)f + STACK); bring(f); stack(&__stack_high); }

__attribute__((export_name("[async-lift]" CLIENT "#send"))) u32 send(int request) {
	Message *m = takeOut(requestOf(request));
	dropRequestHandle(request);
	int id = httpOpen();
	if (id < 0) { returnSend(1, -id - 1, 0, 0, 0, 0, 0, 0); end(m, -id - 1); return DONE; }
	Task *f = room(PAGE);
	// Nothing was sent, so this call waits.
	*f = (Task){.m = m, .id = id, .users = 2, .call = answerAside(id) >> 4, .set = newSet()};
	join(f->call, f->set);
	keepIt((u32)f);
	later(newThread(bringThread, f));
	return WAIT | f->set << 4;
}
__attribute__((export_name("[callback][async-lift]" CLIENT "#send"))) u32 sendMore(int event, u32 a, u32 b) {
	Task *f = (Task *)kept();
	join(f->call, 0);
	if (event == CANCEL) { f->gone = 1; cancelCall(f->call); closeTask(f); cancelled(); }
	else {
		int s = f->error ? -f->error : httpState(f->id);
		if (s < 0) { f->error = -s; closeTask(f); returnSend(1, -s - 1, 0, 0, 0, 0, 0, 0); }
		else {
			Message *m = NEW(Message);
			// The answer has the number from here on, until its body is read.
			m->id = f->id; f->closed = 1;
			m->status = s; m->fields = answerFields(m->id);
			returnSend(0, newResponse(m), 0, 0, 0, 0, 0, 0);
		}
	}
	dropCall(f->call); dropSet(f->set);
	leaveTask(f);
	return DONE;
}
