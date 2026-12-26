// For join-component: what a call from one component to another keeps, and the handles of resources: which table a handle is of, what it stands for, and whether it is the owner. One list for all instances, so a handle that crosses keeps its number. clang makes a module with a memory of its own, which goes behind the others.
typedef unsigned u32;
typedef unsigned long long u64;
#define OUT(name) __attribute__((export_name(#name))) name

typedef struct { u32 table, thing, owns, next; } Handle;
extern Handle __heap_base[];
static u32 count = 1, room, unused;

static Handle *at(u32 table, u32 i) {
	if (i - 1 >= count - 1 || __heap_base[i].table != table + 1) __builtin_trap();
	return &__heap_base[i];
}

u32 OUT(give)(u32 table, u32 thing, u32 owns) {
	u32 i = unused;
	if (i) unused = __heap_base[i].next;
	else {
		if (!room) room = ((__builtin_wasm_memory_size(0) << 16) - (u32)__heap_base) / sizeof(Handle);
		if (count == room) {
			if (__builtin_wasm_memory_grow(0, 1) == -1) __builtin_trap();
			room += 65536 / sizeof(Handle);
		}
		i = count++;
	}
	__heap_base[i] = (Handle){table + 1, thing, owns, 0};
	return i;
}

u32 OUT(thing)(u32 table, u32 i) { return at(table, i)->thing; }

// The thing, and in the upper half whether it has to be destroyed.
u64 OUT(drop)(u32 table, u32 i) {
	Handle *one = at(table, i);
	u64 r = one->thing | (u64)one->owns << 32;
	one->table = 0; one->next = unused; unused = i;
	return r;
}

u32 OUT(pass)(u32 i, u32 from, u32 to) {
	Handle *one = at(from, i);
	if (!one->owns) __builtin_trap();
	one->table = to + 1;
	return i;
}

static u64 calls[64];
static u32 deep;
void OUT(enter)(u32 a, u32 b) { if (deep == 64) __builtin_trap(); calls[deep++] = a | (u64)b << 32; }
u64 OUT(leave)(void) { return calls[--deep]; }
