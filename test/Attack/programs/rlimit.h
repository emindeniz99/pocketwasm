// For pcre2test: WASI has no limits of a process.
#ifndef RLIMIT_STACK
#define RLIMIT_STACK 3
struct rlimit { unsigned long rlim_cur, rlim_max; };
static inline int getrlimit(int what, struct rlimit *r) { return -1; }
static inline int setrlimit(int what, const struct rlimit *r) { return -1; }
#endif
