// Ends the program at one chosen call that changes the disk: clang -shared -fPIC -O1 cut.c -o cut.so -ldl; LD_PRELOAD=cut.so CUT_FOLDER=/x/ CUT_AT=N program.
// Only calls on files below CUT_FOLDER count. A write that is chosen writes half of its bytes first, or none with CUT_NONE=1, or so many blocks of 4 KB with CUT_BLOCKS. CUT_LOG gets one line for each call. CUT_FULL=1: the device has no room from that call on, and the program goes on.
#define _GNU_SOURCE
#include <dlfcn.h>
#include <errno.h>
#include <fcntl.h>
#include <signal.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

static int count;
#define REAL(name) static __typeof__(name) *real; if (!real) real = dlsym(RTLD_NEXT, #name)
static int mine(const char *path) { const char *f = getenv("CUT_FOLDER"); return f && path && !strncmp(path, f, strlen(f)); }
static int open_file(int fd) { char link[64], path[4096]; snprintf(link, 64, "/proc/self/fd/%d", fd); ssize_t n = readlink(link, path, 4095); if (n < 0) return 0; path[n] = 0; return mine(path); }
static int full(void) { static int is = -1; if (is < 0) is = getenv("CUT_FULL") != 0; return is; }
static size_t part(size_t n) { const char *b = getenv("CUT_BLOCKS"); size_t blocks = b ? atoi(b) * 4096 : 0; return getenv("CUT_NONE") ? 0 : blocks && blocks < n ? blocks : n / 2; }
// Whether it is the turn of this call.
static int turn(const char *what, const char *path) {
  int n = __sync_add_and_fetch(&count, 1); const char *at = getenv("CUT_AT"), *log = getenv("CUT_LOG");
  if (log) { FILE *f = fopen(log, "a"); if (f) { fprintf(f, "%d %s %s\n", n, what, path ? path : ""); fclose(f); } }
  return at && (full() ? n >= atoi(at) : n == atoi(at));
}
static void end(void) { kill(getpid(), SIGKILL); pause(); }

int rename(const char *a, const char *b) { REAL(rename); if (mine(a) && turn("rename", b) && !full()) end(); return real(a, b); }
int unlink(const char *a) { REAL(unlink); if (mine(a) && turn("unlink", a) && !full()) end(); return real(a); }
int link(const char *a, const char *b) { REAL(link); if (mine(b) && turn("link", b)) { if (!full()) end(); errno = ENOSPC; return -1; } return real(a, b); }
int fsync(int fd) { REAL(fsync); if (open_file(fd) && turn("fsync", 0)) { if (!full()) end(); errno = ENOSPC; return -1; } return real(fd); }
int ftruncate64(int fd, off64_t n) { REAL(ftruncate64); if (open_file(fd) && turn("ftruncate", 0)) { if (!full()) end(); if (n) { errno = ENOSPC; return -1; } } return real(fd, n); }
int ftruncate(int fd, off_t n) { return ftruncate64(fd, n); }
ssize_t pwrite64(int fd, const void *b, size_t n, off64_t at) { REAL(pwrite64); if (open_file(fd) && turn("write", 0)) { real(fd, b, part(n), at); if (!full()) end(); errno = ENOSPC; return -1; } return real(fd, b, n, at); }
ssize_t pwrite(int fd, const void *b, size_t n, off_t at) { return pwrite64(fd, b, n, at); }
ssize_t write(int fd, const void *b, size_t n) { REAL(write); if (open_file(fd) && turn("write", 0)) { real(fd, b, part(n)); if (!full()) end(); errno = ENOSPC; return -1; } return real(fd, b, n); }
static int opened(int how, const char *p, int flags, mode_t mode) {
  static int (*real)(const char *, int, ...); if (!real) real = dlsym(RTLD_NEXT, "open64");
  if ((flags & O_CREAT) && mine(p) && access(p, F_OK) && turn("create", p)) { if (!full()) end(); errno = ENOSPC; return -1; }
  return real(p, flags, mode);
}
#define OPEN(name) int name(const char *p, int flags, ...) { va_list a; va_start(a, flags); mode_t m = va_arg(a, int); va_end(a); return opened(0, p, flags, m); }
OPEN(open)
OPEN(open64)
