// WASI preview 1 over the functions of the class Services. It works in the memory of the program and has none of its own, so it must stay without data and without a stack in memory: build.sh looks at that.
#include <stdint.h>
#define APP(name) __attribute__((import_module("app"), import_name(#name))) extern
#define WASI(name) __attribute__((export_name(#name))) int name
typedef uint8_t u8; typedef uint16_t u16; typedef uint32_t u32; typedef int64_t i64; typedef uint64_t u64;

APP(text) int text(int which, int i, void *to, int room);
APP(time) i64 time(int clock);
APP(random) void random_(void *to, u32 length);
APP(sleep) void sleep_(i64 nanoseconds);
APP(exit) void exit_(int code);
APP(kind) int kind(int file);
APP(open) int open_(int folder, const void *path, u32 length, int how);
APP(close) int close_(int file, int as);
APP(note) i64 note(int file, i64 new);
APP(move) int move(int file, const void *at, u32 length, int write, i64 offset);
APP(seek) i64 seek(int file, i64 offset, int from);
APP(size) i64 size(int file, i64 new);
APP(change) int change(int what, int folder, const void *path, u32 length, int folder2, const void *path2, u32 length2);
APP(entry) int entry(int folder, u32 i, void *to, u32 room);
APP(info) int info(int folder, const void *path, u32 length, void *to);
APP(times) int times(int folder, const void *path, u32 length, i64 read, i64 written);

enum { SUCCESS = 0, BADF = 8, INVAL = 28, ISDIR = 31, NAMETOOLONG = 37, NOTDIR = 54, NOTSOCK = 57, NOTSUP = 58, SPIPE = 70 };
enum { READS = 16, WRITES = 32, APPEND = 1 };
enum { STREAM = 2, FOLDER = 3, FILE_ = 4 };

// A number of the program, which need not be aligned.
#define AT(type, at) (((struct { type x; } __attribute__((packed)) *)(at))->x)

static int fault(i64 r) { return r < 0 ? (int)-r : SUCCESS; }

// ---- texts, time, random bytes

static int sizes(int which, void *count, void *bytes) {
	int n = 0, all = 0, length;
	while ((length = text(which, n, 0, 0)) >= 0) { n++; all += length + 1; }
	AT(u32, count) = n; AT(u32, bytes) = all;
	return SUCCESS;
}

static int list(int which, u32 *places, u8 *to) {
	int length;
	for (int i = 0; (length = text(which, i, 0, 0)) >= 0; i++) {
		AT(u32, places + i) = (u32)to;
		text(which, i, to, length);
		to[length] = 0; to += length + 1;
	}
	return SUCCESS;
}

WASI(args_sizes_get)(void *count, void *bytes) { return sizes(0, count, bytes); }
WASI(args_get)(u32 *places, u8 *to) { return list(0, places, to); }
WASI(environ_sizes_get)(void *count, void *bytes) { return sizes(1, count, bytes); }
WASI(environ_get)(u32 *places, u8 *to) { return list(1, places, to); }

WASI(clock_res_get)(u32 clock, void *to) { if (clock > 3) return INVAL; AT(u64, to) = 1000; return SUCCESS; }
WASI(clock_time_get)(u32 clock, i64 precision, void *to) { if (clock > 3) return INVAL; AT(i64, to) = time(clock); return SUCCESS; }
WASI(random_get)(void *to, u32 length) { random_(to, length); return SUCCESS; }
WASI(sched_yield)(void) { return SUCCESS; }
WASI(proc_raise)(int signal) { return NOTSUP; }
__attribute__((export_name("proc_exit"))) void proc_exit(int code) { exit_(code); }

// ---- open files

// The rights of WASI are only told: C# decides what a file can do. Folders do not say that they can set a size.
#define FILE_RIGHTS 0x8E001BDLL
#define FOLDER_RIGHTS 0x7BFFE18LL

WASI(fd_fdstat_get)(int fd, u8 *to) {
	int k = kind(fd);
	if (k < 0) return -k;
	AT(u64, to) = k & 7;
	AT(u16, to + 2) = note(fd, -1);
	u64 rights = (k & 7) == FOLDER ? FOLDER_RIGHTS & ~(1 << 6 | 1 << 8 | 1 << 19) : (k & 7) == STREAM ? 0x8200008 : FILE_RIGHTS | (k & WRITES ? 1 << 8 | 1 << 22 : 0);
	AT(u64, to + 8) = rights | (k & READS ? 1 << 1 : 0) | (k & WRITES ? 1 << 6 : 0);
	AT(u64, to + 16) = (k & 7) == FOLDER ? 0xFFFFFFF : 0;
	return SUCCESS;
}

