// The modules that the pieces of the pages call: functions with the names that the pages use. ../../tools/to-csharp makes Quick.cs of it too.
#define EXPORT(n) __attribute__((export_name(#n)))
#ifndef GUEST
__attribute__((import_module("game"), import_name("say"))) void say(const char *text, int length);
static volatile int state;

EXPORT(add) int add(int a, int b) { say("adding", 6); return a + b; }
EXPORT(eval) int eval(int n) { for (int i = 0; i < n; i++) state += i; return n; }
EXPORT(solve) int solve(int n) { for (int i = 0; i < 3000000; i++) state += i; return n * 2; }
EXPORT(first) void first(void) { state = 7; }
EXPORT(count) int count(void) { return ++state; }
#endif
#ifdef LATER
__attribute__((import_module("game"), import_name("load"))) int load(const char *name, int length);
EXPORT(page) int page(void) { return load("a page", 6); }
#endif
#ifdef GUEST
// What wit-bindgen would write for docs/guests.md, by hand.
#define GAME(n) __attribute__((import_module("guest:game/game"), import_name(n)))
GAME("gold") int gold(void);
GAME("pay") void pay(int price, int *result);
GAME("ask") void ask(const char *text, int length, const int *buttons, int count, int *result);
static int room[1024], used;
EXPORT(cabi_realloc) void *cabi_realloc(void *old, int had, int align, int size) { int *r = room + used; used += (size + 3) / 4; return r; }
static void buy(void) { int result[3]; pay(30, result); }
EXPORT(sword) void sword(void) { if (gold() >= 30) buy(); }
EXPORT(shop) void shop(void) {
    int buttons[] = { (int)"Yes", 3, (int)"No", 2 }, result[2];
    ask("Buy?", 4, buttons, 2, result);
    if ((result[0] & 255) == 1 && result[1] == 0) buy();
}
#define OFFERS(n) __attribute__((export_name("guest:market/market#" n)))
static int answer[3], list[3];
OFFERS("offers") int *offers(int level) { list[0] = (int)"sword"; list[1] = 5; list[2] = level; answer[0] = (int)list; answer[1] = 1; return answer; }
OFFERS("buy") int *buy_one(const char *name, int length) { answer[0] = 0; answer[1] = (int)"you have a sword"; answer[2] = length == 5 ? 16 : 0; return answer; }
#endif
