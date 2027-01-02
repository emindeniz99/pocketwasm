// What the plugins for wasi:http 0.2 and 0.3 share: headers, the parts of a request, and the functions of WasiHttp.cs.
#define HTTPIN(name) __attribute__((import_module("app:services/http"), import_name(#name))) extern
HTTPIN(open) int httpOpen_(void);
HTTPIN(write) int httpWrite(int id, const void *from, u32 length);
HTTPIN(send) int httpSend(int id, const void *head, u32 length, i64 nanoseconds, int body);
HTTPIN(state) int httpState(int id);
HTTPIN(read) int httpRead(int id, int what, u32 from, void *to, u32 room);
HTTPIN(close) void httpClose(int id);
// The answer as it comes, when the app can do that: it is one of 2027-01-02 or later. Another one gives -52, and then read never says NONE, for the answer is whole.
HTTPIN(stream) int httpStream(int id, i64 nanoseconds);
// An app that cannot ask servers answers with -52, as for each function that it has not: denied.
static int httpOpen(void) { int id = httpOpen_(); return id == -52 ? -16 : id; }

#define HTTP "wasi:http/types" V
#define T_(name) EXPORT(HTTP, name)
#define M_(name) EXPORT(HTTP, "[method]" name)

// Errors of the interface by their place there. C# says them as numbers below 0, less one.
enum { CLOSED_ = 7, WRITE_TIME = 10, DENIED = 15, PROTOCOL = 35 };

// ---- memory that lives longer than a call: pieces of 16, 32, 64 ... bytes, and a list of the free ones of each size

typedef struct Room { struct Room *next; u32 size, pad; } Room;
static Room *freeRooms[28];
static u8 *chunk;
static u32 chunkLeft;

static void *room(u32 bytes) {
	int k = 4;
	while (k < 27 && (1u << k) < bytes + 8) k++;
	if (k == 27) __builtin_trap();
	Room *r = freeRooms[k];
	if (r) { freeRooms[k] = r->next; return &r->size + 1; }
	u8 *at;
	if (k >= 16) at = grow(1 << (k - 16));
	else {
		if (chunkLeft < 1u << k) { chunk = grow(1); chunkLeft = 1 << 16; }
		at = chunk; chunk += 1 << k; chunkLeft -= 1 << k;
	}
	((u32 *)at)[1] = k;
	return at + 8;
}
static void leaveRoom(void *p) {
	if (!p) return;
	Room *r = (Room *)((u8 *)p - 8);
	u32 k = r->size;
	r->next = freeRooms[k]; freeRooms[k] = r;
}
#define NEW(type) ((type *)__builtin_memset(room(sizeof(type)), 0, sizeof(type)))

typedef struct { u8 *at; u32 length; } Text;
static void setText(Text *t, const u8 *from, u32 length) {
	u8 *to = 0;
	if (length) __builtin_memcpy(to = room(length), from, length);
	leaveRoom(t->at);
	*t = (Text){to, length};
}
static u8 lower(u8 c) { return c >= 'A' && c <= 'Z' ? c + 32 : c; }
static int same(const u8 *a, const u8 *b, u32 length) { while (length--) if (lower(*a++) != lower(*b++)) return 0; return 1; }
#define IS(text, length, word) ((length) == sizeof(word) - 1 && same(text, (const u8 *)(word), length))

static int isLetter(u8 c) { c = lower(c); return c >= 'a' && c <= 'z'; }
static int isDigit(u8 c) { return c >= '0' && c <= '9'; }
static int among(u8 c, const char *these) { for (; *these; these++) if (c == (u8)*these) return 1; return 0; }
static int isToken(const u8 *s, u32 length) {
	if (length == 0) return 0;
	for (; length--; s++) if (!isLetter(*s) && !isDigit(*s) && !among(*s, "!#$%&'*+-.^_`|~")) return 0;
	return 1;
}

// ---- headers: one piece of memory with the lengths of a name and its value, and then both. A name keeps the letters of the first time.

