// wasi:sockets 0.3 over the functions of Sockets.cs, as a component beside wasi3.c. Here is what needs no system: the states of a socket, what the standard refuses, streams and futures.
#define OLD 0
#define V "@0.3.3"
#include "app.h"
static u64 result[16];
#define R(at) (*(u32 *)((u8 *)result + (at)))
#define R8(at) (*((u8 *)result + (at)))
#define R16(at) (*(u16 *)((u8 *)result + (at)))
#define R64(at) (result[(at) / 8])
#include "threads.h"
#include "room.h"

#define DOOR(name) __attribute__((import_module("app:services/sockets"), import_name(#name))) extern
DOOR(open) int doorOpen(int kind, int family);
DOOR(connect) int doorConnect(int id, const void *to, u32 length);
DOOR(send) int doorSend(int id, const void *from, u32 length, const void *to, u32 toLength);
DOOR(receive) int doorReceive(int id, void *to, u32 room, void *from, u32 fromRoom);
DOOR(shutdown) int doorShutdown(int id, int how);
DOOR(close) int doorClose(int id);
DOOR(lookup) int doorLookup(const void *name, u32 length);
DOOR(addresses) int doorAddresses(int id, void *to, u32 room);
DOOR(bind) int doorBind(int id, const void *at, u32 length);
DOOR(listen) int doorListen(int id, int backlog);
DOOR(accept) int doorAccept(int id);
DOOR(address) int doorAddress(int id, int which, void *to, u32 room);
DOOR(setting) int doorSetting(int id, int which, int value);
// What waits: in a call of the program, and in a thread.
IMPORT("app:services/async-sockets", "[async-lower]ready") u32 readyAside(int id, int what, i64 nanoseconds, int *to);
IMPORT("app:services/async-sockets", "ready") int readySlow(int id, int what, i64 nanoseconds);
enum { NOT_NOW = -1, READS_ = 1, WRITES_ = 2, NOT_THERE = -52 };
static const i64 LONG = 3600000000000, SHORT = 100000000;

#define TYPES "wasi:sockets/types" V
#define NAMES "wasi:sockets/ip-name-lookup" V
#define TCP "[method]tcp-socket."
#define UDP "[method]udp-socket."
#define T_(name) EXPORT(TYPES, name)
#define MINE "[export]" TYPES

// Errors by their places in error-code.
enum { DENIED, NOT_SUPPORTED, ARGUMENT, MEMORY, TIMEOUT, STATE, NOT_BINDABLE, IN_USE, UNREACHABLE, REFUSED, BROKEN, RESET, ABORTED, TOO_LARGE, OTHER };
static int codeOf(int r) {
	switch (-r) {
	case 10013: return DENIED;
	case -NOT_THERE: case 10042: case 10043: case 10044: case 10045: case 10046: case 10047: return NOT_SUPPORTED;
	case 10022: return ARGUMENT;
	case 10024: case 10055: return MEMORY;
	case 10060: return TIMEOUT;
	case 10057: return STATE;
	case 10049: return NOT_BINDABLE;
	case 10048: return IN_USE;
	case 10050: case 10051: case 10064: case 10065: return UNREACHABLE;
	case 10061: return REFUSED;
	case 10058: return BROKEN;
	case 10054: return RESET;
	case 10053: return ABORTED;
	case 10040: return TOO_LARGE;
	default: return OTHER;
	}
}

// ---- sockets

enum { FREE, BOUND, LISTENING, CONNECTING, CONNECTED, CLOSED };
// An address as the door has it: the port, the high byte first, and 4 or 16 bytes, with the number of a network behind 16.
typedef struct { u8 at[22]; } Address;
typedef struct Socket {
	struct Socket *next;
	// The handle of the program and each stream have a share in it.
	int id, users, state, backlog;
	u8 isUdp, six, sends, receives, isNamed;
	// One that listens: the stream of those who come, as long as the program has the other end. And the handle of one that the program did not take yet, with the set where the thread waits for that, and what sweep found there.
	u32 guests, guest, set;
	int took;
	Address own, other;
	int options[8]; // What the program said, or -1: the place is the number of the setting at the door.
} Socket;
static Socket *all;
IMPORT(MINE, "[resource-new]tcp-socket") int newTcp(Socket *s);
IMPORT(MINE, "[resource-drop]tcp-socket") void dropTcp(int handle);
IMPORT(MINE, "[resource-new]udp-socket") int newUdp(Socket *s);

