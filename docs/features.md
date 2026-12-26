# Features

`tools/features.py` writes this page; change it there. Phases are those of the [list of proposals](https://github.com/WebAssembly/proposals/tree/d53053c706660f928036b846ba51108f4c09bbd2) of 2026-11-20. The core follows the text of the revision that stands beside each feature, without additions of its own.

KB is what a game saves without the part, or pays for a define that adds: ARM64, `-Os`, zipped, at Unity's stripping levels Minimal and High ([sizes.md](sizes.md)). Objects are in the line of the typed references too, because they go with them. A define that begins with `WASM_NO_` takes a part out of a build that has it; `WASM_PROPOSALS` adds the three that can still change, `WASM_ATOMICS` the atomic instructions.
The tests are the official ones, without those about the text format.

| Feature | State | Revision | Define | KB, Minimal | KB, High | Tests that pass | |
|---|---|---|---|---:|---:|---:|---|
| Core: numbers, control, tables, bulk memory, references | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) |  | 62.1 | 52.8 | 27,802 of 27,802 | always there |
| Validator | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_VALIDATOR` | 13.8 | 13.9 |  | 8 of the 9 ms that QuickJS takes to read |
| SIMD | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_SIMD` | 12.9 | 13.1 | 25,481 of 25,481 | for modules that need it, not for speed: loops with it take about as long as without. No use of it, no cost: registers keep 64 bits |
| Relaxed SIMD | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_RELAXED_SIMD` | 1.6 | 0.7 | 79 of 79 |  |
| Exceptions | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_EXCEPTIONS` | 4.9 | 6.5 | 126 of 126 |  |
| Tail calls | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_TAIL_CALLS` | 0.9 | 0.3 | 179 of 179 |  |
| Typed references to functions | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_FUNCTION_REFERENCES` | 24.8 | 24.0 | 135 of 135 |  |
| Garbage collection | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_GC` | 19.2 | 18.1 | 834 of 834 | [docs/objects.md](objects.md) |
| Several memories | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_MEMORIES` | 2.9 | 2.9 | 912 of 912 | all four of these are one part. An access to another memory costs three instructions |
| Addresses of 64 bits | 3.0 | [7296ef2a](https://github.com/WebAssembly/spec/tree/7296ef2a49f97948933a429d754ef3beb4a132ac) | `WASM_NO_MEMORIES` | | | 8,703 of 8,703 | up to 4 GB |
| Pages of 1 byte | phase 3 | [61c873a1](https://github.com/WebAssembly/custom-page-sizes/tree/61c873a1860acad2772539164f284cc5110f1b1b) | `WASM_NO_MEMORIES` | | | 76 of 76 |  |
| memory.discard | phase 1 | [62fac131](https://github.com/WebAssembly/memory-control/tree/62fac131de7e6406c9c05b493457025c2e42a15c) | `WASM_NO_MEMORIES` | | | none yet | no official tests yet; `test/Spec/own/memories.wast` |
| Compact import section | phase 4 | [c968af85](https://github.com/WebAssembly/compact-import-section/tree/c968af8596355ad5ba4f78a1d2b291bd136ca249) | `WASM_PROPOSALS` | 2.9 | 3.8 | 67 of 67 | all three of these are one part |
| Wide arithmetic | phase 4 | [93d0a5a7](https://github.com/WebAssembly/wide-arithmetic/tree/93d0a5a7f5a2e09671fd1a6f1320d6af97a10b0a) | `WASM_PROPOSALS` | | | 109 of 109 |  |
| Atomic instructions and shared memories, for one agent | phase 4 | [cc535ada](https://github.com/WebAssembly/threads/tree/cc535ada1aa21cfaa3cabf3ac73b89acef78a0a0) | `WASM_ATOMICS` | 3.0 | 3.3 | 914 of 927 | [docs/atomics.md](atomics.md). No thread starts: that is for the game. The other 13 tests expect that a module has one memory at most, which 3.0 dropped |
| JIT interface: func.new | phase 1 | [92ca4e20](https://github.com/WebAssembly/jit-interface/tree/92ca4e20bd8d3c8cc36b5d84af3a638e5451453f) | `WASM_PROPOSALS` | | | none yet | no official tests yet; `test/Safety` |

## Parts that are not of WebAssembly

| Part | KB, Minimal | KB, High | |
|---|---:|---:|---|
| Memory in pieces | 2.6 | 2.4 | memory takes room where it was written; some 2% of time ([docs/memory.md](memory.md)) |
| Modules that a tool made simple, with objects (`WASM_LOWERED`) | 1.0 | 0.7 | in the place of garbage collection, exceptions and SIMD: [tools/lower](../tools/lower/README.md) |
| Saved states | 9.0 | 9.6 | with the saved starts |
| Saved starts | 3.4 | 3.3 |  |
| Modules as C#, only the place for them (`WASM_COMPILED`) | 7.1 | 3.0 | [tools/to-csharp](../tools/to-csharp/README.md) |
| Pausing | 12.0 | 10.9 | with the stacks; 2% of time |
| Stacks for a plugin | 3.8 | 5.7 | many calls of one module by turns: [docs/stacks.md](stacks.md) |
| Joining | 5.4 | 8.2 |  |
| The calls of a trap | 6.6 | 6.5 | which function, which instruction, and by [tools/where.mjs](../tools/where.mjs) which line |
| Files and the rest for plugins (Services) | 26.4 | 25.3 |  |
| WASI without files | 7.1 | 5.6 |  |
| Kept modules (Loader) | 5.4 | 4.9 | programs that already use files get it for almost nothing |
| Modules from a server, in the component | 4.3 | 5.1 |  |
| Signatures with Ed25519 | 6.0 | 8.6 | no expert has checked it |
| Component Model | 94.5 | 91.9 | [docs/components.md](components.md) |
| **The package with all of it**, without the lines with a define that adds | 195.7 | 189.2 |  |

## What is not there

| Proposal | Phase | |
|---|---|---|
| [stack-switching](https://github.com/WebAssembly/stack-switching) | 3 | late: no compiler makes it yet. [Four functions](stacks.md) give a plugin the same without types and tags |
| [custom-descriptors](https://github.com/WebAssembly/custom-descriptors) | 3 | late, with garbage collection |
| [extended-name-section](https://github.com/WebAssembly/extended-name-section) | 3 | nothing to do: names of parts are for debuggers, and the core skips that section |
| [relaxed-dead-code-validation](https://github.com/WebAssembly/relaxed-dead-code-validation) | 2 | waits: it would replace a few lines, and wrong modules of 3.0 would pass. Only when it is in the standard |
| [rounding-mode-control](https://github.com/WebAssembly/rounding-mode-control) | 2 | no: C# has no rounding modes |
| [multibyte-array-access](https://github.com/WebAssembly/multibyte-array-access) | 2 | late, with garbage collection |
| [half-precision](https://github.com/WebAssembly/half-precision) | 2 | late, only with SIMD |
| [compilation-hints](https://github.com/WebAssembly/compilation-hints) | 2 | nothing to do: a custom section that an engine may skip |

Proposals about JavaScript, the web and the text format have no place in this core. The Component Model is a part of its own, off without the define `WASM_COMPONENTS`: [components.md](components.md). So are classes with `[Guest]` for plugins and scripts, with the define `WASM_GUESTS`: [guests.md](guests.md).
