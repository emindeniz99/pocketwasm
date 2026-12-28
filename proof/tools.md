# Tools that look for faults by themselves

On 2026-12-27 agents ran four kinds of tools over the core for the first time: clang's sanitizers, fuzzers led by coverage, a device without memory, and analyzers of C#. This page says what ran, for how long, what came out and what nobody has looked at. The machine was a Linux container with 4 processors (x64) and 15 GB, and several of the runs shared it.

**In short:** no sanitizer and no fuzzer found a way out of a module's memory. A device without memory showed faults in some twenty places, some of which broke a store for good; all are repaired. The fuzzer found one more fault, in the host of the sample event.

## Sanitizers over the machine code of Unity

[test/Sanitizers](../test/Sanitizers/run.sh) compiles the C++ that il2cpp of Unity 6000.0 writes of the core and the tests with clang 18, `-O1` and AddressSanitizer with UndefinedBehaviorSanitizer. Unity's collector hides the end of an array from AddressSanitizer, so `heap.c` gives each object a piece of its own from `malloc`. Nothing compiled from Unity's files is in the repository.

| What ran | How much | Findings in our code |
|---|---|---|
| random modules, whole and in slices | 12,001 modules, 306,000 calls, the same as V8 | 0 |
| the official tests 2.0, 3.0 (also in slices), custom page sizes and our own | 181,915 | 0 |
| both once more without il2cpp's checks of arrays, as `CHECKS=off` builds | the same | 0 |
| both with `WASM_ATOMICS`, with the tests of threads | 182,838, and 13,502 modules | 0 |
| safety: edges, and damaged modules with and without the validator | 7,141 and 20,000 | 0 |
| stacks and stack switching, damaged too | 43,842 and 21,800 | 0 |
| guests, components, programs of components, `wasi:config` and what goes with it | 8,081 checks, 3,798 tests, 76 programs, 2,005 tests | 0 |
| UndefinedBehaviorSanitizer alone with Unity's collector: all of safety, WASI, the use of the C# side, guests | 7,662 and 20,000 damaged, 2,697, 1,028, 8,081 | 0 |
| ThreadSanitizer: one module for four stores on four threads, results from another thread, one folder for four loaders | 90 modules, 141 tests, six times | 0 |

il2cpp itself has three findings and .NET's C# some races. [ignore.txt](../test/Sanitizers/ignore.txt) and [ignore-threads.txt](../test/Sanitizers/ignore-threads.txt) name each with the reason why it does no harm.

**Would they notice?** With an array of the memory one word shorter than the code believes, and `CHECKS=off`, AddressSanitizer stops in `Memory.At` with `heap-buffer-overflow`. With a counter in `Store.Compile` that all threads change, ThreadSanitizer names `Store_Compile`.

**What these builds cannot do:** `heap.c` frees nothing, so the attacks, the callbacks and WASI took more than 13 GB and the system ended them; they ran with Unity's collector and without AddressSanitizer. For the same reason 1 check of the guests, that C# forgets 300,000 objects, fails under `heap.c` and passes with the collector. With that collector 1 check of 369 fails in some runs, that a thread keeps no store alive: the collector takes old numbers on the stack for addresses. The `-O3` build passes it 25 times of 25. The part `host` of the components needs more than the 50 calls inside of each other that the core allows a build with such large frames.

## Fuzzing led by coverage

[test/Fuzz](../test/Fuzz/run.sh) uses SharpFuzz 2.3.0 with libFuzzer. It counts the branches of the core that an input reaches and changes those inputs further that reach new ones. `files.c` runs as C, compiled for 32 bits, with AddressSanitizer.

An hour for each target, one process. Most inputs are no whole module or file and end early. `module` and `calls` ran for 86.6 and 7.1 million more, that began with the official tests:

| Target | It fails when | Inputs | Found |
|---|---|---|---|
| `module` | reading and checking a file ends in anything but a `WasmTrap`, or says something else the second time | 62.9 million | 0 |
| `unchecked` | a module that nobody checked makes another exception than a `WasmTrap` | 47.3 million | 0 |
| `calls` | V8 and wasm-tools both disagree whether it is a module, or V8 or a run in slices gives other results | 26.7 million | 0; 23 files showed a fault of the test |
| `states` | a state that was taken is another one when it is saved again, or another instance of the store changes | 20.0 million | 0 |
| `kept` | a damaged file of the loader or of a saved start is taken, or stops the game | 11.6 million | 0 |
| `values` | a value between a plugin and the game comes out changed, or ends in another exception | 6.8 million | 0 |
| `events` | player, clock, store and server in any order break the sample event | 0.7 million | **1**, by 3 files |
| `order` | an order or a signature is taken that is none | 1.1 million | 0 |
| `lists` | the names and contents of the file system of [*Files for programs*](../unity/settings.md#files-of-a-program) differ from a simple list, or C reads outside | 2.9 million | 0 |

**The fault:** an event keeps on the device what the player got. When that text ended in the middle, `EventHost.Begin` threw at each start, and the player never saw the event again. It counts as no text now. `test/AttackGuests2/run.sh` has the test, in the part `release`.

**23 files of `calls`** showed a fault of the test: they use `memory.discard` or pages of 1 byte, which the core has and V8 does not, and the third opinion, wasm-tools, was asked without it. One more took 30 seconds because the machine was short of memory.

**Would it notice?** Without the check of a label in the validator, `module` and `calls` find it within seconds. Without the check that a global may change, `calls` needs up to 15 minutes. Three checks taken out of the lists in `files.c` each fall within 90 seconds. Two changes in `Snapshot.cs` stayed unnoticed, and there another check behind them says the same.

`corpus/TARGET.txt` holds the smallest set of inputs that covers the same, and `test/check.sh` plays them. No official test is among them. Two older commits, e55c2487c and 353f6f9d6, held 101 official modules by mistake; they are out of the files and still in the history.

## A device without memory

[test/NoMemory](../test/NoMemory/run.sh) changes the machine code of `WasmCore.dll`, so that the n-th array of it throws `OutOfMemoryException`, for each n from 1 on, while a module is read, checked, compiled, started, called, grown, paused, saved and restored. Afterwards the same work has to give the same results in the same store, another module of the store too, and the memory that the store counts may not grow with each try. SQLite tests itself this way.

351 arrays and 525 other places can fail. With `run.sh 4` that was 29,448 failures in modules, 104 in guests and 1,289 in the loader and in saved starts: 0 wrong, after the repairs. Before them:

- **Two lists that belong together,** and only one of them grew: the objects of the garbage collector, globals of 128 bits, the numbers of components, the objects that a plugin holds. The next use ended in `IndexOutOfRangeException`, for good.
- **Memory that counts before it is there.** Each failed try took some of `Limits.Bytes` away and never gave it back.
- **`OutOfMemoryException` where the pages promise a `WasmTrap`,** from stacks, from joined modules and from C# functions.
- **A stack** that stood in one list and not in the other: `Stacks.Stop` threw.

[Nine faults of these kinds](../test/Faults/faults-memory.txt) are planted by `test/Faults/memory.py`, and the test notices all nine.

## Analyzers

The analyzers of .NET 10 at `latest-all`, SonarAnalyzer.CSharp 10.38 and Meziantou.Analyzer 3.0.363 made about 1,500 remarks on the core, guests and components and 1,298 on the C# of `unity` and `samples`. An agent read them by rule. One rule found something: CA1310, two searches in `samples/ready/Markdown.cs` that followed the language of the phone. They are repaired, and `tools/checks.py` stops at such a search now. The other rules ask for a style, or for what this project decided against.

## How long it takes

| Script | Time here | Where |
|---|---|---|
| `test/NoMemory/run.sh 2`, `test/Sanitizers/together/run.sh`, `test/Fuzz/run.sh` | about a minute each | `test/check.sh` |
| `test/Faults/memory.py` | 12 minutes | by hand |
| `test/Sanitizers/run.sh address random spec` | half an hour | by hand, after a change of the core |
| `test/Fuzz/run.sh TARGET` | an hour for each | by hand |

## What is left

- **Phones.** The sanitizers ran on x64. ARM64 has a weaker order of memory between threads, and Xcode and the NDK have sanitizers of their own.
- **Other versions of Unity,** and Mono, whose machine code clang does not see.
- **AddressSanitizer for the attacks, the callbacks and WASI,** see above.
- **No memory** while a file of a component is read, in a build with `WASM_SWITCHING`, and for memory that il2cpp or .NET takes without an array of ours.
- **Unity's side:** no analyzer could compile the generator, `UnityGame.cs` and `UnityEvents.cs` without the editor.
- **A limit that the machine decides.** `test/coverage.sh` counts each place, and `test/Attack` allows 25 ns for a step that reads random numbers. On a PC with 4 cores it took 27 to 30, on 2026-12-28, before the repairs of saved files as after them, so the part `coverage` of `test/check.sh` ends red there.
- **Collected in time.** As IL2CPP code, *what nobody has goes from C# too* of `test/Lower` failed in 2 of 10 runs before those repairs, and in 1 of 13 after them. The collector takes any number on the stack for a reference.
- **Weeks.** An hour is little for a fuzzer.