static void shut(Socket *s) { if (s->id) doorClose(s->id); s->id = 0; s->state = CLOSED; }

// Nothing here waits, for sweep uses it in the middle of a call of the program. And wasm-tools 1.264 makes one function of a write that waits and one that does not, so the thread waits at a set.
IMPORT(MINE, "[stream-new-0]" TCP "listen") u64 newGuestsRaw(void);
IMPORT(MINE, "[async-lower][stream-write-0]" TCP "listen") int putGuest(u32 stream, void *from, u32 count);
IMPORT(MINE, "[stream-cancel-write-0]" TCP "listen") int takeGuestBack(u32 stream);
IMPORT(MINE, "[stream-drop-writable-0]" TCP "listen") void endGuests(u32 stream);
IMPORT(MINE, "[stream-drop-readable-0]" TCP "listen") void leaveGuests(u32 stream);
BUILTIN("[waitable-set-wait]") int waitAt(u32 set, u32 *event);
PAIR(newGuests)
enum { NOT_YET = -1, LEFT = 1, TAKEN_BACK = 2 };

// Whether the program let go of the stream of a socket that listens. A write that is taken back says it at once.
static int isLeft(Socket *s) {
	if (!s->guests) return 0;
	if (s->set) join(s->guests, 0);
	int r = s->set ? NOT_YET : putGuest(s->guests, result, 0);
	if (r == NOT_YET) r = takeGuestBack(s->guests);
	if (s->set && r == TAKEN_BACK) { putGuest(s->guests, &s->guest, 1); join(s->guests, s->set); return 0; }
	if (s->set) {
		// The answer for which the thread waits is here now. So something else wakes it: a stream that somebody leaves.
		Pair bell = newGuests();
		putGuest(bell.writes, result, 0); join(bell.writes, s->set); leaveGuests(bell.reads);
		s->took = r; s->set = 0;
	}
	if ((r & 15) != LEFT) return 0;
	s->guests = 0;
	return 1;
}

// A socket that listens is over as soon as the program has neither its handle nor its stream. Its thread sees that a tenth of a second later, so whoever could notice looks before.
static void sweep(void) { for (Socket *s = all; s; s = s->next) if (s->state == LISTENING && s->users == 1 && isLeft(s)) shut(s); }

static u32 lengthOf(Socket *s) { return s->six ? 22 : 6; }
static Socket *newSocket(int id, int isUdp, int six, int state) {
	Socket *s = NEW(Socket);
	s->id = id; s->isUdp = isUdp; s->six = six; s->state = state; s->users = 1; s->backlog = 128;
	for (int i = 0; i < 8; i++) s->options[i] = -1;
	s->next = all; all = s;
	return s;
}
static void letGoOf(Socket *s) {
	if (--s->users) return;
	shut(s);
	Socket **at = &all;
	while (*at != s) at = &(*at)->next;
	*at = s->next;
	leaveRoom(s);
}
T_("[dtor]tcp-socket") void endTcp(Socket *s) { letGoOf(s); }
T_("[dtor]udp-socket") void endUdp(Socket *s) { letGoOf(s); }

// ---- results

static void *fails(int code, int at) { over = 1; R8(0) = 1; R8(at) = code; R8(at + 4) = 0; return result; }
static void *fine(void) { over = 1; R8(0) = 0; return result; }
static void *came(int r) { return r < 0 ? fails(codeOf(r), 4) : fine(); }

static void *create(int isUdp, int six) {
	int id = doorOpen(isUdp ? 2 : 1, six ? 6 : 4);
	if (id < 0) return fails(codeOf(id), 4);
	Socket *s = newSocket(id, isUdp, six, FREE);
	fine();
	R(4) = isUdp ? newUdp(s) : newTcp(s);
	return result;
}
T_("[static]tcp-socket.create") void *createTcp(int six) { return create(0, six); }
T_("[static]udp-socket.create") void *createUdp(int six) { return create(1, six); }

// ---- addresses. The program gives one as a kind and eleven numbers: port, and 4 bytes, or a flow, 8 halves and a number of a network. .NET has no place for the flow.

