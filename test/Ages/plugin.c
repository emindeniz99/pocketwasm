// The same as rust/src/lib.rs in C: guest.h comes from wit-bindgen. With NEVER it does not ask, and then the old app does not start it.
#include "guest.h"
#include <stdio.h>
#include <string.h>

#define G(name) guest_game_game_##name
#define EXPORT(name) __attribute__((export_name(name)))
#ifdef NEVER
#define HAS(name) true
#else
#define HAS(name) G(name)()
#endif

static guest_string_t text(const char *s) { guest_string_t r; guest_string_set(&r, s); return r; }
static void say(const char *s) { guest_string_t t = text(s); G(log)(&t); }
#define SAY(...) do { char line[200]; snprintf(line, sizeof line, __VA_ARGS__); say(line); } while (0)
#define T(s) (int)(s).len, (char *)(s).ptr

EXPORT("play") void play(void) {
    if (HAS(has_gift)) G(gift)(5);
    SAY("%d gold", G(gold)());
    guest_string_t name = text("Ada");
    G(own_hero_t) ada = G(find)(&name);
    G(borrow_hero_t) her = G(borrow_hero)(ada);
    if (HAS(static_hero_has_fly)) SAY("Ada flies to %d", G(method_hero_fly)(her, 3)); else say("Ada walks");
    if (HAS(has_boss)) {
        G(own_boss_object_t) boss = G(boss)();
        guest_string_t its;
        G(method_boss_object_name)(G(borrow_boss_object)(boss), &its);
        SAY("%.*s has %d left", T(its), G(method_boss_object_hit)(G(borrow_boss_object)(boss), 7));
        guest_string_free(&its); G(boss_object_drop_own)(boss);
    } else say("no boss");
    if (HAS(has_offers_with_pictures)) {
        G(list_picture_offer_t) all; G(offers_with_pictures)(&all);
        for (size_t i = 0; i < all.len; i++) SAY("%.*s at %d with %.*s", T(all.ptr[i].name), all.ptr[i].price, T(all.ptr[i].picture));
        G(list_picture_offer_free)(&all);
    } else {
        G(list_offer_t) all; G(offers)(&all);
        for (size_t i = 0; i < all.len; i++) SAY("%.*s at %d", T(all.ptr[i].name), all.ptr[i].price);
        G(list_offer_free)(&all);
    }
    if (HAS(has_sell)) {
        const char *things[] = { "sword", "hat" };
        for (int i = 0; i < 2; i++) {
            guest_string_t thing = text(things[i]), sold, why;
            bool is_good = G(sell)(&thing, &sold, &why);
            SAY("%.*s", T(is_good ? sold : why)); guest_string_free(is_good ? &sold : &why);
        }
    } else say("no market");
    guest_string_t roll = text("roll");
    if (HAS(has_dice)) SAY("the dice say %d", G(dice)(&roll)); else say("no dice");
    guest_string_t hers; G(method_hero_name)(her, &hers);
    SAY("%.*s has %d gold", T(hers), G(gold)());
    guest_string_free(&hers); G(hero_drop_own)(ada);
}

EXPORT("careless") void careless(void) { G(gift)(1); }