typedef struct { u8 *at; u32 length, room; int fixed; } Fields;
typedef struct { u32 name, value; u8 text[]; } Field;
typedef struct { const u8 *name; u32 nameLength; const u8 *value; u32 valueLength; } Pair4;
enum { MOST_FIELDS = 1 << 16, SYNTAX = 0, FORBIDDEN = 1, IMMUTABLE = 2, TOO_LONG = 3 };
IMPORT("[export]" HTTP, "[resource-new]fields") int newFields(Fields *f);
IMPORT("[export]" HTTP, "[resource-rep]fields") Fields *fieldsOf(int handle);
IMPORT("[export]" HTTP, "[resource-drop]fields") void dropFieldsHandle(int handle);

static u32 sizeOf(Field *f) { return (8 + f->name + f->value + 3) & -4; }
#define EACH(f, one) (u8 *p_ = (f)->at; p_ < (f)->at + (f)->length && ((one) = (Field *)p_); p_ += sizeOf(one))

static void freeFields(Fields *f) { if (f) { leaveRoom(f->at); leaveRoom(f); } }
static Fields *copyFields(Fields *f, int fixed) {
	Fields *r = NEW(Fields);
	if (f->length) __builtin_memcpy(r->at = room(f->length), f->at, f->length);
	r->length = r->room = f->length; r->fixed = fixed;
	return r;
}
// Those that somebody gives away: the handle is gone behind this.
static Fields *takeFields(int handle) {
	Fields *f = fieldsOf(handle), *r = NEW(Fields);
	*r = *f; r->fixed = 1;
	f->at = 0; f->length = 0;
	dropFieldsHandle(handle);
	return r;
}
static Field *find(Fields *f, const u8 *name, u32 length) {
	Field *one;
	for EACH(f, one) if (one->name == length && same(one->text, name, length)) return one;
	return 0;
}
static int add(Fields *f, const u8 *name, u32 length, const u8 *value, u32 valueLength) {
	u32 more = (8 + length + valueLength + 3) & -4;
	if (length > MOST_FIELDS || valueLength > MOST_FIELDS || f->length + more > MOST_FIELDS) return TOO_LONG;
	Field *before = find(f, name, length);
	if (f->length + more > f->room) {
		u32 want = 2 * (f->length + more);
		u8 *to = room(want);
		if (f->length) __builtin_memcpy(to, f->at, f->length);
		if (before) before = (Field *)(to + ((u8 *)before - f->at));
		leaveRoom(f->at);
		f->at = to; f->room = want;
	}
	Field *one = (Field *)(f->at + f->length);
	one->name = length; one->value = valueLength;
	__builtin_memcpy(one->text, before ? before->text : name, length);
	__builtin_memcpy(one->text + length, value, valueLength);
	f->length += more;
	return -1;
}
static void removeAll(Fields *f, const u8 *name, u32 length) {
	u32 to = 0;
	for (u32 from = 0; from < f->length;) {
		Field *one = (Field *)(f->at + from);
		u32 size = sizeOf(one);
		if (one->name != length || !same(one->text, name, length)) { __builtin_memmove(f->at + to, one, size); to += size; }
		from += size;
	}
	f->length = to;
}
// Why a name cannot be there, or -1. What belongs to the connection is not the program's.
static int wrongName(const u8 *name, u32 length) {
	if (!isToken(name, length)) return SYNTAX;
	return IS(name, length, "connection") || IS(name, length, "host") || IS(name, length, "http2-settings") || IS(name, length, "keep-alive")
		|| IS(name, length, "proxy-authenticate") || IS(name, length, "proxy-authorization") || IS(name, length, "proxy-connection") || IS(name, length, "te")
		|| IS(name, length, "trailer") || IS(name, length, "transfer-encoding") || IS(name, length, "upgrade") ? FORBIDDEN : -1;
}
static int wrongValue(const u8 *s, u32 length) {
	for (; length--; s++) if ((*s < ' ' && *s != '\t') || *s == 127) return SYNTAX;
	return -1;
}
static int change_(Fields *f, const u8 *name, u32 length) { return f->fixed ? IMMUTABLE : wrongName(name, length); }