#define GIVEN int kind, u32 a0, u32 a1, u32 a2, u32 a3, u32 a4, u32 a5, u32 a6, u32 a7, u32 a8, u32 a9, u32 a10
#define TAKEN kind, (u32[]){a0, a1, a2, a3, a4, a5, a6, a7, a8, a9, a10}
static Address addressOf(int six, const u32 *a) {
	Address r = {{a[0] >> 8, a[0]}};
	for (int i = 0; !six && i < 4; i++) r.at[2 + i] = a[1 + i];
	for (int i = 0; six && i < 8; i++) { r.at[2 + 2 * i] = a[2 + i] >> 8; r.at[3 + 2 * i] = a[2 + i]; }
	for (int i = 0; six && i < 4; i++) r.at[18 + i] = a[10] >> (24 - 8 * i);
	return r;
}
static int sameBytes(const u8 *a, const u8 *b, u32 length) { while (length--) if (*a++ != *b++) return 0; return 1; }
static int isNobody(Socket *s, const Address *a) { for (u32 i = 2; i < (s->six ? 18 : 6); i++) if (a->at[i]) return 0; return 1; }
static int portOf(const Address *a) { return a->at[0] << 8 | a->at[1]; }
// Whether it is one for this socket, and that of one machine: no group, not everybody, and no address of version 4 in one of version 6.
static int fits(Socket *s, int kind, const Address *a) {
	if (kind != s->six) return 0;
	const u8 *b = a->at + 2;
	if (!kind) return s->isUdp || b[0] < 224;
	for (int i = 0; i < 10; i++) if (b[i]) return s->isUdp || b[0] != 255;
	return b[10] != 255 || b[11] != 255;
}
// For a result: a kind and a record behind it.
static void *tell(const Address *a, int six, u8 *to) {
	const u8 *b = a->at;
	__builtin_memset(to, 0, 32);
	to[0] = six;
	*(u16 *)(to + 4) = portOf(a);
	if (!six) __builtin_memcpy(to + 6, b + 2, 4);
	else {
		for (int i = 0; i < 8; i++) *(u16 *)(to + 12 + 2 * i) = b[2 + 2 * i] << 8 | b[3 + 2 * i];
		*(u32 *)(to + 28) = b[18] << 24 | b[19] << 16 | b[20] << 8 | b[21];
	}
	return to;
}
static void *getAddress(Socket *s, int which, int is) {
	Address a;
	if (!is) return fails(STATE, 4);
	int r = doorAddress(s->id, which, &a, sizeof(Address));
	if (r < 0) return fails(codeOf(r), 4);
	tell(&a, s->six, (u8 *)result + 4);
	return fine();
}
#define HAS_PLACE(s) ((s)->state != FREE && (s)->state != CLOSED)
T_(TCP "get-local-address") void *tcpOwn(Socket *s) { return getAddress(s, 0, HAS_PLACE(s)); }
T_(TCP "get-remote-address") void *tcpOther(Socket *s) { return getAddress(s, 1, s->state == CONNECTED); }
T_(UDP "get-local-address") void *udpOwn(Socket *s) { return getAddress(s, 0, HAS_PLACE(s)); }
T_(UDP "get-remote-address") void *udpOther(Socket *s) { return getAddress(s, 1, s->state == CONNECTED); }
T_(TCP "get-is-listening") int isListening(Socket *s) { return s->state == LISTENING; }
T_(TCP "get-address-family") int tcpFamily(Socket *s) { return s->six; }
T_(UDP "get-address-family") int udpFamily(Socket *s) { return s->six; }

static int bindTo(Socket *s, const Address *a) {
	// On Linux .NET lets two sockets of TCP have one place as long as none listens, because the system shall not keep a place for some minutes after its last connection.
	sweep();
	for (Socket *o = all; portOf(a) && o; o = o->next)
		if (o->isNamed && o->id && o->isUdp == s->isUdp && o->six == s->six && portOf(&o->own) == portOf(a) && (isNobody(s, a) || isNobody(o, &o->own) || sameBytes(o->own.at, a->at, 18))) return -10048;
	int r = doorBind(s->id, a, lengthOf(s));
	if (r < 0) return r;
	s->isNamed = 1; s->state = BOUND;
	doorAddress(s->id, 0, &s->own, sizeof(Address));
	return 0;
}
static void *bind(Socket *s, int kind, const u32 *numbers) {
	Address a = addressOf(kind, numbers);
	return s->state != FREE ? fails(STATE, 4) : !fits(s, kind, &a) ? fails(ARGUMENT, 4) : came(bindTo(s, &a));
}
T_(TCP "bind") void *tcpBind(Socket *s, GIVEN) { return bind(s, TAKEN); }
T_(UDP "bind") void *udpBind(Socket *s, GIVEN) { return bind(s, TAKEN); }

