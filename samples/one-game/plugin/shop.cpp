// The same as src/lib.rs in C++. wit-bindgen makes guest_cpp.h from game.wit.
#include "guest_cpp.h"
#include <array>
#include <string>
using namespace guest::game;

extern "C" __attribute__((export_name("shop"))) void shop() {
    static const char *const rarities[] = {"common", "rare", "epic"};
    auto offers = game::Offers();
    for (auto &offer : offers.get_view()) {
        std::string name(offer.name.get_view());
        auto paid = game::Pay(offer.price);
        if (paid) game::Log("bought " + name + " (" + rarities[(int)offer.rarity] + "), " + std::to_string(game::Gold()) + " gold left");
        else game::Log("no " + name + ": " + std::string(paid.error().get_view()));
    }
    auto hero = game::Find("Ada");
    std::string name(hero->Name().get_view());
    std::array<std::string_view const, 2> buttons = {"yes", "no"};
    // The plugin stands still here until the player has answered.
    if (game::Ask(name + " has " + std::to_string(hero->Hp()) + " points. Heal?", buttons) == 0)
        game::Log(name + " has " + std::to_string(hero->Heal(50)) + " points now");
}
