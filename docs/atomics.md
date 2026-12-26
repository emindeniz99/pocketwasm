# Programs for threads, on one

With the define `WASM_ATOMICS` the core knows the proposal for [threads](https://github.com/WebAssembly/threads): atomic loads, stores and changes, `memory.atomic.wait` and `notify`, fences, and memories that are declared shared. It starts no thread and takes no lock. A store runs one thing at a time, so each instruction is whole by itself.
Most programs that were built with threads do all their work on one when they have to. This part is for them.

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

Of two paused calls in one store the newer one ends first, as [always](../README.md). So a call that was woken stands still until those that began later are done.

## What a program hears that starts a thread

| Built with | It calls | Answer | What it makes of that |
|---|---|---|---|
| WASI (`wasm32-wasip1-threads` of Rust and C) | `wasi.thread-spawn` | -1, from the class `Wasi` | `pthread_create` gives `EAGAIN`; `std::thread::Builder::spawn` an error, `Resource temporarily unavailable (os error 6)`; `std::thread::spawn` panics |
| Emscripten | `env.__pthread_create_js` | what your C# function gives. 6 is `EAGAIN` | `pthread_create` gives that number |

Programs that look at the answer go on with one thread. Some do not look: TensorFlow's kernels, asked for four threads, wait in a loop for workers that never began. In V8 that hangs. Here it ends at the limit of fuel, so ask such a library for one thread.

## A host that runs the threads

`Begin` is enough for more, without a change of the core. `thread-spawn` puts the thread in a queue. When the main call waits, the host makes another instance with the same memory and runs the thread to its end, and that wakes the main call. Mutexes, channels and `join` of Rust work so.

```csharp
sealed class Threads
{
    readonly Store store = new Store();
    readonly Imports imports = new Imports();
    readonly Module module;
    readonly Queue<long> waiting = new Queue<long>();
    readonly Stack<Execution> begun = new Stack<Execution>();
    int count;

    public Threads(byte[] file, Wasi wasi)
    {
        module = new Module(file);
        imports.Add("env", "memory", store.MemoryFor(module));
        imports.Add("wasi", "thread-spawn", "i:i", c =>
        {
            waiting.Enqueue(c.Int(0));
            return ++count;
        });
        wasi.AddTo(imports, module);
        begun.Push(new Instance(module, imports, store).Begin("_start"));
    }

    // Once in each frame. True when the program is done.
    public bool Update(double milliseconds)
    {
        while (begun.Count > 0)
        {
            Execution last = begun.Peek();
            if (last.RunFor(milliseconds))
                begun.Pop();
            else if (last.IsWaiting && waiting.Count > 0)
            {
                int number = count - waiting.Count + 1;
                begun.Push(new Instance(module, imports, store).Begin("wasi_thread_start", number, waiting.Dequeue()));
            }
            else
                return false;
        }
        return true;
    }
}
```

`Dispose` or a `Stop` of the lowest call is for you to add. [test/Threads](../test/Threads/Threads.cs) runs this class with a program of Rust.

It does not work when two threads wait for each other by turns: the older one would have to go on before the newer one is done. A pool whose workers wait for work is such a case. `Update` returns `false` for ever then; `begun.Peek().IsWaiting` tells you.

## What it costs

Nothing in speed: the main loop is the same to the instruction, without the define and with it. Its bytes stand in [features.md](features.md). An atomic instruction goes the way of the rare ones, and [the report](research/2026-12-26-atomics.md) has its time.

## Not here

Real threads. They would need a store that several threads run in, and [memory.md](memory.md) says what that means for memory.