// ---- calls that wait

typedef struct Task {
	Socket *s;
	// Does what it can. 1: it is done and the program has the result. 0: it goes on when the app is ready.
	int (*step)(struct Task *t);
	int id, what, out, length;
	u32 call, set;
	u8 *data;
	Address to;
	u8 hasTo;
} Task;

static void end(Task *t) {
	if (t->set) dropSet(t->set);
	if (!t->s) doorClose(t->id);
	leaveRoom(t->data); leaveRoom(t);
}
static u32 go(Task *t) {
	while (!t->step(t)) {
		u32 call = readyAside(t->id, t->what, LONG, &t->out);
		if ((call & 15) == RETURNED) continue;
		if (!t->set) t->set = newSet();
		t->call = call >> 4;
		join(t->call, t->set);
		keepIt((u32)t);
		return WAIT | t->set << 4;
	}
	end(t);
	return DONE;
}
static u32 goOn(int event) {
	Task *t = (Task *)kept();
	join(t->call, 0);
	if (event == CANCEL) {
		cancelCall(t->call);
		// Half a connection is none.
		if (t->s && t->s->state == CONNECTING) shut(t->s);
		cancelled();
	}
	dropCall(t->call);
	if (event != CANCEL) return go(t);
	end(t);
	return DONE;
}
#define ASYNC(of, name) __attribute__((export_name("[async-lift]" of "#" name)))
#define CALLBACK(of, name, f) __attribute__((export_name("[callback][async-lift]" of "#" name))) u32 f(int event, u32 a, u32 b) { return goOn(event); }

IMPORT(MINE, "[task-return]" TCP "connect") void returnConnect(int failed, int code, int has, u32 text, u32 length);
static int connectStep(Task *t) {
	Socket *s = t->s;
	int r;
	if (s->state != CONNECTING) {
		if (s->state != FREE && s->state != BOUND) { returnConnect(1, STATE, 0, 0, 0); return 1; }
		if (!t->length || isNobody(s, &t->to) || !portOf(&t->to)) { returnConnect(1, ARGUMENT, 0, 0, 0); return 1; }
		sweep();
		s->state = CONNECTING;
		r = doorConnect(s->id, &t->to, lengthOf(s));
		if (r == NOT_NOW) { t->what = WRITES_; return 0; }
	} else if ((r = t->out) == 0) return 0;
	if (r < 0) shut(s); else s->state = CONNECTED;
	returnConnect(r < 0, codeOf(r), 0, 0, 0);
	return 1;
}
ASYNC(TYPES, TCP "connect") u32 tcpConnect(Socket *s, GIVEN) {
	Task *t = NEW(Task);
	t->s = s; t->id = s->id; t->step = connectStep; t->to = addressOf(kind, (u32[]){a0, a1, a2, a3, a4, a5, a6, a7, a8, a9, a10}); t->length = fits(s, kind, &t->to);
	return go(t);
}
CALLBACK(TYPES, TCP "connect", tcpConnectMore)

// ---- packets of UDP

T_(UDP "connect") void *udpConnect(Socket *s, GIVEN) {
	Address a = addressOf(kind, (u32[]){a0, a1, a2, a3, a4, a5, a6, a7, a8, a9, a10});
	if (!fits(s, kind, &a) || isNobody(s, &a) || !portOf(&a)) return fails(ARGUMENT, 4);
	int r = doorConnect(s->id, &a, lengthOf(s));
	if (r < 0) return came(r);
	s->state = CONNECTED; s->other = a;
	return fine();
}
// .NET cannot take a connection of UDP back, so another socket takes this place.
T_(UDP "disconnect") void *udpDisconnect(Socket *s) {
	Address own = {{0}};
	if (s->state != CONNECTED) return fails(STATE, 4);
	doorAddress(s->id, 0, &own, sizeof(Address));
	// A place that the system chose was for this way only. Its port stays.
	if (!s->isNamed) __builtin_memset(own.at + 2, 0, 20);
	shut(s);
	int r = doorOpen(2, s->six ? 6 : 4);
	if (r < 0) return came(r);
	s->id = r; s->state = BOUND;
	for (int i = 1; i < 8; i++) if (s->options[i] >= 0) doorSetting(s->id, i, s->options[i]);
	return came(doorBind(s->id, &own, lengthOf(s)));
}

