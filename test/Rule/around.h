// What stands around event.c, the text of the website: short names for the functions that wit-bindgen wrote, and plain texts of C for its own.
#include "plugin.h"
#include <stdio.h>
#include <string.h>

static plugin_string_t text(const char *words) { return (plugin_string_t){(uint8_t *)words, strlen(words)}; }
static const char *number(int n) { static char words[12]; snprintf(words, sizeof words, "%d", n); return words; }

#define garden_coins guest_garden_garden_coins
#define garden_pay guest_garden_garden_pay
static void garden_give(const char *what, int count) { plugin_string_t w = text(what); guest_garden_garden_give(&w, count); }
static int windows_open(const char *name) { plugin_string_t n = text(name); return guest_windows_windows_open(&n, false); }
static void windows_fill(int window, int count, const char **parts, const char **values) {
    plugin_string_t p[count], v[count];
    for (int i = 0; i < count; i++) { p[i] = text(parts[i]); v[i] = text(values[i]); }
    plugin_list_string_t all = {p, count}, words = {v, count};
    guest_windows_windows_fill(window, &all, &words);
}

void on_event(void);
void on_window(int window, const char *part);
void exports_guest_event_event_on_event(void) { on_event(); }
void exports_guest_event_event_on_window(int32_t window, plugin_string_t *part) {
    char words[64];
    size_t count = part->len < sizeof words ? part->len : sizeof words - 1;
    memcpy(words, part->ptr, count);
    words[count] = 0;
    plugin_string_free(part);
    on_window(window, words);
}
