# Can the core be smaller still?

2026-12-26. Four questions about size, each measured. ARM64 `-Os`, zipped, unless a line says otherwise.

## The signature check as a WebAssembly file: yes, and with audited code

`Signature.cs` checks Ed25519 with a curve that no expert has read. It adds 8.5 KB (Minimal) to 13.4 KB (High) to a game that uses it. I ran the check of [Monocypher](https://monocypher.org) 4.0.2 as a module on our own core. Cure53 audited that library in 2020, by its own page.

| | Size, gzip | 100 bytes | 100 KB | 1 MB |
|---|---:|---:|---:|---:|
| C#, `Signature.cs` | | 7.4 ms | 7.0 ms | 8.1 ms |
| WebAssembly, all of it | 7.0 KB | 4.2 ms | 14.7 ms | 109 ms |
| **WebAssembly for the curve, SHA-512 of .NET** | **5.1 KB** | **4.5 ms** | **4.7 ms** | **7.8 ms** |

IL2CPP for x64, `-O3`. So the last line is as fast as our C#, and smaller. Its file has to lie in the app, or the app has its SHA-256 and downloads it once. A file that came without a check cannot check others.

**What I would do:** put the 5 KB file into the app in the place of the curve in C#. The game then trusts code that others audited, on an engine that our tests compare with V8. The wrapper for `Loader` and the size of SHA-512 in .NET are not measured yet.

## The validator as a WebAssembly file: no

It takes 8 of the 9 ms in which C# reads QuickJS (677 KB). Functions that `tools/to-csharp` compiled run some 6 times as fast as the interpreter, so I expect 50 ms here and 150 ms on a phone for a file of that size, once for each new file. That is bearable. This is an estimate and no measurement.

The reason against it is another one: somebody has to write the validator a second time, in C or Rust, and keep both the same. It is the part where a mistake hurts most. It would save 7 KB in C# and cost a file of some KB. A game that trusts its server has a better way: leave it out (`WASM_NO_VALIDATOR`) and let the server check. A wrong module can then disturb its own store, and still not reach C# memory.

## Short names for what is not public: 1.2 KB of the bare core

| | High | Minimal |
|---|---:|---:|
| The bare core | 47.8 KB | 52.0 KB |
| with short names | 46.6 KB | 50.7 KB |
| Everything | 165.9 KB | 174.0 KB |
| with short names | 163.5 KB | 171.3 KB |

The price is a stack trace of .NET that nobody can read without a table. I would not do it.

## Reading and starting are larger than running: little to win

The lead saw that reading and starting a module takes more code than running it. Two things there were waste, and they are gone: saved states and files on the disk stayed in builds that have neither (some 11 KB of machine code).

The rest is spread over many small methods. I rewrote the largest one, the constructor of `Instance` (4.3 KB), without its double array accesses, and won 12 bytes: clang shares such code already.

## Parts of the core against a converter

Could a tool take a part out of the module beforehand, so that the app needs no code for it? IL2CPP for x64, `-O3`:

| | Part of the core | Converted or as a plugin |
|---|---:|---:|
| Read a word of a second memory | 14.0 ns | 13.9 ns |
| Copy a word from one memory to another | 15.4 ns | 14.5 ns |
| Call a small function in the same file, and through the table as after joining | 20.6 ns | 24.3 ns |
| Write a line, class `Wasi` and `plugins/wasi` | 0.20 µs | 0.24 µs |
| Start a small program, the same two | 0.40 ms | 0.53 ms |

`wasm-opt --multi-memory-lowering` of Binaryen 134 takes the second memory out. Its variant with bounds checks is wrong: it compares an address in bytes with a size in pages.

## The scripts

`scripts/check-as-wasm/run.sh`, `scripts/short-names/run.sh`, `scripts/parts-elsewhere/run.sh`. The machine did other work beside them, so read the times to 20 %.
