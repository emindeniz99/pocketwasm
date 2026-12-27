// The partner with the shop, in C.
#include "shop.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define G(name) guest_game_game_##name
#define S(name) guest_shop_shop_##name
#define EXPORT(name) __attribute__((export_name(name)))

static int stock[50], sum;
EXPORT("frame") int frame(int n) {
    for (int i = 0; i < 50; i++) stock[i] = stock[i] * 31 + n + i;
    char *row = malloc(100 + n % 400); row[0] = (char)n; sum += row[0] + G(gold)();
    shop_string_t offer; S(offer)(n, &offer); sum += offer.len; shop_string_free(&offer);
    guest_game_game_own_hero_t h = G(make)(); sum += guest_game_game_method_hero_heal(guest_game_game_borrow_hero(h), 1); guest_game_game_hero_drop_own(h);
    sum += S(sell)(1); free(row); return sum;
}
EXPORT("answer") int answer(int x) { return x * 2; }
EXPORT("hire") int hire(void) { return G(make)().__handle; }
EXPORT("heal") int heal(int n) { return guest_game_game_method_hero_heal((guest_game_game_borrow_hero_t) { n }, 1); }
EXPORT("burn") int burn(int x) { for (volatile int i = 0;; i++); }
EXPORT("fill") int fill(int x) { for (int n = 0;; n++) { char *p = malloc(1 << 20); if (!p) return n; memset(p, 1, 1 << 20); } }
EXPORT("trap") int trap(int x) { __builtin_trap(); }
// What partner who says, or -1 with the message of an error for the log.
EXPORT("partner") int partner(int who, int x) {
    int r; shop_string_t e; if (G(ask_partner)(who, x, &r, &e)) return r;
    G(say)(&e); shop_string_free(&e); return -1;
}
EXPORT("call") int call(int who, int x) { return G(call_partner)(who, x); }
EXPORT("event") int event(int n) { shop_string_t q, a; shop_string_dup(&q, "shop?"); G(ask)(&q, &a); int r = a.len; shop_string_free(&a); shop_string_free(&q); return r; }
EXPORT("later") int later(int who) {
    shop_string_t q, a, e; shop_string_dup(&q, "price?"); int r;
    if (G(wait_for_partner)(who, &q, &a, &e)) { r = a.len; shop_string_free(&a); } else { r = -1; G(say)(&e); shop_string_free(&e); }
    shop_string_free(&q); return r;
}
// Asks a partner n times, whatever it says.
EXPORT("many") int many(int who, int n) { int r = 0; for (int i = 0; i < n; i++) { int v; shop_string_t e; if (!G(ask_partner)(who, i, &v, &e)) { r++; shop_string_free(&e); } } return r; }
