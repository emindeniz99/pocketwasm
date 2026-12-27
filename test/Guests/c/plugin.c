// The same as rust/src/lib.rs in C, with a part of the types: guest.h and guest.c come from wit-bindgen.
#include "guest.h"
#include <string.h>

// wit-bindgen begins each name with package, interface: a macro makes that short.
#define K(name) guest_kinds_kinds_##name
#define CHECK(x) if (!(x)) return __LINE__
#define EXPORT(name) __attribute__((export_name(name)))

static guest_string_t text(const char *s) { guest_string_t r; guest_string_set(&r, s); return r; }

static bool is(guest_string_t *a, const char *b) {
    bool r = a->len == strlen(b) && !memcmp(a->ptr, b, a->len);
    guest_string_free(a);
    return r;
}

EXPORT("values") int values(void) {
    guest_string_t a = text("größter Schild 🛡"), r;
    K(text)(&a, &r); CHECK(is(&r, "größter Schild 🛡"));
    CHECK(K(bool)(true) && !K(bool)(false) && K(s8)(-128) == -128 && K(u64)(~0ull) == ~0ull && K(f32)(1.25f) == 1.25f);
    CHECK(K(rarity)(GUEST_KINDS_KINDS_RARITY_VALUE_RARE) == GUEST_KINDS_KINDS_RARITY_VALUE_RARE);
    int32_t n = 7, m;
    CHECK(!K(maybe)(NULL, &m) && K(maybe)(&n, &m) && m == 7);
    K(point_value_t) path[2] = { { 1, 2 }, { 3, 4 } };
    K(thing_value_t) thing = { 255, text("lamp"), INT64_MIN, 2, { true, { 5, 6 } }, { false }, { path, 2 }, true }, back;
    K(thing)(&thing, &back);
    CHECK(back.tiny == 255 && back.large == INT64_MIN && back.rarity == 2 && back.at.is_some && back.at.val.y == 6 && !back.note.is_some && back.path.len == 2 && back.path.ptr[1].x == 3 && back.is_open);
    K(thing_value_free)(&back);
    int32_t numbers[3] = { 1, 2, 3 };
    guest_list_s32_t rows[2] = { { numbers, 3 }, { numbers, 0 } };
    guest_list_list_s32_t all = { rows, 2 }, same;
    K(lists)(&all, &same);
    CHECK(same.len == 2 && same.ptr[0].len == 3 && same.ptr[0].ptr[2] == 3 && same.ptr[1].len == 0);
    guest_list_list_s32_free(&same);
    guest_string_t e = text("e"), name = text("a");
    K(many)(&name, 1ll << 40, &thing, true, &e, 0.5, &r); CHECK(is(&r, "a1099511627776lamp2Truee0.5"));
    return 0;
}

EXPORT("members") int members(void) {
    K(set_gold)(50);
    guest_string_t said = text("from C"), error;
    double left;
    K(say)(&said);
    CHECK(K(gold)() == 50 && K(pay)(20, &left, &error) && left == 30);
    CHECK(!K(pay)(31, &left, &error) && is(&error, "not enough gold: 30"));
    CHECK(K(check)(true, &error) && !K(check)(false, &error) && is(&error, "not good"));
    return 0;
}

EXPORT("objects") int objects(void) {
    guest_string_t ada = text("Ada"), boss = text("Boss"), nobody = text("nobody"), r;
    K(own_hero_t) a, b, c;
    CHECK(K(find)(&ada, &a) && K(find)(&boss, &b) && !K(find)(&nobody, &c));
    CHECK(K(method_hero_hit)(K(borrow_hero)(a), 30) == 70 && K(method_hero_hit)(K(borrow_hero)(b), 30) == 90);
    c = K(method_hero_friend)(K(borrow_hero)(a), K(borrow_hero)(b));
    K(method_hero_name)(K(borrow_hero)(c), &r); CHECK(is(&r, "Boss"));
    K(hero_drop_own)(a); K(hero_drop_own)(b); K(hero_drop_own)(c);
    K(hero_drop_own)(K(make)(&ada));
    return 0;
}

EXPORT("forget") void forget(int count) {
    guest_string_t x = text("x");
    while (count--) K(hero_drop_own)(K(make)(&x));
}

// The same sword again and again, and nobody lets go of it. The last one is let go once.
EXPORT("reads") void reads(int count) { K(own_item_t) one; while (count--) one = K(sword)(); K(item_drop_own)(one); }
// Others each time.
EXPORT("leaks") void leaks(int count) { guest_string_t x = text("x"); while (count--) K(make)(&x); }

EXPORT("broken") int broken(void) { return K(broken)(); }
EXPORT("nothing") void nothing(void) { guest_string_t r; K(nothing)(&r); }

EXPORT("now") int now(void) {
    guest_string_t name = text("now"), r;
    K(later)();
    K(load)(&name, &r); CHECK(is(&r, "page now"));
    return 0;
}

EXPORT("wait") int wait(void) {
    guest_string_t buy = text("Buy?"), sure = text("Sure?"), later = text("later"), good = text("good"), bad = text("bad"), r, error, buttons[2] = { text("yes"), text("no") };
    guest_list_string_t two = { buttons, 2 }, none = { buttons, 0 };
    int32_t n;
    CHECK(K(ask)(&buy, &two, &n) && n == 1);
    CHECK(!K(ask)(&sure, &none, &n));
    K(load)(&later, &r); CHECK(is(&r, "a page"));
    CHECK(K(get)(&good, &r, &error) && is(&r, "file good"));
    CHECK(!K(get)(&bad, &r, &error) && is(&error, "no such file"));
    CHECK(K(soon)(7) == 7);
    return 0;
}

EXPORT("wait_bad") void wait_bad(void) { guest_string_t bad = text("bad"), r; K(load)(&bad, &r); }
