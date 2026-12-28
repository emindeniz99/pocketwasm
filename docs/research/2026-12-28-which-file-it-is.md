# Which file it is

C# of `tools/to-csharp` runs in the place of the functions of one module. The core took a file for that module when its length and a sum of 64 bits (FNV-1a) were right. [The second review](2026-12-28-second-review.md#11-a-script-engine-that-passes-for-the-one-of-the-package-changes-a-global-of-another-module) said that somebody can forge the sum. This page says how easy that is, what such a file can do, and what stands there now. Measured on 2026-12-28 on a PC with four cores at 2.1 GHz.

## A second is enough

The review thought of 2^36 steps and some GB. It takes 1.5 seconds in Python: [forge.py](../../tools/to-csharp/test/forge.py). The sum takes a byte as `h = (h ^ byte) * P`. To change the lowest byte of `h` is to add a small number to it, so sixteen bytes add `d1 * P^16 + ... + d16 * P`. Small `d` that give a wanted number are a short vector in a lattice of 16 dimensions, and LLL finds one.

So `forge.py lua.wasm OTHER.wasm OUT.wasm` gives any small module the length and the sum of `lua.wasm`. With the file of the review the core of that day said:

```text
victim's gold before: 1000
FastLua.Attach on the file as it is: True
instance made
_initialize:0: WasmTrap: out of bounds memory access
victim's gold after: 984
```

## What the C# takes as given

The validator looks at the one file while you build the game, and the C# asks for none of this again:

- which types, functions, tables, memories, variables and tags there are, how many of them are imports, and of which type each one is. The number of a variable is the first of its own plus a constant, so without own variables it is one of another module;
- how many segments there are, and of which type the elements are;
- that no reference stands in a variable. `tools/lower` breaks that: it makes plain numbers of references. Finding 19 of the review shows lost objects, and the writer leaves such modules to the interpreter now.

All but the last stand in front of the code of the file. So a comparison of those bytes would be enough to keep the harm inside of the module: 40 forged files with everything that `lua.wasm` declares, wrong bytes in their data and one body in twenty gone ran as C# with nothing but traps, and the victim kept its gold.

## Three ways

[run.sh](scripts/which-file/run.sh) builds each as IL2CPP: KB for ARM64 with Android's `-Os` and the stripping level Minimal, zipped; times for x64 with `-O3`, the best of 50.

| | In the game | QuickJS, 794 KB | Lua, 254 KB |
|---|---:|---:|---:|
| the sum, as before | | 0.8 ms | 0.3 ms |
| the bytes in front of the code, beside the sum | 3.7 KB for QuickJS, 1.3 for Lua | 0.8 ms | 0.3 ms |
| **SHA-512 of the core, in the place of the sum** | 2.2 KB, with signatures 0 | 2.1 ms | 0.7 ms |
| SHA-256 of .NET, in the place of the sum | 3.6 KB | 3.2 ms | 1.0 ms |

**SHA-512 it is.** It says that the file is the very one, so nobody has to keep a list of what the C# relies on, and its size does not grow with the module. It costs 1.3 ms more at the start of the engine, once for each `Module`. A file of another length is refused before the hash. The first 32 of its 64 bytes are compared; to find a second file with the same takes 2^256 steps.

In the whole package, for ARM64 at Minimal, `tools/sizes.py try` with the repairs for scripts of this day and without them, on the same core: *Modules as C#* takes 2.8 KB more, scripts alone 1.9 KB, scripts and plugins together 1.4 KB, and *Fast JavaScript* and *Fast Lua* 5.0 KB each with the scripts under them. Of that the hash is the largest part; the rest looks at the functions of an engine and gives scripts an error after a stop.

A phone was not measured. A Moto G Play takes four to five times as long as this PC for other work of this kind, so some 10 ms for QuickJS.