IMPORT(MINE, "[task-return]" UDP "send") void returnSend(int failed, int code, int has, u32 text, u32 length);
static int sendStep(Task *t) {
	Socket *s = t->s;
	int r = doorSend(s->id, t->data, t->length, &t->to, t->hasTo ? lengthOf(s) : 0);
	if (r == NOT_NOW) { t->what = WRITES_; return 0; }
	if (r >= 0 && s->state == FREE) s->state = BOUND;
	returnSend(r < 0, r == -10054 ? UNREACHABLE : codeOf(r), 0, 0, 0);
	return 1;
}
ASYNC(TYPES, UDP "send") u32 udpSend(Socket *s, const u8 *data, u32 length, int has, GIVEN) {
	Address a = addressOf(kind, (u32[]){a0, a1, a2, a3, a4, a5, a6, a7, a8, a9, a10});
	int isOn = s->state == CONNECTED, wrong = -1;
	if (!has) wrong = isOn ? -1 : ARGUMENT;
	else if (!fits(s, kind, &a) || isNobody(s, &a) || (isOn && !sameBytes(a.at, s->other.at, lengthOf(s)))) wrong = ARGUMENT;
	// The official tests want this one.
	else if (!portOf(&a)) wrong = NOT_BINDABLE;
	if (s->state == CLOSED) wrong = STATE;
	over = 1;
	if (wrong >= 0) { returnSend(1, wrong, 0, 0, 0); return DONE; }
	Task *t = NEW(Task);
	t->s = s; t->id = s->id; t->step = sendStep; t->hasTo = has && !isOn; t->to = a; t->length = length;
	__builtin_memcpy(t->data = room(length), data, length);
	return go(t);
}
CALLBACK(TYPES, UDP "send", udpSendMore)

// The place for a packet, until the program has it.
static u8 *packet;
#define PLACE u32 b0, u32 b1, u32 b2, u32 b3, u32 b4, u32 b5, u32 b6, u32 b7, u32 b8, u32 b9, u32 b10
IMPORT(MINE, "[task-return]" UDP "receive") void returnReceive(int failed, u32 at, u32 length, int kind, PLACE);
static void failReceive(int code) { returnReceive(1, code, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0); }
static int receiveStep(Task *t) {
	Socket *s = t->s;
	Address from = {{0}};
	if (!packet) packet = grow(1);
	int r = doorReceive(s->id, packet, 1 << 16, &from, sizeof from);
	if (r == NOT_NOW) { t->what = READS_; return 0; }
	if (r < 0) { failReceive(r == -10054 ? UNREACHABLE : codeOf(r)); return 1; }
	const u8 *b = from.at;
	#define HALF(i) (b[2 + 2 * (i)] << 8 | b[3 + 2 * (i)])
	if (!s->six) returnReceive(0, (u32)packet, r, 0, portOf(&from), b[2], b[3], b[4], b[5], 0, 0, 0, 0, 0, 0);
	else returnReceive(0, (u32)packet, r, 1, portOf(&from), 0, HALF(0), HALF(1), HALF(2), HALF(3), HALF(4), HALF(5), HALF(6), HALF(7), b[18] << 24 | b[19] << 16 | b[20] << 8 | b[21]);
	return 1;
}
ASYNC(TYPES, UDP "receive") u32 udpReceive(Socket *s) {
	if (!HAS_PLACE(s)) { failReceive(STATE); return DONE; }
	Task *t = NEW(Task);
	t->s = s; t->id = s->id; t->step = receiveStep;
	return go(t);
}
CALLBACK(TYPES, UDP "receive", udpReceiveMore)

// ---- names