WASI(fd_fdstat_set_flags)(int fd, u32 flags) { return flags > 31 ? INVAL : fault(note(fd, flags & 0xFFFF)); }
WASI(fd_fdstat_set_rights)(int fd, i64 base, i64 inheriting) { int k = kind(fd); return k < 0 ? -k : NOTSUP; }
WASI(fd_close)(int fd) { return fault(close_(fd, -1)); }
WASI(fd_renumber)(int fd, int to) { return to < 0 ? BADF : fault(close_(fd, to)); }

static int isFile(int fd) { int k = kind(fd); return k < 0 ? -k : (k & 7) == FILE_ ? SUCCESS : (k & 7) == FOLDER ? BADF : SPIPE; }
WASI(fd_sync)(int fd) { int k = kind(fd); return k < 0 ? -k : (k & 7) == FILE_ ? fault(size(fd, -2)) : SUCCESS; }
WASI(fd_datasync)(int fd) { int e = isFile(fd); return e ? e : fault(size(fd, -2)); }
WASI(fd_advise)(int fd, i64 offset, i64 length, u32 advice) { return advice > 5 || offset < 0 || length < 0 ? INVAL : isFile(fd); }
WASI(fd_allocate)(int fd, i64 offset, i64 length) {
	int e = isFile(fd);
	if (e) return e;
	if (offset < 0 || length <= 0 || offset + length < 0) return INVAL;
	return offset + length > size(fd, -1) ? fault(size(fd, offset + length)) : SUCCESS;
}

static int all(int fd, const u32 *parts, u32 count, i64 offset, int write, void *done) {
	int n = 0;
	if (write && offset == -1 && note(fd, -1) & APPEND) offset = -2;
	// Without parts it still says what is wrong with the file.
	if (count == 0) n = move(fd, 0, 0, write, offset);
	for (u32 i = 0; i < count; i++) {
		u32 length = AT(u32, parts + 2 * i + 1);
		int r = move(fd, (void *)AT(u32, parts + 2 * i), length, write, offset);
		if (r < 0) { if (n > 0) break; return -r; }
		n += r;
		if (offset >= 0) offset += r;
		if ((u32)r < length) break;
	}
	if (n < 0) return -n;
	AT(u32, done) = n;
	return SUCCESS;
}

WASI(fd_read)(int fd, u32 *parts, u32 count, void *done) { return all(fd, parts, count, -1, 0, done); }
WASI(fd_write)(int fd, u32 *parts, u32 count, void *done) { return all(fd, parts, count, -1, 1, done); }
WASI(fd_pread)(int fd, u32 *parts, u32 count, i64 offset, void *done) { return offset < 0 ? INVAL : all(fd, parts, count, offset, 0, done); }
WASI(fd_pwrite)(int fd, u32 *parts, u32 count, i64 offset, void *done) { return offset < 0 ? INVAL : all(fd, parts, count, offset, 1, done); }

WASI(fd_seek)(int fd, i64 offset, u32 from, void *to) { i64 r = seek(fd, offset, from); if (r >= 0) AT(i64, to) = r; return fault(r); }
WASI(fd_tell)(int fd, void *to) { return fd_seek(fd, 0, 1, to); }

WASI(fd_prestat_get)(int fd, void *to) { if (fd != 3 || kind(3) != FOLDER) return BADF; AT(u64, to) = 1LL << 32; return SUCCESS; }
WASI(fd_prestat_dir_name)(int fd, u8 *to, u32 length) { if (fd != 3 || kind(3) != FOLDER) return BADF; if (length < 1) return NAMETOOLONG; to[0] = '/'; return SUCCESS; }

WASI(fd_readdir)(int fd, u8 *to, u32 room, u64 cookie, void *done) {
	int k = kind(fd);
	if (k < 0) return -k;
	if ((k & 7) != FOLDER) return NOTDIR;
	u32 used = 0;
	while (used < room) {
		int r = cookie > 0x7FFFFFFF ? -1 : entry(fd, cookie++, to + used, room - used);
		if (r == -1) break;
		if (r < 0) return -r;
		used = (u32)r > room - used ? room : used + r;
	}
	AT(u32, done) = used;
	return SUCCESS;
}

// ---- what a file is

static int setTimes(int fd, const u8 *path, u32 length, i64 read, i64 written, u32 flags) {
	// A time from 2^63 on is less than 0 here, and would mean that it stays.
	if (flags > 15 || (flags & 3) == 3 || (flags & 12) == 12 || (flags & 1 && read < 0) || (flags & 4 && written < 0)) return INVAL;
	i64 now = flags & 10 ? time(0) : 0;
	return fault(times(fd, path, length, flags & 1 ? read : flags & 2 ? now : -1, flags & 4 ? written : flags & 8 ? now : -1));
}