// A result of nothing, or a header-error. 0.2 has no name for "too long".
static void *fieldsSaid(int e) {
#if OLD
	if (e == TOO_LONG) __builtin_trap();
#endif
	over = 1; R8(0) = e >= 0; if (e >= 0) R8(VOID) = e;
	return result;
}
static void *fieldsOr(int e, Fields *f) {
#if OLD
	if (e == TOO_LONG) __builtin_trap();
#endif
	over = 1; R8(0) = e >= 0;
	if (e >= 0) { R8(4) = e; freeFields(f); } else R(4) = newFields(f);
	return result;
}

T_("[constructor]fields") int makeFields(void) { over = 1; return newFields(NEW(Fields)); }
T_("[dtor]fields") void dropFields(Fields *f) { freeFields(f); }
T_("[static]fields.from-list") void *fromList(Pair4 *all, u32 count) {
	Fields *f = NEW(Fields);
	int e = -1;
	for (; e < 0 && count--; all++) {
		e = wrongName(all->name, all->nameLength);
		if (e < 0) e = wrongValue(all->value, all->valueLength);
		if (e < 0) e = add(f, all->name, all->nameLength, all->value, all->valueLength);
	}
	return fieldsOr(e, f);
}
M_("fields.has") int hasField(Fields *f, u8 *name, u32 length) { over = 1; return find(f, name, length) != 0; }
// All values of a name, behind each other and first where they stand. at: where the list goes.
static void values(Fields *f, u8 *name, u32 length, int at) {
	Field *one;
	u32 count = 0, bytes = 0;
	for EACH(f, one) if (one->name == length && same(one->text, name, length)) { count++; bytes += one->value; }
	// The name stands in the memory of this call, so take before it is free.
	u32 *all = take(count * 8 + bytes, 4), *to = all;
	u8 *b = (u8 *)(all + 2 * count);
	for EACH(f, one) if (one->name == length && same(one->text, name, length)) {
		__builtin_memcpy(b, one->text + one->name, one->value);
		*to++ = (u32)b; *to++ = one->value; b += one->value;
	}
	over = 1;
	R(at) = (u32)all; R(at + 4) = count;
}
M_("fields.get") void *getField(Fields *f, u8 *name, u32 length) { values(f, name, length, 0); return result; }
M_("fields.set") void *setField(Fields *f, u8 *name, u32 length, Text *all, u32 count) {
	int e = change_(f, name, length);
	for (u32 i = 0; e < 0 && i < count; i++) e = wrongValue(all[i].at, all[i].length);
	if (e < 0) {
		removeAll(f, name, length);
		for (u32 i = 0; e < 0 && i < count; i++) e = add(f, name, length, all[i].at, all[i].length);
	}
	return fieldsSaid(e);
}
M_("fields.delete") void *deleteField(Fields *f, u8 *name, u32 length) {
	int e = change_(f, name, length);
	if (e < 0) removeAll(f, name, length);
	return fieldsSaid(e);
}
M_("fields.append") void *appendField(Fields *f, u8 *name, u32 length, u8 *value, u32 valueLength) {
	int e = change_(f, name, length);
	if (e < 0) e = wrongValue(value, valueLength);
	if (e < 0) e = add(f, name, length, value, valueLength);
	return fieldsSaid(e);
}
M_("fields.clone") int cloneFields(Fields *f) { return newFields(copyFields(f, 0)); }
static void *entries(Fields *f) {
	Field *one;
	u32 count = 0;
	for EACH(f, one) count++;
	Pair4 *all = give(count * sizeof(Pair4) + f->length, 4), *to = all;
	u8 *b = (u8 *)(all + count);
	if (f->length) __builtin_memcpy(b, f->at, f->length);
	for (u32 at = 0; at < f->length; at += sizeOf(one), to++) { one = (Field *)(b + at); *to = (Pair4){one->text, one->name, one->text + one->name, one->value}; }
	R(0) = (u32)all; R(4) = count;
	return result;
}