IMPORT("[export]" NAMES, "[task-return]resolve-addresses") void returnNames(int failed, u32 at, u32 length, u32 text, u32 textLength);
enum { MOST = 64 };
static int namesStep(Task *t) {
	u8 got[MOST * 23];
	// One of the list: a kind, and behind two bytes 4 bytes or 8 halves.
	static u16 list[MOST][9];
	int r = doorAddresses(t->id, got, sizeof got), count = 0;
	if (r == NOT_NOW) { t->what = READS_; return 0; }
	for (int at = 0; at < r; at += got[at] + 1, count++) {
		const u8 *b = got + at + 3;
		*(u8 *)list[count] = got[at] == 22;
		if (got[at] == 6) __builtin_memcpy(&list[count][1], b, 4);
		else for (int i = 0; i < 8; i++) list[count][1 + i] = b[2 * i] << 8 | b[2 * i + 1];
	}
	if (count) returnNames(0, (u32)list, count, 0, 0);
	else returnNames(1, r == -10013 ? 0 : r == -10022 ? 1 : r == 0 || r == -11001 || r == -11004 ? 2 : r == -11002 ? 3 : r == -11003 ? 4 : 5, 0, 0, 0);
	return 1;
}
ASYNC(NAMES, "resolve-addresses") u32 resolve(const u8 *name, u32 length) {
	// .NET takes no name for this machine.
	int id = length ? doorLookup(name, length) : -10022;
	over = 1;
	if (id < 0) { returnNames(1, id == -10013 || id == NOT_THERE ? 0 : id == -10022 ? 1 : 5, 0, 0, 0); return DONE; }
	Task *t = NEW(Task);
	t->id = id; t->step = namesStep;
	return go(t);
}
CALLBACK(NAMES, "resolve-addresses", resolveMore)

// ---- streams: each has a thread, which waits for the program and for the app

IMPORT(MINE, "[stream-new-0]" TCP "receive") u64 newBytesRaw(void);
IMPORT(MINE, "[stream-write-0]" TCP "receive") int putBytes(u32 stream, void *from, u32 count);
IMPORT(MINE, "[stream-drop-writable-0]" TCP "receive") void endBytes(u32 stream);
IMPORT(MINE, "[stream-read-0]" TCP "send") int getBytes(u32 stream, void *to, u32 count);
IMPORT(MINE, "[stream-drop-readable-0]" TCP "send") void leaveBytes(u32 stream);
IMPORT(MINE, "[future-new-1]" TCP "send") u64 newEndRaw(void);
IMPORT(MINE, "[future-write-1]" TCP "send") int putEnd(u32 future, void *from);
IMPORT(MINE, "[future-drop-writable-1]" TCP "send") void leaveEnd(u32 future);
PAIR(newBytes) PAIR(newEnd)

enum { STACK = 2048, PAGE = (1 << 16) - 8, ROOM = PAGE - STACK };
#define BUFFER(f) ((u8 *)(f) + STACK)
typedef struct { Socket *s; u32 stream, end, said[5]; } Flow;
// Waits aside for the app.
#define READY(what, time) ASIDE(readySlow(f->s->id, what, time))

static Flow *flow(Socket *s, u32 stream, u32 end, u32 size, void (*work)(void *)) {
	Flow *f = room(size);
	*f = (Flow){.s = s, .stream = stream, .end = end};
	if (s) s->users++;
	later(newThread(work, f));
	return f;
}
// Says how it ended, in the form of a result. The socket goes before, for the program may never ask.
static void finish(Flow *f, int code) {
	int aside;
	if (f->s) letGoOf(f->s);
	if (f->end) {
		f->said[0] = code >= 0; f->said[1] = code; f->said[2] = 0;
		ASIDE(putEnd(f->end, f->said));
		leaveEnd(f->end);
	}
	leaveRoom(f);
}
#define THREAD(name, work) static void name(void *f) { stack((u8 *)f + STACK); work(f); stack(&__stack_high); }

static __attribute__((noinline)) void refuse(Flow *f) { finish(f, STATE); }
THREAD(refuseThread, refuse)

