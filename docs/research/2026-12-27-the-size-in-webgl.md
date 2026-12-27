# What the package adds to a WebGL build

**With gzip, Unity's default for a web build, Full adds 148.2 KB and Tiny 100.7. With Brotli it is 112.9 and 73.1.** On a phone Full adds 201 KB and Tiny 131 ([sizes.md](../sizes.md)). A KB is 1,000 bytes.

| KB more than the same game without the engine | Full | gzip | Brotli | Tiny | gzip | Brotli |
|---|---:|---:|---:|---:|---:|---:|
| `.wasm` | 356.8 | 114.0 | 88.6 | 241.2 | 75.3 | 54.4 |
| `.framework.js` | 3.1 | 0.3 | 0.2 | 2.4 | 0.2 | 0.1 |
| metadata, in `.data` | 97.3 | 33.9 | 24.1 | 70.8 | 25.1 | 18.5 |
| **together** | 457.2 | 148.2 | 112.9 | 314.4 | 100.7 | 73.1 |

Measured on 2026-12-27 for the core `592da9dd1b03c822` (`tools/sizes.py check` prints that number), by `WEB=js tools/sizes.py try FULL TINY`, in two to four minutes. It builds [unity/Size/Program.cs](../../unity/Size/Program.cs) with the il2cpp and the emscripten of Unity 6000.0.85f1, with stripping level Minimal, exceptions *Explicitly Thrown Exceptions Only* and `-O3`.

**Not measured: a build of the Unity editor.** The game here has no C++ of Unity around it. In a real build `.data` also holds the assets, and compresses them together with the metadata.

## Unity's defaults

- Compression: gzip ([Unity](https://docs.unity3d.com/6000.0/Documentation/Manual/webgl-deploying.html)). Brotli saves a fifth to a quarter. Browsers take it over HTTPS only.
- Exceptions: *Explicitly Thrown Exceptions Only* ([Unity](https://docs.unity3d.com/6000.0/Documentation/Manual/class-PlayerSettingsWebGL.html)).
- Code Optimization: *Shorter Build Time* ([Unity](https://docs.unity3d.com/6000.0/Documentation/Manual/web-build-settings.html)). Unity does not say which flag that is, so here are three:

| KB | Full, gzip | Tiny, gzip | Full, Brotli | Tiny, Brotli |
|---|---:|---:|---:|---:|
| `-O3` | 148.2 | 100.7 | 112.9 | 73.1 |
| `-O2` | 143.0 | 97.0 | 111.7 | 74.7 |
| `-Oz` | 127.9 | 88.4 | 98.9 | 61.9 |
| `-O3` and *WebAssembly 2023* | 147.5 | 91.9 | 109.6 | 76.2 |
| `-O3` and stripping High | 146.7 | 93.8 | 109.1 | 69.4 |

So the choice moves Full by 20 KB at most. *WebAssembly 2023* makes the `.wasm` of Full 67.3 KB smaller before the compression, but only 0.7 KB with gzip. Tiny loses 9 KB with gzip and none with Brotli.

## Is there something that costs much only there?

**The browser's engine, and nothing else.** `WASM_BROWSER` adds 23.7 KB with gzip and some 13 to 16 with Brotli, and 0.3 on a phone. It is a tick that nobody has at first, and its code is there in WebGL only.

Signed modules cost 9.5 KB and not 5.1. All else is smaller than on a phone, or the same to 1 KB.

| What a game saves without it | Symbol | WebGL, gzip, KB | Phone, zipped, KB |
|---|---|---:|---:|
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 15.8 | 26.2 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 13.9 | 24.6 |
| Services | `WASM_NO_SERVICES` | 12.3 | 24.7 |
| Async in components | `WASM_NO_ASYNC` | 11.4 | 20.8 |
| Unity components | `WASM_NO_BEHAVIOUR` | 9.1 | 17.4 |
| Objects | `WASM_NO_GC` | 7.8 | 19.4 |
| Validator | `WASM_NO_VALIDATOR` | 5.3 | 10.4 |
| Pausing | `WASM_NO_PAUSE` | 4.7 | 7.6 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 4.4 | 12.2 |
| SIMD | `WASM_NO_SIMD` | 4.2 | 10.7 |
| Saved states | `WASM_NO_SNAPSHOTS` | 3.5 | 6.9 |
| Joining | `WASM_NO_JOIN` | 3.2 | 4.9 |
| Stacks | `WASM_NO_STACKS` | 2.8 | 7.1 |
| Modules from a server | `WASM_NO_URL` | 2.6 | 3.5 |
| Calls of a trap | `WASM_NO_TRACES` | 2.4 | 5.0 |
| WASI | `WASM_NO_WASI` | 2.3 | 4.9 |
| Kept modules | `WASM_NO_LOADER` | 2.2 | 3.7 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 2.1 | 4.0 |
| Other memories | `WASM_NO_MEMORIES` | 1.9 | 2.3 |
| Saved starts | `WASM_NO_SAVED_START` | 1.7 | 3.3 |
| Memory in pieces | `WASM_NO_PIECES` | 1.7 | 2.4 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 1.3 | 0.7 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 0.7 | 1.1 |

| What it pays for it | Symbol | WebGL, gzip, KB | Phone, zipped, KB |
|---|---|---:|---:|
| Component Model | `WASM_COMPONENTS` | 68.8 | 98.3 |
| One class for all guests | `WASM_GUESTS` | 31.4 | 42.5 |
| The browser's engine | `WASM_BROWSER` | 23.7 | 0.3 |
| Signed modules | `WASM_SIGNATURES` | 9.5 | 5.1 |
| Translated modules | `WASM_LOWERED` | 5.3 | 7.8 |
| Programs for threads | `WASM_ATOMICS` | 4.1 | 3.2 |

| The core alone, without the package | Symbol | WebGL, gzip, KB | Phone, zipped, KB |
|---|---|---:|---:|
| The same with the validator | `CHECKED` | 44.7 | 68.6 |
| The core alone, without the package | `CORE` | 41.4 | 63.7 |

Read a line as good to 2 KB. The table has no column for Brotli, because that is good to some 4 KB only: without *Tail calls* the whole game came out larger. The numbers of the phone are those of sizes.md, which an earlier core gave.

## What changed in the tools

`sizes.py try` takes `WEB=js`, and `WEB=wasm` for *WebAssembly 2023*. `bench/web.py` had no lock, so two builds at one time could write the same file and one of them failed. It has the lock of `build.py` now, and keeps the compiled C++ of .NET as `build.py` does. A second run takes 1:44 minutes and not 2:47, with the same bytes.
