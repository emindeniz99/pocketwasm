// What the plugins for 0.3 share: calls that wait, and threads of the Component Model.
#define BUILTIN(name) IMPORT("$root", name)
BUILTIN("[waitable-set-new]") u32 newSet(void);
BUILTIN("[waitable-set-drop]") void dropSet(u32 set);
BUILTIN("[waitable-join]") void join(u32 one, u32 set);
BUILTIN("[subtask-drop]") void dropCall(u32 call);
BUILTIN("[subtask-cancel]") int cancelCall(u32 call);
BUILTIN("[context-get-0]") u32 kept(void);
BUILTIN("[context-set-0]") void keepIt(u32 it);
IMPORT("[export]$root", "[task-cancel]") void cancelled(void);
enum { DONE = 0, WAIT = 2, CANCEL = 6, RETURNED = 2 };
typedef struct { u32 reads, writes; } Pair;
#define PAIR(name) static Pair name(void) { u64 both = name##Raw(); return (Pair){both, both >> 32}; }

// C keeps variables on a stack in memory, and each thread has its own. Before one waits it gives the first stack back, because what runs next takes the place as it finds it.
BUILTIN("[thread-new-indirect-v0]") u32 newThread(void (*start)(void *), void *with);
BUILTIN("[thread-resume-later]") void later(u32 thread);
extern u8 __stack_high;

static void stack(void *top) { __asm__ volatile("local.get %0\nglobal.set __stack_pointer" ::"r"(top)); }
// Calls something that may wait. f is the piece of memory of this thread, with its stack in the first STACK bytes.
#define ASIDE(call) (stack(&__stack_high), aside = (call), stack((u8 *)f + STACK), aside)