static __attribute__((noinline)) void sendAll(Flow *f) {
	int aside, r = 0, said = 0;
	while (r >= 0 && (said & 15) == 0) {
		said = ASIDE(getBytes(f->stream, BUFFER(f), ROOM));
		for (u32 done = 0, count = (u32)said >> 4; done < count && r >= 0; done += r) {
			r = doorSend(f->s->id, BUFFER(f) + done, count - done, 0, 0);
			if (r == NOT_NOW && (r = READY(WRITES_, LONG)) > 0) r = 0;
		}
	}
	leaveBytes(f->stream);
	if (r >= 0) doorShutdown(f->s->id, 1);
	finish(f, r < 0 ? codeOf(r) : -1);
}
THREAD(sendThread, sendAll)
T_(TCP "send") u32 tcpSend(Socket *s, u32 stream) {
	Pair end = newEnd();
	if (s->state != CONNECTED || s->sends) { leaveBytes(stream); flow(0, 0, end.writes, STACK, refuseThread); }
	else { s->sends = 1; flow(s, stream, end.writes, PAGE, sendThread); }
	return end.reads;
}

static __attribute__((noinline)) void receiveAll(Flow *f) {
	int aside, r = 1, said = 0;
	// Writing nothing waits until somebody wants to read. While the app waits for bytes nobody says that the program went away, so this looks from time to time.
	while (r > 0 && (said = ASIDE(putBytes(f->stream, BUFFER(f), 0)) & 15) == 0) {
		r = doorReceive(f->s->id, BUFFER(f), ROOM, 0, 0);
		if (r == NOT_NOW) { r = READY(READS_, SHORT); if (r == 0) r = 1; continue; }
		for (int done = 0; done < r && (said & 15) == 0; done += (u32)said >> 4) said = ASIDE(putBytes(f->stream, BUFFER(f) + done, r - done));
		if (said & 15) break;
	}
	if (said & 15) { doorShutdown(f->s->id, 0); r = 0; }
	endBytes(f->stream);
	finish(f, r < 0 ? codeOf(r) : -1);
}
THREAD(receiveThread, receiveAll)
T_(TCP "receive") void *tcpReceive(Socket *s) {
	Pair stream = newBytes(), end = newEnd();
	if (s->state != CONNECTED || s->receives) { endBytes(stream.writes); flow(0, 0, end.writes, STACK, refuseThread); }
	else { s->receives = 1; flow(s, stream.writes, end.writes, PAGE, receiveThread); }
	over = 1; R(0) = stream.reads; R(4) = end.reads;
	return result;
}

// Gives the program one that came, and waits until it took it.
static __attribute__((noinline)) void letIn(Flow *f, Socket *one) {
	Socket *s = f->s;
	int aside;
	s->guest = newTcp(one);
	int took = putGuest(s->guests, &s->guest, 1);
	if (took == NOT_YET) {
		u32 set = s->set = newSet();
		join(s->guests, set);
		ASIDE(waitAt(set, f->said));
		join(f->said[0], 0);
		dropSet(set);
		if (s->set) { took = f->said[1]; s->set = 0; } else { took = s->took; endGuests(f->said[0]); }
	}
	// It can take one and leave the stream before this goes on. A write would be an error then.
	if ((took & 15) == LEFT) s->guests = 0;
	if (took >> 4 == 0) dropTcp(s->guest);
}
static __attribute__((noinline)) void acceptAll(Flow *f) {
	int aside, wrong = 0;
	// sweep may have closed it.
	while (wrong < 100 && f->s->guests && !isLeft(f->s)) {
		int r = doorAccept(f->s->id);
		if (r > 0) {
			Socket *s = newSocket(r, 0, f->s->six, CONNECTED);
			__builtin_memcpy(s->options, f->s->options, sizeof s->options);
			wrong = 0;
			letIn(f, s);
		} else if (r == NOT_NOW) READY(READS_, SHORT);
		// One that gave up before it was let in is no reason to end, and too many at once are none either. Nobody can write here, so this only waits.
		else { if (r != -10024) wrong++; READY(WRITES_, SHORT); }
	}
	// Its number goes to another stream.
	f->s->guests = 0;
	endGuests(f->stream);
	finish(f, -1);
}
THREAD(acceptThread, acceptAll)
T_(TCP "listen") void *tcpListen(Socket *s) {
	Address any = {{0}};
	if (s->state != FREE && s->state != BOUND) return fails(STATE, 4);
	int r = s->state == FREE ? bindTo(s, &any) : 0;
	if (r == 0) r = doorListen(s->id, s->backlog);
	if (r < 0) return came(r);
	s->state = LISTENING;
	Pair guests = newGuests();
	s->guests = guests.writes;
	flow(s, guests.writes, 0, STACK + 8, acceptThread);
	fine();
	R(4) = guests.reads;
	return result;
}

