/* ThreadSanitizer knows no fences, and il2cpp makes "volatile" of one and a plain access. Here each fence is a change of one number, which orders what stands before it and behind it on all threads. A race that a fence of somebody else happens to order is not seen. */
#pragma once
#ifdef __cplusplus
extern "C"
#else
extern
#endif
int all_fences;
#define __atomic_thread_fence(order) ((void)__atomic_fetch_add(&all_fences, 1, __ATOMIC_SEQ_CST))
#define __c11_atomic_thread_fence(order) __atomic_thread_fence(order)
