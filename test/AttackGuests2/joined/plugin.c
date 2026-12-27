// A plugin of the shop. It reads the boss in each frame, and does not let go of them where a name ends in _leaks.
#include "guest.h"
#define G(name) guest_shop_shop_##name
#define EXPORT(name) __attribute__((export_name(#name))) int name
typedef guest_shop_shop_own_hero_t own;
typedef guest_shop_shop_borrow_hero_t lent;
static int hp(own h) { return G(method_hero_hp)((lent) { h.__handle }); }
static own kept;

EXPORT(frame)(void) { own h = G(boss)(); int r = hp(h); G(hero_drop_own)(h); return r; }
EXPORT(frame_leaks)(void) { return hp(G(boss)()); }
EXPORT(hold)(void) { kept = G(boss)(); return kept.__handle; }
EXPORT(held)(void) { return hp(kept); }
EXPORT(let_go)(void) { G(hero_drop_own)(kept); return 0; }
// Waits with the boss in its hand, and reads them when the answer is there.
EXPORT(waits)(int lets_go) { own h = G(boss)(); int a = G(ask)(), r = a * 100 + hp(h); if (lets_go) G(hero_drop_own)(h); return r; }
EXPORT(sell)(void) { guest_shop_shop_offer_t o = { .price = 30, .count = 2 }; G(sell)(&o); return 0; }