// ---- the parts of a request that are text. kind: the place in the variant, whose last one has a text; -1 when there is nothing.

typedef struct { int method, scheme, hasPath, hasAuthority; Text methodText, schemeText, path, authority; } Line;
static const char *const methods[] = {"GET", "HEAD", "POST", "PUT", "DELETE", "CONNECT", "OPTIONS", "TRACE", "PATCH"};
enum { OTHER_METHOD = 9, HTTP_ = 0, HTTPS_ = 1, OTHER_SCHEME = 2 };
static int equal(const u8 *text, u32 length, const char *word) { while (length && *text == (u8)*word) { text++; word++; length--; } return !length && !*word; }
static u32 lengthOf(const char *s) { u32 n = 0; while (s[n]) n++; return n; }

static void clearLine(Line *l) { leaveRoom(l->methodText.at); leaveRoom(l->schemeText.at); leaveRoom(l->path.at); leaveRoom(l->authority.at); }
static int setMethod(Line *l, int kind, u8 *text, u32 length) {
	over = 1;
	if (kind == OTHER_METHOD) {
		if (!isToken(text, length)) return 1;
		for (int i = 0; i < OTHER_METHOD; i++) if (equal(text, length, methods[i])) kind = i;
		if (kind == OTHER_METHOD) setText(&l->methodText, text, length);
	}
	l->method = kind;
	return 0;
}
static int setScheme(Line *l, int has, int kind, u8 *text, u32 length) {
	over = 1;
	if (has && kind == OTHER_SCHEME) {
		if (length == 0 || !isLetter(*text)) return 1;
		for (u32 i = 0; i < length; i++) if (!isLetter(text[i]) && !isDigit(text[i]) && !among(text[i], "+-.")) return 1;
		if (IS(text, length, "http")) kind = HTTP_; else if (IS(text, length, "https")) kind = HTTPS_; else setText(&l->schemeText, text, length);
	}
	l->scheme = has ? kind : -1;
	return 0;
}
static int setPath(Line *l, int has, u8 *text, u32 length) {
	over = 1;
	for (u32 i = 0; has && i < length; i++) if (text[i] <= ' ' || text[i] == 127 || among(text[i], "#<>`")) return 1;
	l->hasPath = has;
	if (has && length) setText(&l->path, text, length); else setText(&l->path, (const u8 *)"/", has);
	return 0;
}
static int plain(const u8 *s, u32 length, const char *more) {
	for (; length--; s++) if (!isLetter(*s) && !isDigit(*s) && !among(*s, "-._~%!$&'()*+,;=") && !among(*s, more)) return 0;
	return 1;
}
// [user@]host[:number]
static int setAuthority(Line *l, int has, u8 *text, u32 length) {
	over = 1;
	if (has) {
		u32 from = 0, to = length;
		for (u32 i = 0; i < length; i++) if (text[i] == '@') { from = i + 1; if (i == 0 || !plain(text, i, ":")) return 1; break; }
		for (u32 i = length; i > from; i--) if (!isDigit(text[i - 1])) { if (text[i - 1] == ':') { if (i == length) return 1; to = i - 1; } break; }
		if (to > from + 2 && text[from] == '[' && text[to - 1] == ']') { if (!plain(text + from + 1, to - from - 2, ":")) return 1; }
		else if (to == from || !plain(text + from, to - from, "")) return 1;
	}
	l->hasAuthority = has;
	setText(&l->authority, text, has ? length : 0);
	return 0;
}
// A text for the program, at a place of the result.
static void tell(Text *t, int at) { u8 *to = give(t->length, 1); if (t->length) __builtin_memcpy(to, t->at, t->length); R(at) = (u32)to; R(at + 4) = t->length; }
static void *maybe(int has, Text *t) { over = 1; R8(0) = has; if (has) tell(t, 4); return result; }
static void *tellMethod(Line *l) { over = 1; R8(0) = l->method; if (l->method == OTHER_METHOD) tell(&l->methodText, 4); return result; }
static void *tellScheme(Line *l) { over = 1; R8(0) = l->scheme >= 0; if (l->scheme >= 0) { R8(4) = l->scheme; if (l->scheme == OTHER_SCHEME) tell(&l->schemeText, 8); } return result; }

