// A tiny language that comes as a plugin of a few KB: whole numbers, variables, while, if, functions. It can walk through a program, or translate it into WebAssembly and join that to itself with the function "join" of the app. In an app without it, it walks: docs/doors.md.
//   fn fib(n) { if (n < 2) { return n; } return fib(n - 1) + fib(n - 2); }
// build.sh makes tiny.wasm. No library, no memory that is given back: read() begins anew.
#define NULL ((void *)0)
#define EXPORT(name) __attribute__((export_name(#name)))
#define IMPORT(name) __attribute__((import_module("wasm"), import_name(#name)))
typedef unsigned char byte;
IMPORT(join) int join(const byte *module, int length);
IMPORT(leave) int leave(int id);
IMPORT(HAS-join) int has_join(void);
IMPORT(error) int join_error(char *text, int size);

enum { MAX_NODES = 4000, MAX_FUNCTIONS = 16, MAX_LOCALS = 32, MAX_PARAMS = 4 };
enum { NUMBER, LOCAL, CALL, SET, WHILE, IF, RETURN, BLOCK, ADD, SUB, MUL, DIV, REM, LESS, MORE, SAME, OTHER, AND, OR };

// A part of a program. next: the statement or argument after it.
typedef struct Node { int kind, value; struct Node *a, *b, *c, *next; } Node;
typedef struct { const char *name; int length, params, locals, known; Node *body; const char *names[MAX_LOCALS]; int lengths[MAX_LOCALS]; } Function;

static char source[1 << 16];
static Node nodes[MAX_NODES];
static Function functions[MAX_FUNCTIONS];
static int node_count, function_count, joined;
static const char *p, *problem;
static Function *now;

// ---- reading

EXPORT(text) char *text(void) { return source; }