// ---- options. What the program said is what it reads: a phone may round it. Unity's library knows neither the three times of keep-alive nor the hops of version 6, and then the system keeps its own.

enum { KEEP = 1, IDLE, INTERVAL, COUNT, HOPS, SENDS, RECEIVES };
static const i64 SECOND = 1000000000;
static void *set(Socket *s, int which, u64 value, u32 most) {
	if (!value && which != KEEP) return fails(ARGUMENT, 4);
	if (s->state == CLOSED) return fails(STATE, 4);
	s->options[which] = value > most ? most : value;
	int r = doorSetting(s->id, which, s->options[which]);
	return r == -10042 ? fine() : came(r);
}
static int get(Socket *s, int which, int usual) {
	if (s->options[which] >= 0) return s->options[which];
	int r = doorSetting(s->id, which, -1);
	return r < 0 ? usual : r;
}
static void *tell32(Socket *s, int which, int usual) { if (s->state == CLOSED) return fails(STATE, 4); R(4) = get(s, which, usual); return fine(); }
static void *tell64(Socket *s, int which, int usual, i64 unit) { if (s->state == CLOSED) return fails(STATE, 8); R64(8) = get(s, which, usual) * unit; return fine(); }
static u64 seconds(u64 time) { return time / SECOND + (time % SECOND != 0); }
enum { MOST_TIME = 32767, MOST_COUNT = 127, MOST_BYTES = 1 << 30 };

T_(TCP "set-listen-backlog-size") void *setBacklog(Socket *s, u64 value) {
	if (!value) return fails(ARGUMENT, 4);
	if (s->state == CONNECTING || s->state == CONNECTED || s->state == CLOSED) return fails(STATE, 4);
	s->backlog = value > 4096 ? 4096 : value;
	if (s->state == LISTENING) doorListen(s->id, s->backlog);
	return fine();
}
T_(TCP "get-keep-alive-enabled") void *getKeep(Socket *s) { return tell32(s, KEEP, 0); }
T_(TCP "set-keep-alive-enabled") void *setKeep(Socket *s, int is) { return set(s, KEEP, is, 1); }
T_(TCP "get-keep-alive-idle-time") void *getIdle(Socket *s) { return tell64(s, IDLE, 7200, SECOND); }
T_(TCP "set-keep-alive-idle-time") void *setIdle(Socket *s, u64 time) { return set(s, IDLE, seconds(time), MOST_TIME); }
T_(TCP "get-keep-alive-interval") void *getInterval(Socket *s) { return tell64(s, INTERVAL, 75, SECOND); }
T_(TCP "set-keep-alive-interval") void *setInterval(Socket *s, u64 time) { return set(s, INTERVAL, seconds(time), MOST_TIME); }
T_(TCP "get-keep-alive-count") void *getCount(Socket *s) { return tell32(s, COUNT, 9); }
T_(TCP "set-keep-alive-count") void *setCount(Socket *s, u32 count) { return set(s, COUNT, count, MOST_COUNT); }
T_(TCP "get-hop-limit") void *getHops(Socket *s) { return tell32(s, HOPS, 64); }
T_(TCP "set-hop-limit") void *setHops(Socket *s, int hops) { return set(s, HOPS, hops, 255); }
T_(UDP "get-unicast-hop-limit") void *getHopsUdp(Socket *s) { return tell32(s, HOPS, 64); }
T_(UDP "set-unicast-hop-limit") void *setHopsUdp(Socket *s, int hops) { return set(s, HOPS, hops, 255); }
#define BUFFERS(of, k) \
	T_(of "get-receive-buffer-size") void *getReceives##k(Socket *s) { return tell64(s, RECEIVES, 65536, 1); } \
	T_(of "set-receive-buffer-size") void *setReceives##k(Socket *s, u64 value) { return set(s, RECEIVES, value, MOST_BYTES); } \
	T_(of "get-send-buffer-size") void *getSends##k(Socket *s) { return tell64(s, SENDS, 65536, 1); } \
	T_(of "set-send-buffer-size") void *setSends##k(Socket *s, u64 value) { return set(s, SENDS, value, MOST_BYTES); }
BUFFERS(TCP, 1)
BUFFERS(UDP, 2)
