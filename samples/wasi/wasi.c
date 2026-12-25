// WASI preview 1 as a plugin: what programs of C, Rust and others need to start and to print, over eight functions of the game. No files and no network. run.sh compiles it, to about 1 KB.
// It works in the memory of the program that calls it, which it imports. So it has nothing of its own there: no variables and no stack, only what fits into locals. run.sh looks whether that is so.
typedef unsigned char u8;
typedef unsigned u32;
typedef unsigned long long u64;
// A program may point anywhere.
typedef u32 __attribute__((aligned(1))) any32;
typedef u64 __attribute__((aligned(1))) any64;

#define GAME(name) __attribute__((import_module("game"), import_name(#name))) extern
#define WASI(name) __attribute__((export_name(#name)))
enum { SUCCESS = 0, BAD_FILE = 8, INVALID = 28, ARGUMENTS = 0, ENVIRONMENT = 1 };

// How many texts there are in the upper half, and the bytes of all of them, each with a 0 behind it.
GAME(texts_size) u64 texts_size(u32 which);
GAME(texts) void texts(u32 which, u8 *to);
GAME(write) void write(u32 stream, const u8 *from, u32 size);
// How many bytes came, at most size.
GAME(read) u32 read(u8 *to, u32 size);
GAME(random) void random(u8 *to, u32 size);
// Nanoseconds: since 1970 for clock 0, else from any start.
GAME(clock) u64 clock(u32 which);
GAME(exit) void exit(u32 code);

static u32 sizes(u32 which, any32 *count, any32 *bytes)
{
	u64 size = texts_size(which);
	*count = size >> 32; *bytes = size;
	return SUCCESS;
}

static u32 list(u32 which, any32 *places, u8 *to)
{
	texts(which, to);
	for (u32 left = texts_size(which) >> 32; left > 0; left--)
	{
		*places++ = (u32)to;
		while (*to++) { }
	}
	return SUCCESS;
}

WASI(args_sizes_get) u32 args_sizes_get(any32 *count, any32 *bytes) { return sizes(ARGUMENTS, count, bytes); }
WASI(args_get) u32 args_get(any32 *places, u8 *to) { return list(ARGUMENTS, places, to); }
WASI(environ_sizes_get) u32 environ_sizes_get(any32 *count, any32 *bytes) { return sizes(ENVIRONMENT, count, bytes); }
WASI(environ_get) u32 environ_get(any32 *places, u8 *to) { return list(ENVIRONMENT, places, to); }

WASI(clock_res_get) u32 clock_res_get(u32 which, any64 *to) { *to = 1000; return SUCCESS; }
WASI(clock_time_get) u32 clock_time_get(u32 which, u64 precision, any64 *to)
{
	if (which > 3) return INVALID;
	*to = clock(which);
	return SUCCESS;
}

WASI(random_get) u32 random_get(u8 *to, u32 size) { random(to, size); return SUCCESS; }
WASI(proc_exit) void proc_exit(u32 code) { exit(code); }
WASI(sched_yield) u32 sched_yield(void) { return SUCCESS; }

// The buffers are a list of places and sizes.
WASI(fd_write) u32 fd_write(u32 stream, const any32 *buffers, u32 count, any32 *written)
{
	if (stream != 1 && stream != 2) return BAD_FILE;
	u32 all = 0;
	for (; count > 0; count--, buffers += 2)
	{
		write(stream, (const u8 *)buffers[0], buffers[1]);
		all += buffers[1];
	}
	*written = all;
	return SUCCESS;
}

WASI(fd_read) u32 fd_read(u32 stream, const any32 *buffers, u32 count, any32 *got)
{
	if (stream != 0) return BAD_FILE;
	u32 all = 0;
	for (; count > 0; count--, buffers += 2)
	{
		u32 size = buffers[1], more = read((u8 *)buffers[0], size);
		all += more;
		if (more < size) break;
	}
	*got = all;
	return SUCCESS;
}

// A stream that is no file: reading and writing are allowed, moving in it is not.
WASI(fd_fdstat_get) u32 fd_fdstat_get(u32 stream, any64 *to)
{
	if (stream > 2) return BAD_FILE;
	to[0] = 2; to[1] = 0x42; to[2] = 0;
	return SUCCESS;
}

WASI(fd_close) u32 fd_close(u32 stream) { return BAD_FILE; }
WASI(fd_prestat_get) u32 fd_prestat_get(u32 stream, u8 *to) { return BAD_FILE; }
WASI(fd_prestat_dir_name) u32 fd_prestat_dir_name(u32 stream, u8 *to, u32 size) { return BAD_FILE; }
