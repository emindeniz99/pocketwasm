// A plugin as somebody writes it in C, with what wit-bindgen makes of game.wit: guest.h and guest.c. It has the heap and the stack of wasi-libc, so calls that disturb each other show.
#include "guest.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define G(name) guest_game_game_##name
#define EXPORT(name) __attribute__((export_name(name)))

static guest_string_t text(const char *s) { guest_string_t r; guest_string_dup(&r, s); return r; }

static unsigned mix(unsigned h, const void *at, size_t n) { const unsigned char *p = at; while (n--) h = (h ^ *p++) * 16777619u; return h; }

// One call of many: asks, holds text in the heap and in the stack, and says what came of it. ends: the step at which it traps, or -1.
EXPORT("work") unsigned work(int id, int steps, int ends) {
    unsigned h = 2166136261u + id;
    char *all = malloc(16); size_t used = 0, room = 16;
    for (int i = 0; i < steps; i++) {
        char on_stack[300];
        for (int k = 0; k < 300; k++) on_stack[k] = (char)(id * 7 + i + k);
        char line[64]; snprintf(line, sizeof line, "%d:%d:%u", id, i, h);
        guest_string_t q = text(line), a;
        G(ask)(&q, &a);
        guest_string_free(&q);
        if (used + a.len + 1 > room) { room = (used + a.len) * 2 + 1; all = realloc(all, room); }
        memcpy(all + used, a.ptr, a.len); used += a.len;
        guest_string_free(&a);
        h = mix(h, all, used); h = mix(h, on_stack, sizeof on_stack);
        if (i == ends) { free(all); __builtin_trap(); }
        // Something that takes a while in the heap.
        char *parts[20];
        for (int k = 0; k < 20; k++) { parts[k] = malloc(k * 13 % 97 + 1); memset(parts[k], k + id, k * 13 % 97 + 1); }
        for (int k = 0; k < 20; k++) { h = mix(h, parts[k], k * 13 % 97 + 1); free(parts[k]); }
    }
    char line[64]; snprintf(line, sizeof line, "%d ends %u %zu", id, h, used);
    guest_string_t s = text(line); G(say)(&s); guest_string_free(&s);
    free(all);
    return h;
}

EXPORT("ask") int ask(void) { guest_string_t q = text("a"), a; G(ask)(&q, &a); int r = a.len; guest_string_free(&a); guest_string_free(&q); return r; }
EXPORT("try") int try_(void) { guest_string_t q = text("a"), a, e; bool good = G(try)(&q, &a, &e); int r = good ? (int)a.len : -(int)e.len; guest_string_free(good ? &a : &e); guest_string_free(&q); return r; }
EXPORT("spin") unsigned spin(int n) { unsigned h = 1; char b[64]; for (int i = 0; i < n; i++) { memset(b, i, 64); h = mix(h, b, 64); } return h; }
EXPORT("heap") int heap(void) { char *a = malloc(1000), *b = malloc(1000); int good = a && b && a != b; free(a); free(b); return good; }

// A game that keeps what was let go.
EXPORT("twice") int twice(void) {
    guest_game_game_own_hero_t h = G(make)();
    int n = h.__handle;
    guest_game_game_hero_drop_own(h);
    guest_game_game_hero_drop_own((guest_game_game_own_hero_t) { n });
    return n;
}
EXPORT("make") int make(void) { return G(make)().__handle; }
EXPORT("boss") int boss(void) { return G(boss)().__handle; }
EXPORT("vault") int vault(void) { return G(vault)().__handle; }
EXPORT("heal") int heal(int n) { return guest_game_game_method_hero_heal((guest_game_game_borrow_hero_t) { n }, 1); }
EXPORT("take") int take(int n) { return G(take)((guest_game_game_borrow_hero_t) { n }); }
EXPORT("rage") int rage(int n) { return guest_game_game_method_boss_object_rage((guest_game_game_borrow_boss_object_t) { n }); }
EXPORT("coins") int coins(int n) { return guest_game_game_method_vault_object_coins((guest_game_game_borrow_vault_object_t) { n }); }
EXPORT("drop") void drop(int n) { guest_game_game_hero_drop_own((guest_game_game_own_hero_t) { n }); }

EXPORT("paint") int paint(int n) {
    guest_game_game_list_cell_t l = { malloc(n * sizeof(guest_game_game_cell_t)), n };
    for (int i = 0; i < n; i++) l.ptr[i] = (guest_game_game_cell_t) { i, i };
    int r = G(paint)(&l); free(l.ptr); return r;
}
EXPORT("row") int row(int n) { guest_game_game_list_cell_t l; G(row)(n, &l); int r = l.len; guest_game_game_list_cell_free(&l); return r; }
EXPORT("frame") int frame(int n) { int r = 0; while (n--) r += G(add)(1, 2) + G(gold)(); return r; }
EXPORT("fails") void fails(void) { for (;;) { int32_t r; guest_string_t e; if (!G(fail)(1, &r, &e)) guest_string_free(&e); } }
EXPORT("for ever") void for_ever(void) { for (volatile int i = 0;; i++); }
