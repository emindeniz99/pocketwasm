#include "around.h"

static int price;

void on_event(void) {
    // Few coins? Pay less.
    price = garden_coins() < 1000 ? 60 : 120;
    int offer = windows_open("offer");
    const char *parts[] = {"title", "picture", "count", "text", "time", "buy"};
    const char *values[] = {"Spring flowers", "tulip", "×3", "3 tulips for you", "Today", number(price)};
    windows_fill(offer, 6, parts, values);
}

void on_window(int window, const char *part) {
    if (strcmp(part, "buy") == 0 && garden_pay(price))
        garden_give("tulip", 3);
}
