// wasi:http 0.2 for programs that ask, behind wasi2.c, because a body is a stream of its wasi:io. A game gets a request as a whole, so it goes out when its body is finished. The body of an answer comes as the network has it.
#include "http.h"

#define OUTGOING "wasi:http/outgoing-handler" V
#define HANDLE(type, name) \
	IMPORT("[export]" HTTP, "[resource-new]" name) int new_##type(void *it); \
	IMPORT("[export]" HTTP, "[resource-rep]" name) void *rep_##type(int handle); \
	IMPORT("[export]" HTTP, "[resource-drop]" name) void drop_##type(int handle);
HANDLE(request, "outgoing-request") HANDLE(body, "outgoing-body") HANDLE(future, "future-incoming-response") HANDLE(response, "incoming-response") HANDLE(incoming, "incoming-body") HANDLE(trailers, "future-trailers")

M_("fields.entries") void *fieldsEntries(Fields *f) { return entries(f); }

// A request on its way, until the last one that can use it is gone. It begins as a file does, for the streams.
typedef struct Exchange {
	Node n; // file: its number in C#. kind: what the streams see.
	int error; // The place in error-code plus one.
	int finished, handled, sent, hasBody;
	Line *line; Fields *fields; i64 time;
} Exchange;
typedef struct { Line line; Fields *fields; Exchange *x; } Request;
// What the program holds of it: a body, a future, an answer. used: how far.
typedef struct { Exchange *x; int used; } Part;

static Exchange *begin(void) {
	Exchange *x = NEW(Exchange);
	x->n.kind = EXCHANGE; x->n.refs = 1;
	int r = httpOpen();
	if (r < 0) x->error = -r; else x->n.file = r;
	return x;
}
static void endExchange(Node *n) {
	Exchange *x = (Exchange *)n;
	if (x->n.file) httpClose(x->n.file);
	if (x->line) { clearLine(x->line); leaveRoom(x->line); }
	freeFields(x->fields);
	leaveRoom(x);
}
static Part *part(Exchange *x) { Part *p = NEW(Part); keep(&x->n); p->x = x; return p; }
static void dropPart(Part *p) { letGo(&p->x->n); leaveRoom(p); }
static void goOut(Exchange *x) {
	if (!x->handled || !x->finished || x->sent || x->error) return;
	x->sent = 1;
	int r = sendIt(x->n.file, x->line, x->fields, x->time, x->hasBody);
	if (r < 0) x->error = -r;
}
// 0 while nothing came, a status, or -error.
static int stateOf(Exchange *x) {
	if (!x->error && x->sent) { int r = httpState(x->n.file); if (r >= 0) return r; x->error = -r; }
	return -x->error;
}

// ---- for wasi2.c: streams over a body, and pollables of a future

// An app that gives whole answers reads from a place, and another one goes on by itself.
static int bodyRead(Node *file, u8 *to, u32 length, i64 at) {
	int r = length ? httpRead(file->file, 1, at, to, length) : 0;
	return r < 0 && r != NONE ? r - OF_HTTP : r;
}
// What the rules do not take is an error of the request, and the answer says which. The stream takes the rest and forgets it.
static int bodyWrite(Node *file, const u8 *from, u32 length) {
	Exchange *x = (Exchange *)file;
	if (x->finished) return -BAD;
	if (!x->error) { int r = httpWrite(file->file, from, length); if (r < 0) x->error = -r; }
	return length;
}
// flags: of a body, and not the future. Without room, read takes nothing.
static int hasCome(Node *n) { Exchange *x = (Exchange *)n->next; return n->flags ? httpRead(x->n.file, 1, 0, 0, 0) != NONE : stateOf(x) != 0; }
// Nobody else can finish the body while the program waits for the answer to it.
static void mustGoOut(Node *n) { Exchange *x = (Exchange *)n->next; if (!x->sent && !x->error) x->error = WRITE_TIME + 1; }

