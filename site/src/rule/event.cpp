#include "plugin_cpp.h"
#include <string>
using namespace guest;

static int price;

void exports::guest::event::event::OnEvent() {
    // Few coins? Pay less.
    price = garden::garden::Coins() < 1000 ? 60 : 120;
    int offer = windows::windows::Open("offer", false);
    std::string text = std::to_string(price);
    std::string_view const parts[] = {"title", "picture", "count", "text", "time", "buy"};
    std::string_view const values[] = {"Spring flowers", "tulip", "×3", "3 tulips for you", "Today", text};
    windows::windows::Fill(offer, parts, values);
}

void exports::guest::event::event::OnWindow(int32_t window, wit::string part) {
    if (part.get_view() == "buy" && garden::garden::Pay(price))
        garden::garden::Give("tulip", 3);
}
