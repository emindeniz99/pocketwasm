// What QuickJS takes from its system, for a module that has only the time: the compiler reads this before each file.
#include <stdio.h>
#include <time.h>
// Lines for who works on QuickJS. With them the module asks for files, a clock to wait for and an end of the process.
#define printf(...) ((void)0)
#define fprintf(...) ((void)0)
#define putchar(c) ((void)(c))
#define fputc(c, f) ((void)(c), (void)(f))
#define fwrite(from, size, count, f) ((void)(from), (void)(f))
// The time zone of scripts is UTC, whatever the game gives as TZ.
#define localtime_r gmtime_r
// The C library locks a file before it writes a number into a text, and can wait there for another thread. There is none, and with the wait the module would ask for a clock to wait for.
__attribute__((weak)) int __lockfile(FILE *f) { return 0; }
__attribute__((weak)) void __unlockfile(FILE *f) { }