// ---- a request

T_("[constructor]outgoing-request") int makeRequest(int headers) {
	Request *r = NEW(Request);
	r->line.scheme = -1; r->fields = takeFields(headers);
	return new_request(r);
}
T_("[dtor]outgoing-request") void dropRequest(Request *r) { clearLine(&r->line); freeFields(r->fields); if (r->x) letGo(&r->x->n); leaveRoom(r); }
M_("outgoing-request.body") void *requestBody(Request *r) {
	R8(0) = r->x != 0;
	if (!r->x) { r->x = begin(); r->x->hasBody = 1; R(4) = new_body(part(r->x)); }
	return result;
}
M_("outgoing-request.method") void *requestMethod(Request *r) { return tellMethod(&r->line); }
M_("outgoing-request.set-method") int requestSetMethod(Request *r, int kind, u8 *text, u32 length) { return setMethod(&r->line, kind, text, length); }
M_("outgoing-request.path-with-query") void *requestPath(Request *r) { return maybe(r->line.hasPath, &r->line.path); }
M_("outgoing-request.set-path-with-query") int requestSetPath(Request *r, int has, u8 *text, u32 length) { return setPath(&r->line, has, text, length); }
M_("outgoing-request.scheme") void *requestScheme(Request *r) { return tellScheme(&r->line); }
M_("outgoing-request.set-scheme") int requestSetScheme(Request *r, int has, int kind, u8 *text, u32 length) { return setScheme(&r->line, has, kind, text, length); }
M_("outgoing-request.authority") void *requestAuthority(Request *r) { return maybe(r->line.hasAuthority, &r->line.authority); }
M_("outgoing-request.set-authority") int requestSetAuthority(Request *r, int has, u8 *text, u32 length) { return setAuthority(&r->line, has, text, length); }
M_("outgoing-request.headers") int requestHeaders(Request *r) { return newFields(copyFields(r->fields, 1)); }

static int setTime(Options *o, int i, int has, u64 time) { o->has[i] = has; o->time[i] = time; return 0; }
M_("request-options.connect-timeout") void *time0(Options *o) { return getTime(o, 0); }
M_("request-options.set-connect-timeout") int setTime0(Options *o, int has, u64 time) { return setTime(o, 0, has, time); }
M_("request-options.first-byte-timeout") void *time1(Options *o) { return getTime(o, 1); }
M_("request-options.set-first-byte-timeout") int setTime1(Options *o, int has, u64 time) { return setTime(o, 1, has, time); }
M_("request-options.between-bytes-timeout") void *time2(Options *o) { return getTime(o, 2); }
M_("request-options.set-between-bytes-timeout") int setTime2(Options *o, int has, u64 time) { return setTime(o, 2, has, time); }

EXPORT(OUTGOING, "handle") void *handle(int request, int has, int options) {
	Request *r = rep_request(request);
	if (!r->x) { r->x = begin(); r->x->finished = 1; }
	Exchange *x = r->x;
	Options *o = has ? optionsOf(options) : 0;
	x->time = timeOf(o);
	if (!x->error) inPieces(x->n.file, o);
	if (has) dropOptionsHandle(options);
	*(x->line = NEW(Line)) = r->line; x->fields = r->fields;
	r->line = (Line){0}; r->fields = 0;
	x->handled = 1;
	goOut(x);
	R8(0) = 0; R(8) = new_future(part(x));
	drop_request(request);
	// Dropping the request leaves the result as it is: it writes nothing there.
	return result;
}

// ---- its body