WASI(fd_filestat_get)(int fd, void *to) { return fault(info(fd, 0, -1, to)); }
WASI(fd_filestat_set_size)(int fd, i64 new) { return new < 0 ? INVAL : fault(size(fd, new)); }
WASI(fd_filestat_set_times)(int fd, i64 read, i64 written, u32 flags) { return setTimes(fd, 0, -1, read, written, flags); }
WASI(path_filestat_get)(int fd, u32 follow, u8 *path, u32 length, void *to) { return fault(info(fd, path, length, to)); }
WASI(path_filestat_set_times)(int fd, u32 follow, u8 *path, u32 length, i64 read, i64 written, u32 flags) { return setTimes(fd, path, length, read, written, flags); }

// ---- paths

WASI(path_open)(int fd, u32 follow, u8 *path, u32 length, u32 how, i64 rights, i64 inheriting, u32 flags, void *to) {
	if (how > 15 || flags > 31) return INVAL;
	// Before the file is made: a place outside of the memory ends the program here.
	AT(u32, to) = 0;
	int r = open_(fd, path, length, how | (rights & 1 << 1 ? READS : 0) | (rights & (1 << 6 | 1 << 8 | 1 << 22) ? WRITES : 0));
	if (r < 0) return -r;
	note(r, flags);
	AT(u32, to) = r;
	return SUCCESS;
}

WASI(path_unlink_file)(int fd, u8 *path, u32 length) { return fault(change(0, fd, path, length, 0, 0, 0)); }
WASI(path_create_directory)(int fd, u8 *path, u32 length) { return fault(change(1, fd, path, length, 0, 0, 0)); }
WASI(path_remove_directory)(int fd, u8 *path, u32 length) { return fault(change(2, fd, path, length, 0, 0, 0)); }
WASI(path_rename)(int fd, u8 *path, u32 length, int fd2, u8 *path2, u32 length2) { return fault(change(3, fd, path, length, fd2, path2, length2)); }

// There are no links. A library that asks where one leads gets the answer for a file that is none.
WASI(path_link)(int fd, u32 follow, u8 *path, u32 length, int fd2, u8 *path2, u32 length2) { return NOTSUP; }
WASI(path_symlink)(u8 *path, u32 length, int fd, u8 *path2, u32 length2) { return NOTSUP; }
WASI(path_readlink)(int fd, u8 *path, u32 length, u8 *to, u32 room, void *done) {
	int r = open_(fd, path, length, READS);
	if (r < 0) return -r;
	close_(r, -1);
	return INVAL;
}

// ---- waiting

// How long a clock still waits, with the time of both clocks at the start of the call.
static i64 wait(const u8 *one, i64 now, i64 since) {
	i64 until = AT(i64, one + 24);
	if (AT(u16, one + 40) & 1) { until -= AT(u32, one + 16) ? since : now; return until < 0 ? 0 : until; }
	return until < 0 ? INT64_MAX : until;
}

WASI(poll_oneoff)(const u8 *in, u8 *out, u32 count, void *done) {
	if (count == 0) return INVAL;
	u32 n = 0;
	i64 least = INT64_MAX, now = time(0), since = time(1);
	// Files and streams are ready at any time, so it sleeps only when the program waits for nothing else, until the first clock.
	for (int clocks = 0; clocks < 2 && n == 0; clocks++) {
		if (clocks) sleep_(least);
		for (u32 i = 0; i < count; i++) {
			const u8 *one = in + 48 * i;
			u32 tag = one[8];
			if (tag > 2) return INVAL;
			i64 left = tag ? 0 : wait(one, now, since);
			if (!clocks && !tag && left < least) least = left;
			if ((tag == 0) != clocks || (clocks && left > least)) continue;
			u8 *event = out + 32 * n++;
			int k = tag ? kind(AT(u32, one + 16)) : 0;
			u64 name = AT(u64, one);
			AT(u64, event) = name;
			AT(u64, event + 8) = (k < 0 ? -k : 0) | tag << 16;
			AT(u64, event + 16) = tag && k > 0 ? 1 : 0;
			AT(u64, event + 24) = 0;
		}
	}
	AT(u32, done) = n;
	return SUCCESS;
}

// ---- the network, which there is not

static int noSocket(int fd) { int k = kind(fd); return k < 0 ? -k : NOTSOCK; }
WASI(sock_accept)(int fd, u32 flags, void *to) { return noSocket(fd); }
WASI(sock_recv)(int fd, void *parts, u32 count, u32 flags, void *done, void *flagsTo) { return noSocket(fd); }
WASI(sock_send)(int fd, void *parts, u32 count, u32 flags, void *done) { return noSocket(fd); }
WASI(sock_shutdown)(int fd, u32 how) { return noSocket(fd); }
