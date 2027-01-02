// ---- memory that lives longer than a call: pieces of 16, 32, 64 ... bytes, and a list of the free ones of each size

typedef struct Room { struct Room *next; u32 size, pad; } Room;
static Room *freeRooms[28];
static u8 *chunk;
static u32 chunkLeft;

static void *room(u32 bytes) {
	int k = 4;
	while (k < 27 && (1u << k) < bytes + 8) k++;
	if (k == 27) __builtin_trap();
	Room *r = freeRooms[k];
	if (r) { freeRooms[k] = r->next; return &r->size + 1; }
	u8 *at;
	if (k >= 16) at = grow(1 << (k - 16));
	else {
		if (chunkLeft < 1u << k) { chunk = grow(1); chunkLeft = 1 << 16; }
		at = chunk; chunk += 1 << k; chunkLeft -= 1 << k;
	}
	((u32 *)at)[1] = k;
	return at + 8;
}
static void leaveRoom(void *p) {
	if (!p) return;
	Room *r = (Room *)((u8 *)p - 8);
	u32 k = r->size;
	r->next = freeRooms[k]; freeRooms[k] = r;
}
#define NEW(type) ((type *)__builtin_memset(room(sizeof(type)), 0, sizeof(type)))
