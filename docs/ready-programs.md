# Ready programs from the internet

npm has hundreds of finished WebAssembly files. Many run on this engine as they are, and the game downloads them like any other module. A file for a browser comes with JavaScript, and what counts is how much of that JavaScript your C# has to replace.

**Your game has a SQLite already?** Scripts and plugins can [search in that one](sql.md), at the speed of C.

## These run

[samples/sqlite](../samples/sqlite) and [samples/ready](../samples/ready) have the C# for each. The tests compare what they give with what the same file gives in Node with its own JavaScript.

| For | Package, licence | KB, zipped | Reading it, ms | What C# gives it | One call |
|---|---|---:|---:|---|---|
| A database | [@sqlite.org/sqlite-wasm](https://www.npmjs.com/package/@sqlite.org/sqlite-wasm) 3.55.0-build1, Apache 2.0, SQLite itself public domain | 909, 415 | 18 | a memory, the time, "no such file": `Emscripten.cs` | `db.Rows("SELECT name FROM item WHERE power > ?", 5)` |
| Text for every script: joined Arabic letters, right to left, ligatures | [harfbuzzjs](https://www.npmjs.com/package/harfbuzzjs) 1.6.4, MIT | 444, 179 | 5 | more memory | `shaper.Shape("سلام عليكم")` |
| Windows made of parts, with the rules of flexbox | [yoga-wasm-web](https://www.npmjs.com/package/yoga-wasm-web) 0.3.3, MIT | 89, 28 | 1 | a list of its classes: `Embind.cs` | `layout.Do(window, 400, 300)` |
| Physics in 2D, the same to the last bit on each device | [@dimforge/rapier2d](https://www.npmjs.com/package/@dimforge/rapier2d) 0.21.0, Apache 2.0 | 2,404, 906 | 25 | one array, a clock | `physics.Step()`, 0.5 ms with 21 bodies |
| Ways through a level | [@recast-navigation/wasm](https://www.npmjs.com/package/@recast-navigation/wasm) 0.44.0, MIT, Recast itself Zlib | 340, 131 | 5 | more memory | `ways.Find(2, 0, 2, 38, 0, 2)`, 0.17 ms around three walls; the mesh before it 154 ms |
| Unpacking zstd | [zstd-wasm-decoder](https://www.npmjs.com/package/zstd-wasm-decoder) 0.2.3, Apache 2.0 or MIT, and BSD | 23, 11 | 1 | nothing | `zstd.Unpack(bytes)` |
| News and help in Markdown | [md4w](https://www.npmjs.com/package/md4w) 0.2.7, MIT | 60, 27 | 1 | a function that takes the text | `markdown.RichText("**bold**")` |
| Regular expressions that stop at their fuel | [vscode-oniguruma](https://www.npmjs.com/package/vscode-oniguruma) 2.0.1, MIT | 473, 151 | 2 | more memory, one constant | `Others.Find(module, "(\\d+) gold", text)` |
| Physics in 2D, smaller | [box2d-wasm](https://www.npmjs.com/package/box2d-wasm) 7.0.0, Zlib | 161, 75 | 4 | more memory | `Others.Fall(module, 120)` |
| WebP pictures, which Unity does not read | [@jsquash/webp](https://www.npmjs.com/package/@jsquash/webp) 1.5.0, Apache 2.0 | 138, 49 | 2 | five functions that stand for `new ImageData(...)` | `Others.Pixels(module, file, out w, out h)` |

The first seven have a class that a game can copy. The last three are one call each, by hand, as an example for a module that nobody wrote a class for. `md4w` and `zstd-wasm-decoder` were looked for; the others are among the 213 below. Times in this table are IL2CPP code for x64 with `-O3` on a shared cloud machine, one run.

SQLite from sqlite.org keeps a database in memory, and `Save` gives it as bytes for one file. [samples/sqlite](../samples/sqlite) also builds it with wasi-sdk for a database that stays in a file, which needs [the tick *Files for programs*](../unity/settings.md#files-of-a-program) in Unity.

**A program that nobody made for this engine:** `test/Verifier` takes `aprv.wasm` of [apple-purchase-receipt-verifier](https://github.com/emindeniz99/apple-purchase-receipt-verifier), 3 MB of Rust and OpenSSL that verify purchases of Apple's stores. All 764 calls of its tests give the answers of V8, byte for byte, also on a core without any optional part. The C# class that talks to it is [four methods without a body](compiled-plugins.md#call-what-a-plugin-offers), and one function gives the program its random bytes.

### On a cheap phone

A Moto G Play 2024 is three to six times slower than that machine. This is one call in each frame, alone, at 60 frames in a second, where a frame has 16.7 ms for everything:

| ms | Usual | 95 of 100 below | The first call |
|---|---:|---:|---:|
| Rapier in 2D, a step with 21 bodies | 4.6 | 7.6 | 24 to 38 |
| with 51 | 4.9 | 7.9 | 37 to 40 |
| Yoga, one part of a window of 101 changed | 4.1 | 4.3 | 20 to 21 |
| HarfBuzz, a new line of 40 letters | 2.0 | 2.1 | 15 |
| SQLite, 5 lookups by number | 0.7 | 1.4 | 1.0 |
| SQLite, one row changed | 1.3 | 2.1 | 1.7 |

- **Call each function once while the game loads.** The first call makes the function ready and can take three frames.
- **Double what a loop tells you.** The same work once in a frame takes about twice as long as in a loop without a rest, because the phone lowers its clock between two frames.
- Reading the module takes 84 ms for Rapier, 33 for SQLite, 14 for HarfBuzz and 3 for Yoga. That belongs into a loading screen too.

Recast, zstd, Markdown and the last three were not measured there. [All numbers](research/2026-12-26-what-a-frame-holds.md).

**Unity finds ways itself**, with the same Recast in C++ and faster. Take `Ways.cs` when a server without Unity has to find the same way, when each device must get the same corners, or when a downloaded level has no mesh of its own. The mesh belongs into a loading screen: the 154 ms are for 40 x 40 units in cells of a quarter.

## Physics in 3D: not in the interpreter

Three engines run, and give the same bits as in V8. They are too slow to interpret for a game with many moving things. 50 boxes that slide off a pile, one step, IL2CPP code for x64 with `-O3`, the best of three runs on a shared machine:

| | Interpreted, ms | Its busy functions as C#, ms | The module, zipped, KB |
|---|---:|---:|---:|
| [Box3D](https://github.com/erincatto/box3d) 0.1.0, MIT | 3.5 | 0.6 | 154 |
| [Rapier](https://www.npmjs.com/package/@dimforge/rapier3d) 0.21.0, Apache 2.0 | 3.6 | 0.9 | 1,169 |
| [Jolt](https://www.npmjs.com/package/jolt-physics) 1.1.2, MIT | 4.3 | 1.1 | 746 |

No phone ran this. A cheap one took [three to six times as long](research/2026-12-26-what-a-frame-holds.md) for other programs, and twice that when it does the work once in a frame. The pile alone would fill the 16.7 ms of a frame there. So:

- **Take Unity's own physics** when the devices may differ in the last digit. It is C++.
- **You need the same result on each device,** for a replay or a match between phones: take Box3D and let [tools/to-csharp](../tools/to-csharp/README.md) make C# of its eight busy functions. That adds 175 KB to the download (ARM64, `-Os`) and is six times as fast here, and a newer module from your server still runs, interpreted.
- **Up to ten moving boxes** cost about half a millisecond interpreted here, 20 cost 1.3 to 1.8.
- **Let things sleep.** Box3D takes 0.02 ms for the same 50 boxes when they lie still.
- **Take the file without SIMD.** Box3D and Rapier with SIMD take 2.8 times as long here, because each vector is many steps for an interpreter.

[The report](research/2026-12-26-physics-in-3d.md) has the scene and the C# for each engine.

## How to see whether another one runs

```csharp
string[] wants = new Module(File.ReadAllBytes("some.wasm")).ImportNames;   // module and name, two for each
```

The names say what kind it is. Of 213 modules in 83 packages that were looked at on 2026-12-26:

| What it imports | Modules | What to do |
|---|---:|---|
| nothing, or `wasi_snapshot_preview1` alone | 3 | Take it. WASI needs [plugins/wasi](../plugins/wasi/README.md) for files, in Unity with [a tick](../unity/settings.md#files-of-a-program), and `new Wasi()` without |
| `env.emscripten_resize_heap`, `env.__syscall_openat` and other whole names | 36 | `Emscripten.AddTo(imports)` of samples/ready has the usual ones. With `MissingFunctionsTrap` the others stop the module only when it calls them. Its exports have their names in C |
| `a.a`, `a.b` and so on, all short | 43 | The same functions with short names, new in each version. `samples/ready/names.py THE.js` prints which is which, when the JavaScript still says it. Then as above |
| `_embind_register_class` or the same with short names | 34 | C++ that tells JavaScript about its classes. `Embind.cs` keeps the list, and C# calls a method by name. A method that takes or gives text or objects needs a few lines more, like WebP above |
| `__wbg_...`, `__wbindgen_...` | 26 | Rust for JavaScript. Functions that take numbers and addresses run without the rest: Rapier. One that takes a JavaScript object with settings does not |
| `GOT.func`, `__memory_base` | 42 | A part that another module links to itself, such as the grammars of tree-sitter. Not alone |
| a shared memory | 28 | Made for threads. Look for the package's file without them, or see [atomics.md](atomics.md) |
| `gojs` | 1 | Go for a browser. Build it for WASI |

## Others that could help a game

Read from the file and its JavaScript, **not run here**:

| For | Package | KB | What it takes |
|---|---|---:|---|
| 3D models packed with Draco | draco3d 1.5.9 | 272 | five imports with short names |
| An opponent for chess | stockfish 19.0.2, the small one | 1,846 | short names, and commands as text. A licence that asks for your source: GPL 3 |
| Hashes and passwords | blake3-wasm 3.0.0, argon2-browser 1.18.0 | 43, 25 | two or three short names |
| Pictures from SVG | @resvg/resvg-wasm 2.6.2 | 2,478 | text comes as an object of JavaScript, so some 10 functions like those for WebP. MPL 2.0 |
| Lua, JavaScript | wasmoon 1.16.0, @jitl/quickjs-ng | 271, 528 | [tools/scripts](../tools/scripts/README.md) and `test/Use` have QuickJS and Lua ready |
| AVIF, JPEG XL, small JPEG | @jsquash/avif, jxl, jpeg | 1,170, 849, 166 | like WebP |

**These want their JavaScript or a browser:** drawing (canvaskit, Rive), Taffy's layout (each style is a value of JavaScript), video with ffmpeg, PHP and Python, databases with their own workers. For some of them the source builds to a file without JavaScript: `--target=wasm32-wasip1` with wasi-sdk or Rust, as `samples/sqlite/build.sh` does.

## Before you take one

- Keep its version and its SHA-256, as `samples/ready/get.py` does. Short names change with each version, and a new version is a new check.
- Give it `Limits`. A program that others wrote is as hostile as its author wants: [SECURITY.md](../SECURITY.md).
- Pass on its licence. MIT, Zlib and Apache 2.0 want their text in your credits; GPL wants more.
- Ask whether C# has it. .NET brings regular expressions, gzip, Brotli and JSON, and compiled C# is much faster than an interpreted module. What a module brings is that the game can download and change it, that it stops at its limits, and that it gives the same on each device.
