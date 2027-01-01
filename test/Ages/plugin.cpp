// The same as rust/src/lib.rs in C++: wit-bindgen makes guest_cpp.h from game.wit.
#include "guest_cpp.h"
#include <string>
using namespace guest::game;

static std::string text(int n) { return std::to_string(n); }

extern "C" __attribute__((export_name("play"))) void play() {
    if (game::HasGift()) game::Gift(5);
    game::Log(text(game::Gold()) + " gold");
    auto ada = game::Find("Ada");
    game::Log(game::Hero::HasFly() ? "Ada flies to " + text(ada.Fly(3)) : "Ada walks");
    if (game::HasBoss()) {
        auto boss = game::Boss();
        game::Log(std::string(boss.Name().get_view()) + " has " + text(boss.Hit(7)) + " left");
    } else game::Log("no boss");
    if (game::HasOffersWithPictures()) {
        auto all = game::OffersWithPictures();
        for (auto &one : all.get_view()) game::Log(std::string(one.name.get_view()) + " at " + text(one.price) + " with " + std::string(one.picture.get_view()));
    } else {
        auto all = game::Offers();
        for (auto &one : all.get_view()) game::Log(std::string(one.name.get_view()) + " at " + text(one.price));
    }
    if (game::HasSell()) {
        for (auto thing : {"sword", "hat"}) {
            auto sold = game::Sell(thing);
            game::Log(sold ? sold->get_view() : sold.error().get_view());
        }
    } else game::Log("no market");
    if (game::HasDice()) game::Log("the dice say " + text(game::Dice("roll")));
    else game::Log("no dice");
    game::Log(std::string(ada.Name().get_view()) + " has " + text(game::Gold()) + " gold");
}

extern "C" __attribute__((export_name("careless"))) void careless() { game::Gift(1); }
