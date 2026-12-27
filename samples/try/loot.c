// What is in a chest. build: clang --target=wasm32 -O2 -nostdlib -Wl,--no-entry -Wl,--strip-all loot.c -o loot.wasm
__attribute__((import_module("game"), import_name("give"))) void give(const char *what, int length, int count);
#define GIVE(what, count) give(what, sizeof(what) - 1, count)

static unsigned seed = 1;

static unsigned roll(unsigned sides) {
  seed ^= seed << 13, seed ^= seed >> 17, seed ^= seed << 5;
  return seed % sides;
}

__attribute__((export_name("open"))) void open(int level) {
  GIVE("gold", 10 * level + roll(20));
  if (level > 5)
    GIVE("sword", 1);
}

// The mistake that every plugin makes one day.
__attribute__((export_name("forever"))) void forever(void) {
  for (;;)
    roll(6);
}