static void fail(const char *why) { if (!problem) problem = why; }
static int letter(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_'; }
static int digit(char c) { return c >= '0' && c <= '9'; }
static void space(void) { while (*p == ' ' || *p == '\n' || *p == '\t' || *p == '\r') p++; }
static int same(const char *a, const char *b, int n) { for (int i = 0; i < n; i++) if (a[i] != b[i]) return 0; return 1; }
static int length_of(const char *s) { int n = 0; while (s[n]) n++; return n; }

static int accept(const char *word) {
  space();
  int n = length_of(word);
  if (!same(p, word, n) || (letter(word[0]) && (letter(p[n]) || digit(p[n])))) return 0;
  p += n;
  return 1;
}
static void need(const char *word) { if (!accept(word)) fail(word); }

static Node *node(int kind, Node *a, Node *b) {
  if (node_count == MAX_NODES) { fail("the program is too long"); node_count = 0; }
  Node *r = &nodes[node_count++];
  r->kind = kind; r->value = 0; r->a = a; r->b = b; r->c = NULL; r->next = NULL;
  return r;
}

static int name(const char **at) {
  space();
  *at = p;
  if (!letter(*p)) { fail("a name"); return 0; }
  while (letter(*p) || digit(*p)) p++;
  return p - *at;
}

static int local(const char *at, int n) {
  for (int i = 0; i < now->locals; i++) if (now->lengths[i] == n && same(now->names[i], at, n)) return i;
  if (now->locals == MAX_LOCALS) { fail("too many variables"); return 0; }
  now->names[now->locals] = at; now->lengths[now->locals] = n;
  return now->locals++;
}

static int function(const char *at, int n) {
  for (int i = 0; i < function_count; i++) if (functions[i].length == n && same(functions[i].name, at, n)) return i;
  if (function_count == MAX_FUNCTIONS) { fail("too many functions"); return 0; }
  Function *f = &functions[function_count];
  f->name = at; f->length = n; f->params = f->locals = f->known = 0; f->body = NULL;
  return function_count++;
}

static int depth;
static Node *expression(int level);
static Node *value(void) {
  space();
  if (accept("(")) { Node *r = expression(0); need(")"); return r; }
  Node *r = node(NUMBER, NULL, NULL);
  if (digit(*p)) { unsigned x = 0; while (digit(*p)) x = x * 10 + (*p++ - '0'); r->value = x; return r; }
  if (accept("-")) { r->kind = SUB; r->a = node(NUMBER, NULL, NULL); r->b = value(); return r; }
  const char *at; int n = name(&at);
  if (!accept("(")) { r->kind = LOCAL; r->value = local(at, n); return r; }
  r->kind = CALL; r->value = function(at, n);
  Node **last = &r->a;
  int count = 0;
  if (!accept(")")) { do { *last = expression(0); last = &(*last)->next; count++; } while (accept(",") && !problem); need(")"); }
  Function *f = &functions[r->value];
  if (count > MAX_PARAMS || (f->known && f->params != count)) fail("another number of arguments");
  f->known = 1; f->params = count;
  return r;
}

static const struct { const char *text; int kind, level; } operators[] = {
  { "||", OR, 0 }, { "&&", AND, 1 }, { "==", SAME, 2 }, { "!=", OTHER, 2 }, { "<", LESS, 3 }, { ">", MORE, 3 }, { "+", ADD, 4 }, { "-", SUB, 4 }, { "*", MUL, 5 }, { "/", DIV, 5 }, { "%", REM, 5 } };
static Node *expression(int level) {
  if (level > 5) return value();
  if (depth++ > 200) { fail("too deep"); return node(NUMBER, NULL, NULL); }
  Node *r = expression(level + 1);
  for (int i = 0; i < 11 && !problem; i++) if (operators[i].level == level && accept(operators[i].text)) { r = node(operators[i].kind, r, expression(level + 1)); i = -1; }
  depth--;
  return r;
}

static Node *block(void);
static Node *statement(void) {
  if (accept("return")) { Node *r = node(RETURN, expression(0), NULL); need(";"); return r; }
  if (accept("while")) { need("("); Node *test = expression(0); need(")"); return node(WHILE, test, block()); }
  if (accept("if")) { need("("); Node *r = node(IF, expression(0), NULL); need(")"); r->b = block(); if (accept("else")) r->c = block(); return r; }
  const char *at; int n = name(&at);
  need("=");
  Node *r = node(SET, NULL, NULL);
  r->value = local(at, n);
  r->a = expression(0);
  need(";");
  return r;
}

static Node *block(void) {
  need("{");
  Node *r = node(BLOCK, NULL, NULL), **last = &r->a;
  if (depth++ > 200) fail("too deep");
  while (!problem && !accept("}")) { *last = statement(); last = &(*last)->next; }
  depth--;
  return r;
}

// Reads the program at text(). 0, or what it misses.
EXPORT(read) const char *read(void) {
  if (joined) leave(joined);
  node_count = function_count = joined = depth = 0; problem = NULL; p = source;
  for (space(); *p && !problem; space()) {
    need("fn");
    const char *at; int n = name(&at);
    int i = function(at, n), count = 0;
    Function *f = now = &functions[i];
    if (f->body) fail("a function twice");
    need("(");
    if (!accept(")")) { do { n = name(&at); local(at, n); count++; } while (accept(",") && !problem); need(")"); }
    if (count > MAX_PARAMS || f->locals != count || (f->known && f->params != count)) fail("another number of arguments");
    f->known = 1; f->params = count;
    f->body = block();
  }
  for (int i = 0; i < function_count; i++) if (!functions[i].body) fail("a function that is called and not there");
  return problem;
}

// ---- walking through it

static int returned;
static int walk(Node *n, int *locals) {
  switch (n->kind) {
    case NUMBER: return n->value;
    case LOCAL: return locals[n->value];
    case SET: locals[n->value] = walk(n->a, locals); return 0;
    case CALL: {
      int own[MAX_LOCALS], i = 0;
      Function *f = &functions[n->value];
      for (Node *a = n->a; a; a = a->next) own[i++] = walk(a, locals);
      while (i < f->locals) own[i++] = 0;
      int r = walk(f->body, own);
      if (!returned) r = 0;
      returned = 0;
      return r;
    }
    case BLOCK: for (Node *s = n->a; s; s = s->next) { int r = walk(s, locals); if (returned) return r; } return 0;
    case WHILE: while (walk(n->a, locals)) { int r = walk(n->b, locals); if (returned) return r; } return 0;
    case IF: return walk(n->a, locals) ? walk(n->b, locals) : n->c ? walk(n->c, locals) : 0;
    case RETURN: { int r = walk(n->a, locals); returned = 1; return r; }
    case AND: return walk(n->a, locals) && walk(n->b, locals);
    case OR: return walk(n->a, locals) || walk(n->b, locals);
  }
  unsigned a = walk(n->a, locals), b = walk(n->b, locals);
  switch (n->kind) {
    case ADD: return a + b;
    case SUB: return a - b;
    case MUL: return a * b;
    case DIV: if (!b) __builtin_trap(); return b == -1u ? 0 - a : (unsigned)((int)a / (int)b);
    case REM: if (!b) __builtin_trap(); return b == -1u ? 0 : (int)a % (int)b;
    case LESS: return (int)a < (int)b;
    case MORE: return (int)a > (int)b;
    case SAME: return a == b;
    default: return a != b;
  }
}

// ---- translating it

static byte out[1 << 16], *o;
static void emit(int b) { if (o < out + sizeof out) *o++ = b; else fail("the program is too long"); }
static void number(int x) { for (;;) { int b = x & 127; x >>= 7; if ((x == 0 && !(b & 64)) || (x == -1 && (b & 64))) { emit(b); return; } emit(b | 128); } }
static void count(unsigned x) { while (x > 127) { emit((x & 127) | 128); x >>= 7; } emit(x); }
static void words(const char *s) { count(length_of(s)); while (*s) emit(*s++); }
// Five bytes for a size that is known later.
static byte *begin(void) { byte *r = o; for (int i = 0; i < 5; i++) emit(0); return r; }
static void end(byte *at) { unsigned n = o - at - 5; for (int i = 0; i < 5; i++) { at[i] = (n & 127) | (i < 4 ? 128 : 0); n >>= 7; } }

static void translate(Node *n) {
  static const byte op[] = { [ADD] = 0x6A, [SUB] = 0x6B, [MUL] = 0x6C, [DIV] = 0x6D, [REM] = 0x6F, [LESS] = 0x48, [MORE] = 0x4A, [SAME] = 0x46, [OTHER] = 0x47 };
  switch (n->kind) {
    case NUMBER: emit(0x41); number(n->value); return;
    case LOCAL: emit(0x20); count(n->value); return;
    case SET: translate(n->a); emit(0x21); count(n->value); return;
    case CALL: for (Node *a = n->a; a; a = a->next) translate(a); emit(0x10); count(n->value); return;
    case BLOCK: for (Node *s = n->a; s; s = s->next) translate(s); return;
    case WHILE: emit(0x02); emit(0x40); emit(0x03); emit(0x40); translate(n->a); emit(0x45); emit(0x0D); emit(1); translate(n->b); emit(0x0C); emit(0); emit(0x0B); emit(0x0B); return;
    case IF: translate(n->a); emit(0x04); emit(0x40); translate(n->b); if (n->c) { emit(0x05); translate(n->c); } emit(0x0B); return;
    case RETURN: translate(n->a); emit(0x0F); return;
    case AND: translate(n->a); emit(0x04); emit(0x7F); translate(n->b); emit(0x45); emit(0x45); emit(0x05); emit(0x41); emit(0); emit(0x0B); return;
    case OR: translate(n->a); emit(0x04); emit(0x7F); emit(0x41); emit(1); emit(0x05); translate(n->b); emit(0x45); emit(0x45); emit(0x0B); return;
  }
  translate(n->a); translate(n->b); emit(op[n->kind]);
}

// Places in the table: functions that nobody calls, and whose places the translated ones take. They differ, so that they stay apart.
#define HOLE(n) static int hole##n(void) { return n; }
#define EACH(X) X(0) X(1) X(2) X(3) X(4) X(5) X(6) X(7) X(8) X(9) X(10) X(11) X(12) X(13) X(14) X(15)
EACH(HOLE)
#define PLACE(n) hole##n,
static int (*const volatile holes[MAX_FUNCTIONS])(void) = { EACH(PLACE) };

// Translates the program and joins it. The length of the new module, or 0: then run() walks, or problem_text() says what is wrong.
EXPORT(translate) int translate_all(void) {
  if (joined) return o - out;
  // In an app that joins nothing it walks.
  if (problem || !function_count || !has_join()) return 0;
  o = out;
  for (int i = 0; i < 8; i++) emit("\0asm\1\0\0\0"[i]);
  // The types: number i takes i numbers and gives one.
  emit(1); byte *at = begin(); count(MAX_PARAMS + 1);
  for (int i = 0; i <= MAX_PARAMS; i++) { emit(0x60); count(i); for (int k = 0; k < i; k++) emit(0x7F); count(1); emit(0x7F); }
  end(at);
  emit(2); at = begin(); count(1); words("env"); words("table"); emit(1); emit(0x70); emit(0); count(0); end(at);
  emit(3); at = begin(); count(function_count); for (int i = 0; i < function_count; i++) count(functions[i].params); end(at);
  emit(9); at = begin(); count(function_count);
  for (int i = 0; i < function_count; i++) { emit(0); emit(0x41); number((int)holes[i]); emit(0x0B); count(1); count(i); }
  end(at);
  emit(10); at = begin(); count(function_count);
  for (int i = 0; i < function_count; i++) {
    Function *f = &functions[i];
    byte *body = begin();
    count(1); count(f->locals - f->params); emit(0x7F);
    translate(f->body);
    emit(0x41); emit(0); emit(0x0B);
    end(body);
  }
  end(at);
  if (problem) return 0;
  joined = join(out, o - out);
  // No room for it now: then it walks, and that is no problem of the program.
  if (joined == -48) return joined = 0;
  if (joined < 0) { joined = 0; static char why[200]; int n = join_error(why, sizeof why - 1); why[n < 199 ? n : 199] = 0; problem = why; return 0; }
  return o - out;
}

EXPORT(problem) const char *problem_text(void) { return problem; }

// Calls a function of the program by its number, with one argument: translated when translate() was called, else by walking through it.
EXPORT(run) int run(int i, int x) {
  if (problem || i < 0 || i >= function_count || functions[i].params != 1) return 0;
  if (joined) return ((int (*)(int))holes[i])(x);
  int own[MAX_LOCALS] = { x };
  int r = walk(functions[i].body, own);
  if (!returned) r = 0;
  returned = 0;
  return r;
}