T_("[dtor]outgoing-body") void dropBody(Part *p) {
	// Not finished, so nobody can say that it is whole.
	if (!p->x->finished && !p->x->error) p->x->error = CLOSED_ + 1;
	dropPart(p);
}
M_("outgoing-body.write") void *bodyStream(Part *p) {
	R8(0) = p->used;
	if (!p->used) { p->used = 1; R(4) = newOutput(stream(keep(&p->x->n), -1)); }
	return result;
}
T_("[static]outgoing-body.finish") void *finishBody(int body, int has, int trailers) {
	Part *p = rep_body(body);
	if (has) dropFieldsHandle(trailers);
	p->x->finished = 1;
	goOut(p->x);
	drop_body(body);
	// Why it does not go out comes with the answer: there a program looks for it.
	R8(0) = 0;
	return result;
}

// ---- what comes back

T_("[dtor]future-incoming-response") void dropFuture(Part *p) { dropPart(p); }
M_("future-incoming-response.subscribe") int whenAnswer(Part *p) {
	Node *n = make();
	n->next = keep(&p->x->n); n->kind = EXCHANGE;
	return newPollable(n);
}
M_("future-incoming-response.get") void *getAnswer(Part *p) {
	int s = stateOf(p->x);
	R8(0) = s != 0;
	if (s == 0) return result;
	R8(8) = p->used;
	if (p->used) return result;
	p->used = 1;
	R8(16) = s < 0;
	if (s < 0) tellError(-s - 1, 24); else R(24) = new_response(part(p->x));
	return result;
}
T_("[dtor]incoming-response") void dropResponse(Part *p) { dropPart(p); }
M_("incoming-response.status") int answerStatus(Part *p) { return stateOf(p->x); }
M_("incoming-response.headers") int answerHeaders(Part *p) { return newFields(answerFields(p->x->n.file)); }
M_("incoming-response.consume") void *answerBody(Part *p) { R8(0) = p->used; if (!p->used) { p->used = 1; R(4) = new_incoming(part(p->x)); } return result; }
T_("[dtor]incoming-body") void dropIncoming(Part *p) { dropPart(p); }
M_("incoming-body.stream") void *answerStream(Part *p) { R8(0) = p->used; if (!p->used) { p->used = 1; R(4) = newInput(stream(keep(&p->x->n), 0)); } return result; }
T_("[static]incoming-body.finish") int finishIncoming(int body) { drop_incoming(body); return new_trailers(NEW(Part)); }
T_("[dtor]future-trailers") void dropTrailers(Part *p) { leaveRoom(p); }
M_("future-trailers.subscribe") int whenTrailers(Part *p) { return pollable(0); }
M_("future-trailers.get") void *getTrailers(Part *p) { R8(0) = 1; R8(8) = p->used; if (!p->used) { p->used = 1; R8(16) = 0; R8(24) = 0; } return result; }
T_("http-error-code") void *errorOf(Node *n) { R8(0) = n->code >= OF_HTTP; tellError(n->code - OF_HTTP - 1, 8); return result; }

// ---- the side of a server. Nobody can give such a request to a program here, so nobody gets to these.

#define NEVER { __builtin_trap(); }
T_("[dtor]incoming-request") void never0(void *p) NEVER
M_("incoming-request.method") void *never1(void *p) NEVER
M_("incoming-request.path-with-query") void *never2(void *p) NEVER
M_("incoming-request.scheme") void *never3(void *p) NEVER
M_("incoming-request.authority") void *never4(void *p) NEVER
M_("incoming-request.headers") int never5(void *p) NEVER
M_("incoming-request.consume") void *never6(void *p) NEVER
T_("[dtor]response-outparam") void never7(void *p) NEVER
T_("[static]response-outparam.set") void never8(int to, int failed, int a, int b, u64 c, int d, int e, int f, int g) NEVER
T_("[constructor]outgoing-response") int never9(int headers) NEVER
T_("[dtor]outgoing-response") void never10(void *p) NEVER
M_("outgoing-response.status-code") int never11(void *p) NEVER
M_("outgoing-response.set-status-code") int never12(void *p, int code) NEVER
M_("outgoing-response.headers") int never13(void *p) NEVER
M_("outgoing-response.body") void *never14(void *p) NEVER