// ---- times. The first two count together, until the head of the answer is there, and the third one between two pieces of its body.

typedef struct { u64 time[3]; int has[3], fixed; } Options;
IMPORT("[export]" HTTP, "[resource-new]request-options") int newOptions(Options *o);
IMPORT("[export]" HTTP, "[resource-rep]request-options") Options *optionsOf(int handle);
IMPORT("[export]" HTTP, "[resource-drop]request-options") void dropOptionsHandle(int handle);
T_("[constructor]request-options") int makeOptions(void) { return newOptions(NEW(Options)); }
T_("[dtor]request-options") void dropOptions(Options *o) { leaveRoom(o); }
static void *getTime(Options *o, int i) { R8(0) = o->has[i]; R64(8) = o->time[i]; return result; }
// Nanoseconds, or below 0 for no wish: the largest number.
static i64 timeOf(Options *o) {
	u64 r = 0;
	if (!o || !o->has[1]) return INT64_MAX;
	for (int i = 0; i < 2; i++) if (o->has[i]) { if (o->time[i] > INT64_MAX - r) return INT64_MAX; r += o->time[i]; }
	return r;
}

// Before a request goes out.
static void inPieces(int id, Options *o) { httpStream(id, o && o->has[2] && o->time[2] <= INT64_MAX ? (i64)o->time[2] : INT64_MAX); }

// ---- sending

// The head as text: method, scheme, authority, path, and the headers, each with a line end behind it. No part can have one in it.
static int sendIt(int id, Line *l, Fields *f, i64 time, int body) {
	static const u8 end = '\n';
	Text parts[4] = {l->methodText, l->schemeText, l->authority, l->path};
	if (l->method != OTHER_METHOD) parts[0] = (Text){(u8 *)methods[l->method], lengthOf(methods[l->method])};
	// Who says nothing means https.
	if (l->scheme != OTHER_SCHEME) parts[1] = l->scheme == HTTP_ ? (Text){(u8 *)"http", 4} : (Text){(u8 *)"https", 5};
	u32 length = f->length + 4;
	for (int i = 0; i < 4; i++) length += parts[i].length;
	u8 *head = room(length + 4), *at = head;
	for (int i = 0; i < 4; i++) { if (parts[i].length) __builtin_memcpy(at, parts[i].at, parts[i].length); at += parts[i].length; *at++ = end; }
	Field *one;
	for EACH(f, one) {
		__builtin_memcpy(at, one->text, one->name); at += one->name; *at++ = end;
		__builtin_memcpy(at, one->text + one->name, one->value); at += one->value; *at++ = end;
	}
	int r = httpSend(id, head, at - head, time, body);
	leaveRoom(head);
	return r;
}
static Fields *answerFields(int id) {
	Fields *f = NEW(Fields);
	f->fixed = 1;
	u32 length = 0, have = 1 << 12;
	u8 *all = room(have);
	for (int r; (r = httpRead(id, 0, length, all + length, have - length)) > 0;) {
		length += r;
		if (length == have) { u8 *more = room(have *= 2); __builtin_memcpy(more, all, length); leaveRoom(all); all = more; }
	}
	for (u32 at = 0; at < length;) {
		u32 name = at, value;
		while (at < length && all[at] != '\n') at++;
		value = ++at;
		while (at < length && all[at] != '\n') at++;
		if (at < length) add(f, all + name, value - 1 - name, all + value, at - value);
		at++;
	}
	leaveRoom(all);
	return f;
}
// An error-code at a place of the result. What more it could say is not there.
static void tellError(int e, int at) { __builtin_memset((u8 *)result + at, 0, 32); R8(at) = e; }
