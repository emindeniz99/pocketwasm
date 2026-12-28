# What the 69 KB of the bare core are

2026-12-28, at 2edacdd32. ARM64, `-Os`, stripping level Minimal, Unity 6000.0's il2cpp, less the same program without the core. "Bare" is the core with each part taken out that a tick can take out.

```bash
ARCH=arm64 OPTS=-Os LEVELS=Minimal bench/size.sh "core=WASM_NO_VALIDATOR;WASM_NO_SIMD;..."   # all of WASM_NO_..
bench/sections.py EMPTY PROGRAM     # each section, zipped alone
bench/where.py EMPTY PROGRAM        # each function
```

| | KB, zipped |
|---|---:|
| **Machine code of ours and of .NET** | **45.6** |
| run: the main loop, all arithmetic, calls, traps | 11.5 |
| read a module | 7.4 |
| translate it into register code | 7.1 |
| link: instances, imports, kept code | 6.3 |
| memory, texts of errors | 2.2 |
| small helpers: lists, texts, numbers, `Span` of .NET for each type | 11.0 |
| **What Unity adds to any C#** | **23.0** |
| metadata: names and types of classes, methods, fields | 12.1 |
| tables to unwind for exceptions | 6.3 |
| addresses for the loader | 2.8 |
| constants and the rest | 1.8 |

The parts of the machine code are their share of the 110 KB before zipping, so they are right to about 0.5 KB. The sections sum up to 68.6 KB, and the whole program zipped in one piece says 70.8.

**One third is what the engine does with a module: run, read, translate, link.** Another third is the shape of C# in il2cpp. [What Tiny weighs](2026-12-26-what-tiny-weighs.md) has what one method, property or constant costs there.

It was 62.1 KB on the evening of 2026-12-26. The 7 KB since then are the faster cells, code that a `Module` keeps for its next instance, and the way back when a phone has no memory left.

What could still go: a server that translates modules, so that the app needs no translator, some 7 KB. The app could not read a plain `.wasm` file then, and the register code would be a format for ever. Not done.
