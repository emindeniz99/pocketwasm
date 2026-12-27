// A plugin made for version MADE of the app, with the files that this version writes. PART 1 uses what both have, 2 a struct whose fields changed places, 3 a method with other arguments, 4 a method that only the second has, 5 a struct with one field more, 6 a list of them.
#include "guest.h"

#define G(name) guest_game_game_##name

__attribute__((export_name("play"))) void play(void) {
    guest_string_t s;
#if PART == 1
    G(pay)(30, &s);
#elif PART == 2
    guest_game_game_bag_t bag = { .price = 30, .count = 2 };
    G(cost)(&bag, &s);
#elif PART == 3 && MADE == 1
    G(lend)(5, &s);
#elif PART == 3
    guest_string_t to; guest_string_set(&to, "Ada");
    G(lend)(&to, 5, &s);
#elif PART == 5
    guest_game_game_coin_t coin = { .worth = 7 };
    G(look)(&coin, &s);
#elif PART == 6
    guest_game_game_coin_t coins[3] = { { .worth = 1 }, { .worth = 2 }, { .worth = 4 } };
    guest_game_game_list_coin_t list = { coins, 3 };
    G(sum)(&list, &s);
#else
    G(gift)(5, &s);
#endif
    G(say)(&s); guest_string_free(&s);
}
