# Would a cache of translated code on disk pay?

Measured on 2026-12-26 with [`bench/translation.sh`](../../bench/translation.sh): QuickJS (a module of 660 KB), IL2CPP for x64 with `-O3`, on a shared server. A phone was not measured and is several times slower.

**No. It could save about 3 ms of QuickJS's start, and three smaller helpers save more. The cache is not built.**

The core translates a function into its register code when it is called first. The question was whether to write that code to disk and read it at the next start.

| QuickJS | ms | of it translation | functions | KB of code |
|---|---:|---:|---:|---:|
| its start | 5.8 | 1.4 | 163 | 228 |
| `1 + 1` | 2.0 | 1.9 | 73 | 400 |
| a script of 7 KB is read | 25.1 | 1.7 | 114 | 202 |
| 9 parts of it run | 90.2 | 0.5 | 82 | 100 |
| all other functions | 6.8 | 6.7 | 1,386 | 1,343 |

A second run on a busier machine gave 6.2, 2.4, 0.9, 4.4 and 11.7 ms of translation.

- What a game waits for is 5.5 ms, spread over the first calls. All functions together take 12 ms.
- The translated code is 2.3 MB, four times the code in the file. Reading 2 MB from a file that the system already has in memory took 2.1 ms, and the core would then have to put its own numbers for functions, variables and tables into it.
- Reading and checking the module takes 9 ms at each start, and 8 of them are the validator.

So these came in its place:

| Helper | It saves at each start |
|---|---|
| `Loader.Find` does not check a module again that `Keep` checked | 8 ms |
| `Loader.KeepState` and `FindState` keep a saved state on disk | 7 ms: QuickJS starts in 3 ms, not 10 |
| `Instance.Prepare(milliseconds)` translates ahead, in slices | nothing in total, but no first call makes a frame late |

`new Module(bytes)` touches no store, so a game can read and check a module on another thread. `Prepare` cannot run beside the game, because a store belongs to one thread at a time; in slices it also works in a browser.

**Look again when** a game ships a module of many megabytes whose first calls are slow after `Prepare`, or when translation does more work than now, such as joining more instructions.
