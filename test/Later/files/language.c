// A language of a later year, as a plugin for an app that knows nothing of it: samples/joins/tiny.c with three programs in it, which it walks through and then translates into WebAssembly on the device. Made with samples/joins/build.sh.
// play() says how long each took and gives how many results are wrong, and 100 more when the app joins nothing. frame() makes a new program each time, translates it, calls it and lets go of it. wrong() gives the wrong ones of frame(), and rounds() how many there were.
#include "../../../samples/joins/tiny.c"
#define APP(name) __attribute__((import_module("app"), import_name(#name)))
APP(time) long long app_time(int which);
APP(move) int app_move(int stream, const char *at, int length, int writes, long long place);

static const char programs[] =
  "fn fib(n) { if (n < 2) { return n; } return fib(n - 1) + fib(n - 2); }"
  "fn primes(n) { i = 2; count = 0; while (i < n) { k = 2; good = 1; while (k * k < i + 1 && good) { if (i % k == 0) { good = 0; } k = k + 1; } count = count + good; i = i + 1; } return count; }"
  "fn collatz(n) { most = 0; while (n > 1) { x = n; steps = 0; while (x != 1) { if (x % 2 == 0) { x = x / 2; } else { x = 3 * x + 1; } steps = steps + 1; } if (steps > most) { most = steps; } n = n - 1; } return most; }";
static const char *const names[] = { "fib(20)", "primes(3000)", "collatz(1000)" };
static const int arguments[] = { 20, 3000, 1000 }, results[] = { 6765, 430, 178 };

static char line[300];
static int at;
static void put(const char *s) { while (*s && at < 290) line[at++] = *s++; }
static void put_number(unsigned n) { char d[12]; int i = 11; d[11] = 0; do d[--i] = '0' + n % 10; while (n /= 10); put(d + i); }
// Milliseconds with two places behind the point.
static void put_time(long long nanoseconds) { unsigned n = nanoseconds / 10000; put_number(n / 100); put("."); line[at++] = '0' + n / 10 % 10; line[at++] = '0' + n % 10; put(" ms"); }
static void say(void) { line[at++] = '\n'; app_move(1, line, at, 1, -1); at = 0; }
static void give(const char *s) { int i = 0; do text()[i] = s[i]; while (s[i++]); }

// The best of three.
static long long play_one(int i, int *bad) {
  long long best = -1;
  for (int k = 0; k < 3; k++) { long long from = app_time(1); if (run(i, arguments[i]) != results[i]) ++*bad; from = app_time(1) - from; if (best < 0 || from < best) best = from; }
  return best;
}

EXPORT(play) int play(void) {
  long long walked[3];
  int bad = 0;
  give(programs);
  if (read()) return 99;
  for (int i = 0; i < 3; i++) walked[i] = play_one(i, &bad);
  long long from = app_time(1);
  int bytes = translate_all();
  from = app_time(1) - from;
  if (!bytes && problem) { put(problem); say(); return 98; }
  if (bytes) { put("translated into "); put_number(bytes); put(" bytes and joined in "); put_time(from); } else put("this app joins nothing, so it walks");
  say();
  for (int i = 0; i < 3; i++) { long long fast = play_one(i, &bad); put(names[i]); put(": "); put_time(walked[i]); if (bytes) { put(", translated "); put_time(fast); put(", "); put_number(walked[i] / (fast ? fast : 1)); put(" times as fast"); } say(); }
  return bad + (bytes ? 0 : 100);
}

static int count_of_rounds, count_of_wrong;
EXPORT(rounds) int rounds(void) { return count_of_rounds; }
EXPORT(wrong) int wrong_ones(void) { return count_of_wrong; }
EXPORT(frame) void frame(void) {
  int n = ++count_of_rounds % 1000;
  give("fn f(n) { i = 0; while (i < 100) { i = i + 1; n = n + 000; } return n; }");
  char *digits = text() + 54;
  digits[0] = '0' + n / 100; digits[1] = '0' + n / 10 % 10; digits[2] = '0' + n % 10;
  if (read() || (!translate_all() && has_join()) || run(0, 7) != 7 + 100 * n) count_of_wrong++;
}
