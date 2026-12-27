// The guests of Formats.cs that need no library, one for each FORMAT: the layout of the canonical ABI, bytes in an order of our own, handles as numbers, handles as externref.
// All of them read every field that they get: the sum of what they saw goes back to C#, which compares it.
#define GAME(name) __attribute__((import_module("game"), import_name(name)))
#define EXPORT(name) __attribute__((export_name(name)))
typedef unsigned char u8;
static double sum;
static char room[4096] __attribute__((aligned(8)));
static const char hello[] = "hello world";
#define LOOP for (int i = 0; i < n; i++)
EXPORT("empty") double empty(int n) { volatile double x = 0; LOOP x = i; return x; }

#if FORMAT == 0 // the canonical ABI, with a class that has [Guest]
#define WIT(name) __attribute__((import_module("guest:b/b"), import_name(name)))
typedef struct { const char *name; int length, price; double weight; } Row;
WIT("add") double add(double a, double b);
WIT("say") void say(const char *text, int length, int *to);
WIT("rows") void rows_(int *to);
WIT("count") int count_(const Row *rows, int count);
static int used;
EXPORT("cabi_realloc") void *cabi_realloc(void *old, int was, int align, int size) { used = (used + align - 1) & -align; void *r = room + used; used += size; return r; }
EXPORT("number") double number(int n) { sum = 0; LOOP sum += add(i, 2); return sum; }
EXPORT("text") double text(int n) { int to[2]; sum = 0; LOOP { used = 0; say(hello, 11, to); sum += to[1] + *(u8 *)to[0]; } return sum; }
static void see(const Row *r, int count) { for (int k = 0; k < count; k++) sum += r[k].length + (u8)r[k].name[0] + r[k].price + r[k].weight; }
EXPORT("rows") double rows(int n) { int to[2]; sum = 0; LOOP { used = 0; rows_(to); see((Row *)to[0], to[1]); } return sum; }
EXPORT("pass") double pass(int n) {
  static Row ten[10]; sum = 0;
  LOOP { for (int k = 0; k < 10; k++) ten[k] = (Row){hello, 7, k * 100, k + 0.5}; sum += count_(ten, 10); }
  return sum;
}
// 1,000 places of things in the scene, which C# reads in each frame: as a list that a plugin offers, and where they lie.
static float spots[3000];
static int all[2] = {(int)spots, 1000};
EXPORT("guest:places/places#all") int *places(int frame) { for (int i = 0; i < 3000; i++) spots[i] = i + frame; return all; }

#elif FORMAT == 1 // one door, and bytes: numbers as they are, a text after its length, a record after its length, so that an old reader can jump over what is new
GAME("call") int call(int function, const void *from, int length, void *to, int room);
typedef struct { double x; } __attribute__((packed)) Double;
typedef struct { int x; } __attribute__((packed)) Int;
#define PUT(type, v) (((type *)at)->x = (v), at += sizeof(type))
#define GET(type) (at += sizeof(type), ((type *)(at - sizeof(type)))->x)
static u8 *put_text(u8 *at, const char *text, int length) { PUT(Int, length); __builtin_memcpy(at, text, length); return at + length; }
EXPORT("number") double number(int n) { sum = 0; LOOP { u8 *at = (u8 *)room; PUT(Double, i); PUT(Double, 2); call(0, room, 16, room, sizeof room); sum += *(double *)room; } return sum; }
EXPORT("text") double text(int n) { sum = 0; LOOP { u8 *at = put_text((u8 *)room, hello, 11); call(1, room, at - (u8 *)room, room, sizeof room); sum += *(int *)room + (u8)room[4]; } return sum; }
EXPORT("rows") double rows(int n) {
  sum = 0;
  LOOP {
    call(2, room, 0, room, sizeof room);
    u8 *at = (u8 *)room;
    for (int count = GET(Int); count > 0; count--) {
      int size = GET(Int); u8 *end = at + size;
      int length = GET(Int); sum += length + at[0]; at += length;
      sum += GET(Int); sum += GET(Double);
      at = end;
    }
  }
  return sum;
}
EXPORT("pass") double pass(int n) {
  sum = 0;
  LOOP {
    u8 *at = (u8 *)room; PUT(Int, 10);
    for (int k = 0; k < 10; k++) { u8 *start = at; at = put_text(at + 4, hello, 7); PUT(Int, k * 100); PUT(Double, k + 0.5); ((Int *)start)->x = at - start - 4; }
    call(3, room, at - (u8 *)room, room, sizeof room);
    sum += *(int *)room;
  }
  return sum;
}

#else // a function for each thing that is asked: a list is a number, or with FORMAT 3 an externref
#if FORMAT == 3
typedef __externref_t Handle;
#define DROP(h)
#else
typedef int Handle;
GAME("drop") void drop(Handle list);
#define DROP(h) drop(h)
#endif
GAME("add") double add(double a, double b);
GAME("say") int say(const char *text, int length, char *to, int room);
GAME("rows") Handle rows_(void);
GAME("rows-new") Handle rows_new(void);
GAME("rows-length") int rows_length(Handle list);
GAME("row-name") int row_name(Handle list, int i, char *to, int room);
GAME("row-price") int row_price(Handle list, int i);
GAME("row-weight") double row_weight(Handle list, int i);
GAME("rows-add") void rows_add(Handle list, const char *name, int length, int price, double weight);
GAME("count") int count_(Handle list);
EXPORT("number") double number(int n) { sum = 0; LOOP sum += add(i, 2); return sum; }
EXPORT("text") double text(int n) { sum = 0; LOOP { sum += say(hello, 11, room, sizeof room); sum += (u8)room[0]; } return sum; }
EXPORT("rows") double rows(int n) {
  sum = 0;
  LOOP {
    Handle list = rows_();
    for (int k = 0, count = rows_length(list); k < count; k++) { sum += row_name(list, k, room, sizeof room); sum += (u8)room[0]; sum += row_price(list, k); sum += row_weight(list, k); }
    DROP(list);
  }
  return sum;
}
EXPORT("pass") double pass(int n) {
  sum = 0;
  LOOP { Handle list = rows_new(); for (int k = 0; k < 10; k++) rows_add(list, hello, 7, k * 100, k + 0.5); sum += count_(list); DROP(list); }
  return sum;
}
#endif
