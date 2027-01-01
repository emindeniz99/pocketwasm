// What the library of C asks of WASI, answered here: the module then wants nothing from outside but game.call. There are no files, no environment, and what is written goes nowhere. The clock goes a millisecond at each look, so a wait ends, and it is no time that a plugin can use. Random bytes begin with what secret got: .NET takes them for its tables of texts, and who knows them can make texts that all land in one place of such a table. No answer depends on them.
#include <stdint.h>
#include <string.h>
#include <wasi/api.h>
// The names of the imports themselves; everything is a number there.
#define ANSWERS(name) int32_t __imported_wasi_snapshot_preview1_##name
#define BAD __WASI_ERRNO_BADF

static __wasi_timestamp_t now;

ANSWERS(environ_sizes_get)(__wasi_size_t *count, __wasi_size_t *bytes) { *count = 0; *bytes = 0; return 0; }
ANSWERS(environ_get)(int32_t places, int32_t bytes) { return 0; }
ANSWERS(clock_time_get)(int32_t id, int64_t precision, __wasi_timestamp_t *to) { *to = now += 1000000; return 0; }
ANSWERS(fd_close)(int32_t fd) { return BAD; }
ANSWERS(fd_fdstat_get)(int32_t fd, int32_t to) { return BAD; }
ANSWERS(fd_prestat_get)(int32_t fd, int32_t to) { return BAD; }
ANSWERS(fd_prestat_dir_name)(int32_t fd, int32_t path, int32_t length) { return BAD; }
ANSWERS(fd_read)(int32_t fd, int32_t iovs, int32_t count, int32_t read) { return BAD; }
ANSWERS(fd_seek)(int32_t fd, int64_t offset, int32_t whence, int32_t to) { return BAD; }
ANSWERS(fd_write)(int32_t fd, const __wasi_ciovec_t *iovs, int32_t count, __wasi_size_t *written) {
  *written = 0;
  for (int32_t i = 0; i < count; i++) *written += iovs[i].buf_len;
  return 0;
}
ANSWERS(path_filestat_get)(int32_t fd, int32_t flags, int32_t path, int32_t length, int32_t to) { return BAD; }
ANSWERS(path_unlink_file)(int32_t fd, int32_t path, int32_t length) { return BAD; }
ANSWERS(poll_oneoff)(const __wasi_subscription_t *in, __wasi_event_t *out, int32_t count, __wasi_size_t *events) {
  memset(out, 0, count * sizeof *out);
  for (int32_t i = 0; i < count; i++) out[i].userdata = in[i].userdata, out[i].type = in[i].u.tag;
  *events = count;
  return 0;
}
_Noreturn void __imported_wasi_snapshot_preview1_proc_exit(int32_t code) { __builtin_trap(); }
ANSWERS(sched_yield)(void) { return 0; }

// The server calls it before _initialize with a number that nobody outside knows. splitmix64 from there.
static uint64_t secret = 7;
__attribute__((export_name("secret"))) void set_secret(uint32_t low, uint32_t high) { secret = (uint64_t)high << 32 | low; }
ANSWERS(random_get)(uint8_t *to, int32_t length) {
  for (int32_t i = 0; i < length; i += 8) {
    uint64_t x = secret += 0x9E3779B97F4A7C15;
    x = (x ^ x >> 30) * 0xBF58476D1CE4E5B9;
    x = (x ^ x >> 27) * 0x94D049BB133111EB;
    x ^= x >> 31;
    memcpy(to + i, &x, length - i < 8 ? length - i : 8);
  }
  return 0;
}

// .NET names it for sockets, which nobody opens here.
const char *gai_strerror(int code) { return ""; }
