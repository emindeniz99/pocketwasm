// The check of an Ed25519 signature as a module: put the signature (64 bytes), the key (32) and the data at room(96 + length), then check(length).
// CURVE_ONLY: C# makes SHA-512 of the first half of the signature, the key and the data, and its 64 bytes stand in the place of the data.
#include "monocypher-ed25519.h"
extern unsigned char __heap_base;
__attribute__((export_name("room"))) unsigned char *room(int bytes) {
	int have = __builtin_wasm_memory_size(0) * 65536 - (int)&__heap_base;
	return have >= bytes || __builtin_wasm_memory_grow(0, (bytes - have + 65535) / 65536) >= 0 ? &__heap_base : 0;
}
__attribute__((export_name("check"))) int check(int length) {
#ifdef CURVE_ONLY
	unsigned char h[32]; crypto_eddsa_reduce(h, &__heap_base + 96);
	return crypto_eddsa_check_equation(&__heap_base, &__heap_base + 64, h) == 0;
#else
	return crypto_ed25519_check(&__heap_base, &__heap_base + 64, &__heap_base + 96, length) == 0;
#endif
}
