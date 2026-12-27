// The plugin of Guests.cs, with the layout of the canonical ABI written by hand. What C# makes room for is forgotten with the next call.
#define GAME(name) __attribute__((import_module("guest:b/b"), import_name(name)))
#define EXPORT(name) __attribute__((export_name(name)))
GAME("add") double add(double a, double b);
GAME("say") void say(const char *text, int length, int *to);
GAME("rows") void rows_(int *to);
GAME("count") int count_(const void *rows, int count);
GAME("unit") int unit(void);
GAME("[method]unit-object.hp") int hp(int unit);
GAME("[method]unit-object.set-hp") void set_hp(int unit, int hp);
static char room[4096] __attribute__((aligned(8)));
static int used;
EXPORT("cabi_realloc") void *cabi_realloc(void *old, int was, int align, int size) { used = (used + align - 1) & -align; void *r = room + used; used += size; return r; }
static volatile double sum;
EXPORT("empty") void empty(int n) { for (int i = 0; i < n; i++) sum = i; }
EXPORT("number") void number(int n) { for (int i = 0; i < n; i++) sum = add(i, 2); }
EXPORT("text") void text(int n) { int to[2]; for (int i = 0; i < n; i++) { used = 0; say("hello world", 11, to); } }
EXPORT("rows") void rows(int n) { int to[2]; for (int i = 0; i < n; i++) { used = 0; rows_(to); } }
EXPORT("pass") void pass(int n) { int to[2]; used = 0; rows_(to); for (int i = 0; i < n; i++) count_((void *)to[0], to[1]); }
EXPORT("property") void property(int n) { int u = unit(); for (int i = 0; i < n; i++) sum = hp(u); }
EXPORT("write") void write(int n) { int u = unit(); for (int i = 0; i < n; i++) set_hp(u, i); }
