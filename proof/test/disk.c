// What a phone can do to files, for a real program: clang -shared -fPIC -O1 disk.c -o disk.so -ldl; LD_PRELOAD=disk.so DISK=FOLDER/ CERTAIN=FOLDER/ program.
// Only files right below DISK count. CERTAIN has them as they were at their last flush.
//   END_AT=N    the system ends the app at the call N that changes the disk, a write half done. All that was written stays.
//   DARK_AT=N   the battery dies there: each file is again as it was at its last flush, or gone.
//   FAIL_AT=N   that call and the one behind it are an error, and the program goes on.
//   BUSY_AT=N   another program has the file at the opening N, when this one does not hold it.
//   COUNTS=FILE gets a line for each change and each opening.
#define _GNU_SOURCE
#include <dirent.h>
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

static int changes, openings;
#define REAL(name) static __typeof__(name) *real; if (!real) real = dlsym(RTLD_NEXT, #name)
static int (*real_open)(const char *, int, ...);
static const char *mine(const char *path) { const char *f = getenv("DISK"); size_t n = f ? strlen(f) : 0; return n && path && !strncmp(path, f, n) && path[n] && !strchr(path + n, '/') ? path + n : 0; }
static const char *of(int fd, char *path) { char link[64]; snprintf(link, 64, "/proc/self/fd/%d", fd); ssize_t n = readlink(link, path, 4095); if (n < 0) return 0; path[n] = 0; return mine(path); }
static int at(const char *what, int n) { const char *v = getenv(what); return v && atoi(v) == n; }

static void copy(const char *from, const char *to) {
  static ssize_t (*real)(int, const void *, size_t); if (!real) real = dlsym(RTLD_NEXT, "write");
  if (!real_open) real_open = dlsym(RTLD_NEXT, "open64");
  int a = real_open(from, O_RDONLY), b = real_open(to, O_WRONLY | O_CREAT | O_TRUNC, 0644); char part[65536]; ssize_t n;
  while (a >= 0 && b >= 0 && (n = read(a, part, sizeof part)) > 0) real(b, part, n);
  close(a); close(b);
}
static void dark(void) {
  static int (*gone)(const char *); if (!gone) gone = dlsym(RTLD_NEXT, "unlink");
  const char *f = getenv("DISK"), *c = getenv("CERTAIN"); char a[4096], b[4096]; struct dirent *e; DIR *d = opendir(f);
  while (d && (e = readdir(d))) if (e->d_name[0] != '.') { snprintf(a, 4096, "%s%s", f, e->d_name); snprintf(b, 4096, "%s%s", c, e->d_name); struct stat s; if (stat(a, &s) || !S_ISREG(s.st_mode)) continue; if (access(b, F_OK)) gone(a); else copy(b, a); }
  // What was deleted, and nothing flushed that.
  d = opendir(c); while (d && (e = readdir(d))) if (e->d_name[0] != '.') { snprintf(a, 4096, "%s%s", f, e->d_name); snprintf(b, 4096, "%s%s", c, e->d_name); if (access(a, F_OK)) copy(b, a); }
}
static void count(const char *what, int n, const char *name) { const char *log = getenv("COUNTS"); if (!log) return; FILE *f = fopen(log, "a"); if (f) { fprintf(f, "%s %d %s\n", what, n, name); fclose(f); } }
// 0: it goes on. 1: the call is an error. 2: end now.
static int turn(const char *what, const char *name) {
  int n = __sync_add_and_fetch(&changes, 1); char said[64]; snprintf(said, 64, "change %s", what); count(said, n, name);
  return at("END_AT", n) || at("DARK_AT", n) ? 2 : at("FAIL_AT", n) || at("FAIL_AT", n - 1) ? 1 : 0;
}
static void end(void) { if (at("DARK_AT", changes)) dark(); kill(getpid(), SIGKILL); pause(); }
#define TURN(what, name, half) { int t = turn(what, name); if (t) { half; if (t == 2) end(); errno = EIO; return -1; } }

int unlink(const char *p) { REAL(unlink); const char *m = mine(p); if (m && !access(p, F_OK)) TURN("delete", m, ) return real(p); }
int fsync(int fd) {
  REAL(fsync); char p[4096], c[4096]; const char *m = of(fd, p); if (m) TURN("flush", m, )
  int r = real(fd); if (m && !r) { snprintf(c, 4096, "%s%s", getenv("CERTAIN"), m); copy(p, c); } return r;
}
int ftruncate64(int fd, off64_t n) { REAL(ftruncate64); char p[4096]; const char *m = of(fd, p); if (m) TURN("empty", m, ) return real(fd, n); }
int ftruncate(int fd, off_t n) { return ftruncate64(fd, n); }
ssize_t pwrite64(int fd, const void *b, size_t n, off64_t o) { REAL(pwrite64); char p[4096]; const char *m = of(fd, p); if (m) TURN("write", m, real(fd, b, n / 2, o)) return real(fd, b, n, o); }
ssize_t pwrite(int fd, const void *b, size_t n, off_t o) { return pwrite64(fd, b, n, o); }
ssize_t write(int fd, const void *b, size_t n) { REAL(write); char p[4096]; const char *m = of(fd, p); if (m) TURN("write", m, real(fd, b, n / 2)) return real(fd, b, n); }

static int held(const char *path) { char p[4096]; for (int fd = 3; fd < 400; fd++) if (of(fd, p) && !strcmp(p, path)) return 1; return 0; }
static int opened(const char *p, int flags, mode_t mode) {
  if (!real_open) real_open = dlsym(RTLD_NEXT, "open64");
  const char *m = mine(p); int is = m && !access(p, F_OK);
  if (is) { int n = __sync_add_and_fetch(&openings, 1); count("opening", n, m); if (at("BUSY_AT", n) && !held(p)) { errno = EACCES; return -1; } }
  if (m && (flags & O_TRUNC || (flags & O_CREAT && !is))) TURN(is ? "empty" : "create", m, )
  return real_open(p, flags, mode);
}
#define OPEN(name) int name(const char *p, int flags, ...) { va_list a; va_start(a, flags); mode_t m = va_arg(a, int); va_end(a); return opened(p, flags, m); }
OPEN(open)
OPEN(open64)
