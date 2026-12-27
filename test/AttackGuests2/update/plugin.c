// VERSION 1, 2 or 3 of a plugin. 2 has another function and one more field in its state, 3 ends in a trap at its start.
#include "guest.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define G(name) guest_game_game_##name
#define EXPORT(name) __attribute__((export_name(name)))

static int gold = 5, gems = 1;
static guest_game_game_own_hero_t team[8];
static int count;

static void say(const char *what) { char line[200]; snprintf(line, sizeof line, "%d %s", VERSION, what); guest_string_t s; guest_string_dup(&s, line); G(say)(&s); guest_string_free(&s); }

EXPORT("version") int version(void) { return VERSION; }
EXPORT("hire") int hire(void) { team[count] = G(make)(); return team[count++].__handle; }
EXPORT("heal") int heal(int n) { return guest_game_game_method_hero_heal((guest_game_game_borrow_hero_t) { n }, 1); }
EXPORT("earn") int earn(int n) { return gold += n; }
EXPORT("gold") int get_gold(void) { return gold; }
EXPORT("event") int event(void) {
    guest_string_t q, a; guest_string_dup(&q, "ready?"); G(ask)(&q, &a);
    char text[100]; snprintf(text, sizeof text, "%.*s, gold %d, hp %d", (int)a.len, (char *)a.ptr, gold, count ? heal(team[0].__handle) : 0); say(text);
    guest_string_free(&a); guest_string_free(&q); return gold;
}
EXPORT("spin") unsigned spin(int n) { unsigned h = 1; for (volatile int i = 0; i < n; i++) h = h * 31 + i; return h; }
EXPORT("swap") int swap(void) { G(swap)(); return gold; }
EXPORT("save") void save(void) {
    char text[100];
#if VERSION == 1
    snprintf(text, sizeof text, "gold=%d", gold);
#else
    snprintf(text, sizeof text, "gold=%d gems=%d", gold, gems);
#endif
    guest_string_t s; guest_string_dup(&s, text); G(keep)(&s); guest_string_free(&s);
}
EXPORT("load") int load(void) {
    guest_string_t s; G(kept)(&s); char text[200]; snprintf(text, sizeof text, "%.*s", (int)s.len, (char *)s.ptr); guest_string_free(&s);
    char *at; if ((at = strstr(text, "gold="))) gold = atoi(at + 5);
    if ((at = strstr(text, "gems="))) gems = atoi(at + 5);
    return gold * 100 + gems;
}
#if VERSION == 1
EXPORT("old") int old(void) { return 1; }
#else
EXPORT("fresh") int fresh(void) { return 2; }
#endif
#if VERSION == 3
__attribute__((constructor)) static void begin(void) { G(make)(); say("begins"); __builtin_trap(); }
#endif
