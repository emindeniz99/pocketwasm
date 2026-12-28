# Programs for threads, on one

With the define `WASM_ATOMICS` the core knows the proposal for [threads](https://github.com/WebAssembly/threads): atomic loads, stores and changes, `memory.atomic.wait` and `notify`, fences, and memories that are declared shared. It starts no thread and takes no lock. A store runs one thing at a time, so each instruction is whole by itself.
Most programs that were built with threads do all their work on one when they have to. This part is for them.

**A small app needs no define for it.** [tools/lower](../tools/lower/README.md#programs-for-threads) makes ordinary instructions of the atomic ones on your computer, and the part *Translated modules*, which *Tiny* and *Full* have, does the waiting. Everything on this page holds for such a module too, except that its memory is not declared shared any more: `store.MemoryFor(module)` makes the right one in both cases.

## A program

```csharp
var store = new Store();
var module = new Module(bytes);
var imports = new Imports().Add("env", "memory", store.MemoryFor(module));
new Wasi().AddTo(imports, module);
Execution x = new Instance(module, imports, store).Begin("_start");
// Each frame:
if (x.RunFor(2)) { /* it is done */ }
```

A program for threads imports its memory. `store.MemoryFor(module)` makes one of the size that the module asks for; `new Memory(store, 256, 32768) { Shared = true }` is the same by hand. A module that wants a shared memory takes no other, and the reverse.

## Waiting

`memory.atomic.wait32` and `wait64` do the first of these that fits:

| | |
|---|---|
| the address does not exist or is not aligned, or the memory is not shared | trap |
| memory holds another value | 1 |
| the time is 0 | 2, timed out |
| the call began with `Begin`, and no C# function stands inside of it | it pauses, and `x.IsWaiting` is true. The game goes on |
| any other call | trap. Nothing else in the store could run, so nobody could wake it |

A paused call goes on in the next `Run` after somebody woke it (0), or after its time is over (2). Three can wake it: another call into the store with `memory.atomic.notify`, a C# function, or the game with `store.Notify(memory, at)`. A call without a time can wait for ever. `Stop` ends it.

The time comes from the clock of the device. `store.Now` puts another in its place, in nanoseconds, for a game that plays something again.

## What a program hears that starts a thread

| Built with | It calls | Answer | What it makes of that |
|---|---|---|---|
| WASI (`wasm32-wasip1-threads` of Rust and C) | `wasi.thread-spawn` | -1, from the class `Wasi` with `WASM_ATOMICS` or the part for translated modules | `pthread_create` gives `EAGAIN`; `std::thread::Builder::spawn` an error, `Resource temporarily unavailable (os error 6)`; `std::thread::spawn` panics |
| Emscripten | `env.__pthread_create_js` | what your C# function gives. 6 is `EAGAIN` | `pthread_create` gives that number |

Programs that look at the answer go on with one thread. Some do not look: TensorFlow's kernels, asked for four threads, wait in a loop for workers that never began. In V8 that hangs. Here it ends at the limit of fuel, so ask such a library for one thread.

## A host that runs the threads

`Begin` and `Notify` are enough for more, in some 40 lines of C# outside of the core: [test/Threads/Program.cs](../test/Threads/Program.cs). Its store has `AnyOrder = true`: threads go on by turns wherever each of them stands, because each has a stack of its own and `malloc` has a lock. `thread-spawn` puts the thread in a queue. The host makes another instance with the same memory for it, and all of them take turns until the first call is done. Mutexes, channels and `join` of Rust work so, and threads that wait for each other by turns.

## What it costs

Nothing in speed: the main loop is the same to the instruction, without the define and with it. Its bytes stand in [features.md](features.md). An atomic instruction goes the way of the rare ones, and [the report](research/2026-12-26-atomics.md) has its time.

## Not here

Real threads. They would need a store that several threads run in, and [memory.md](memory.md) says what that means for memory.
