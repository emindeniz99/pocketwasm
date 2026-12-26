# Which published modules can a game take?

2026-12-26. [ready-programs.md](../ready-programs.md) has the answer for a game. This is how it was found.

213 modules of 83 npm packages, those of [the report on started modules](2026-12-26-started-by-a-tool.md), sorted by [kinds.py](scripts/ready/kinds.py). It reads the names of the imports, and the strings that embind leaves in a file. It runs nothing, so a kind says how much work to expect, and not that a module runs.

| Kind | Modules | Packages |
|---|---:|---|
| short names | 43 | @bokuweb/zstd-wasm, @bytecodealliance/componentize-js, @echogarden/rubberband-wasm, @ffmpeg/core, @jitl/quickjs-ng-wasmfile-release-sync, @jitl/quickjs-wasmfile-release-sync, @matrix-org/olm, @mediapipe/tasks-text, @recast-navigation/wasm, @vlcn.io/crsqlite-wasm, @xenova/transformers, argon2-browser, blake3-wasm, box2d-wasm, draco3d, jolt-physics, libarchive.js, mediainfo.js, mupdf, sql.js, stockfish, tesseract.js-core, three, wa-sqlite |
| a part to be linked into another | 42 | @duckdb/duckdb-wasm, @php-wasm/web-8-4, pyodide, tree-sitter-wasms, web-tree-sitter |
| named functions | 36 | 7z-wasm, @bytecodealliance/componentize-js, @bytecodealliance/jco, @electric-sql/pglite, @ffmpeg/core, @hyzyla/pdfium, @libsql/libsql-wasm-experimental, @php-wasm/web-8-4, @ruby/3.4-wasm-wasi, @ruby/4.0-wasm-wasi, @sqlite.org/sqlite-wasm, @tensorflow/tfjs-backend-wasm, harfbuzzjs, lightningcss-wasm, oxc-parser, pdfium-wasm, physx-js-webidl, sql.js, tiny-secp256k1, wasmoon |
| embind | 34 | @babylonjs/havok, @imagemagick/magick-wasm, @jsquash/avif, @jsquash/jpeg, @jsquash/jxl, @jsquash/webp, @mediapipe/tasks-vision, @rive-app/canvas, box2d3-wasm, canvaskit-wasm, manifold-3d, node-unrar-js, occt-import-js, opencascade.js, three, vscode-oniguruma, web-ifc, yoga-wasm-web |
| threads | 28 | @duckdb/duckdb-wasm, @ffmpeg/core-mt, @jsquash/avif, @jsquash/jxl, @rspack/binding-wasm32-wasi, @tensorflow/tfjs-backend-wasm, @wasmer/sdk, @xenova/transformers, box2d3-wasm, gifski-wasm, jolt-physics, onnxruntime-web, stockfish, wasm-vips, web-ifc, z3-solver |
| wasm-bindgen | 26 | @automerge/automerge, @biomejs/wasm-web, @dimforge/rapier2d, @dimforge/rapier3d, @jsquash/png, @myriaddreamin/typst-ts-web-compiler, @oxc-parser/wasm, @resvg/resvg-wasm, @ruffle-rs/ruffle, @swc/wasm, @swc/wasm-web, brotli-wasm, gifski-wasm, loro-crdt |
| nothing | 2 | @bytecodealliance/componentize-js, harfbuzzjs |
| WASI alone | 1 | @bytecodealliance/componentize-js |
| Go for a browser | 1 | esbuild-wasm |

Nine were run, seven of them from this list. `md4w` and `zstd-wasm-decoder` came from a search on npm, because the list had no Markdown, and its zstd (`@bokuweb/zstd-wasm`) is ten times as large and has short names.

## What the trials showed

- **HarfBuzz, zstd and Markdown gave the right bytes in the first run.** Their exports have names, or few functions.
- **Rapier keeps its own objects in memory, and C# holds their addresses.** Its JavaScript passes numbers on. The 63 numbers of 21 bodies after 300 steps have the same bits as in Node, on .NET and in IL2CPP code. It asks for a clock to measure itself.
- **Yoga registers 121 methods and fields with embind before the first call,** each with the number of a function in the table. C# calls that function with the object's address and the numbers.
- **Oniguruma gives the address of its syntax as a constant of embind.** With 0 in its place no pattern was found, and no error said why.
- **WebP's `decode` makes two objects of JavaScript.** Their arguments lie in memory, so C# reads the address of the pixels and the size there.
- **15 faults were planted into the C# of the two samples, and two got through at first.** Without Yoga's `destroy` 20,000 parts still fitted into the limit of the test, which makes 60,000 now. And no text moved a sign from its place, until an Arabic word with vowel marks came in.

## Again

`samples/ready/run.sh`, `samples/sqlite/run.sh`, and with `IL2CPP=1` as IL2CPP programs. `node samples/ready/expected.mjs FOLDER` makes the expected values anew.
