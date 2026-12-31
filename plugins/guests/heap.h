// heap.h: gives free memory back. guest_collect of QuickJS and Lua calls it behind the collection of the language, when a script has ended that needed much.
//
// malloc of wasi-libc is dlmalloc, and that one only grows: what free takes back stays in its lists, full of old bytes. This walks over its chunks and writes 0 over each whole page inside of a free one, and PocketWasm holds no memory for a page of zeros. An engine that is not PocketWasm only writes them. dlmalloc keeps what it knows of a free chunk in the first 32 bytes, so it does not notice.
//
// Only for the malloc of wasi-libc with places of 32 bits and without threads, that of wasi-sdk 35 or one that is the same: test/Attack/heap.sh looks.
#include <stddef.h>
#include <stdint.h>

extern unsigned char __heap_base;

// Gives how many bytes of the heap are free pages now.
static size_t give_back(void) {
    const uintptr_t page = 65536;
    uintptr_t at = (((uintptr_t)&__heap_base + 8 + 15) & -16) - 8, end = __builtin_wasm_memory_size(0) * page, given = 0;
    // What malloc returns stands at a multiple of 16, 8 bytes behind the start of its chunk. Each chunk: the size of a free one before it, its own size with three flags, of which 2 says "in use". The chunks lie without a gap.
    while (at + 8 <= end) {
        uint32_t head = ((uint32_t *)at)[1], size = head & ~7u;
        // Size 0: malloc has not begun, or a fence, behind which another part of the module took memory with memory.grow. What lies there stays.
        if (size == 0 || size > end - at) break;
        uintptr_t from = (at + 32 + page - 1) & -page, to = (at + size) & -page;
        if (!(head & 2) && from < to) { __builtin_memset((void *)from, 0, to - from); given += to - from; }
        at += size;
    }
    return given;
}
