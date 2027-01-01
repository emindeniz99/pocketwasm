# Code of others in this project

| What | Where | From | Licence |
|---|---|---|---|
| Arithmetic of Ed25519 | `src/PocketWasm/Signature.cs` | [TweetNaCl](https://tweetnacl.cr.yp.to), Daniel J. Bernstein, Bernard van Gastel, Wesley Janssen, Tanja Lange, Peter Schwabe, Sjaak Smetsers, written anew in C# | public domain |
| What JZ adds to the modules that it compiles | `unity/Samples/Offer/Resources/offer.wasm`, `unity/Samples/Event/Resources/event.wasm` | [JZ](https://github.com/dy/jz) 1.0.3 | MIT, [its notice](unity/THIRD-PARTY-NOTICES.md) |
| Ryū, which writes numbers as texts. JZ has it in WebAssembly and says so in its source | `unity/Samples/Event/Resources/event.wasm` | [Ryū](https://github.com/ulfjack/ryu), copyright 2018 Ulf Adams | Boost Software License 1.0, taken from "Apache-2.0 or BSL-1.0". It asks for no notice beside a compiled program |
| The library that reads and writes modules, and what Rust adds | `tools/scripts/lower.wasm`, which the panel copies too | [wasmparser and wasm-encoder](https://github.com/bytecodealliance/wasm-tools) 0.264.0 by the Bytecode Alliance, [bitflags](https://github.com/bitflags/bitflags) 2.13.2, [leb128fmt](https://github.com/bluk/leb128fmt) 0.1.0, the standard library of [Rust](https://github.com/rust-lang/rust) with [hashbrown](https://github.com/rust-lang/hashbrown) and [dlmalloc](https://github.com/alexcrichton/dlmalloc-rs) | MIT, taken from "MIT or Apache-2.0", below |
| What takes the types out of TypeScript | `tools/typescript/typescript.wasm`, which the Unity package copies too | [swc](https://github.com/swc-project/swc), `swc_ts_fast_strip` 62.0.0, and the crates that it needs, compiled here with an interface of our own | Apache-2.0, and MIT, Unicode-3.0 and BSD for the others: [each crate and its notice](tools/typescript/LICENSES.txt) |
| Script engines: QuickJS-ng, Lua, and the C library wasi-libc in each | `plugins/guests/engines/quickjs.wasm`, `plugins/guests/engines/quickjs-fast.wasm`, `plugins/guests/engines/lua.wasm` | github.com/quickjs-ng and lua.org, compiled here. `plugins/guests/quickjs.patch` holds lines of QuickJS-ng around our changes | MIT, and BSD for a part of the C library: [the notices](plugins/guests/engines/LICENSES.md) |
| The letters of the website: Rubik by the Rubik Project Authors, JetBrains Mono by the JetBrains Mono Project Authors | `site/public/look/fonts` | [Fontsource](https://fontsource.org), cut to the Latin letters | SIL Open Font License 1.1, [with the notice of each](site/public/look/fonts/LICENSES.txt) |
| Nine small games for measuring, and the first form of the scripts that build with Unity's il2cpp | `bench/programs/games.js`, `bench/*.sh`, `bench/build.py`, `unity/stage.mjs` | [moonsharp](https://github.com/emindeniz99/moonsharp), by way of a JavaScript engine of the same author | BSD 3-Clause, below |

The pictures in `samples/scripts/pictures` were drawn for this project. The modules `orbit.wasm`, `greeting.wasm`, `loot.wasm`, `wasi.wasm` and `files.wasm` and the source generator `unity/Analyzers/PocketWasm.Guests.Generator.dll` hold only code of this project. How each is built: `unity/Samples/build.sh`, `plugins/files/build.sh`, `unity/Analyzers/build.sh`, and `tools/scripts/lower.sh` for `lower.wasm`.

**Downloaded by the tests, tools and benchmarks, and not part of the project:** the official tests of [WebAssembly](https://github.com/WebAssembly/spec), its proposals, the [Component Model](https://github.com/WebAssembly/component-model) and [WASI](https://github.com/WebAssembly/wasi-testsuite), [wasmtime](https://github.com/bytecodealliance/wasmtime)'s programs, [Isabelle](https://isabelle.in.tum.de) with [WebAssembly](https://www.isa-afp.org/entries/WebAssembly.html) by Conrad Watt and two more entries of the Archive of Formal Proofs, [Z3](https://github.com/Z3Prover/z3), [Mono.Cecil](https://www.nuget.org/packages/Mono.Cecil), [Jitter2](https://www.nuget.org/packages/Jitter2), [Wycheproof](https://github.com/C2SP/wycheproof), QuickJS-ng in [quickjs-wasi](https://www.npmjs.com/package/quickjs-wasi), Lua in
[wasmoon](https://www.npmjs.com/package/wasmoon), [WaaS](https://github.com/ruccho/WaaS), [WACS](https://github.com/kelnishi/WACS), [wasm3](https://github.com/wasm3/wasm3), the [tools for TLA+](https://github.com/tlaplus/tlaplus), the compilers of `test/Languages`, SQLite with its source, and the programs and the font of [samples/ready](samples/ready/get.py), and packages of npm and crates.io by their lock files. The panel of `tools/scripts` puts CodeMirror and TypeScript into the page that it builds, and the website has styles and scripts of [Starlight](https://starlight.astro.build), Expressive Code and [Pagefind](https://pagefind.app); whoever publishes them passes on their licences too, which `licences.txt` in each folder has.

**Unity's files** are downloaded by `bench/unity.sh` from Unity. They may not be passed on in any form, nor a program that was built with them.

## lower.wasm

Copyright (c) the authors of wasmparser, wasm-encoder and leb128fmt
Copyright (c) 2014 The Rust Project Developers
Copyright (c) 2014 Alex Crichton
Copyright (c) 2016 Amanieu d'Antras

> Permission is hereby granted, free of charge, to any person obtaining a copy
> of this software and associated documentation files (the "Software"), to deal
> in the Software without restriction, including without limitation the rights
> to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
> copies of the Software, and to permit persons to whom the Software is
> furnished to do so, subject to the following conditions:
> 
> The above copyright notice and this permission notice shall be included in all
> copies or substantial portions of the Software.
> 
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
> IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
> FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
> AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
> LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
> OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
> SOFTWARE.

## moonsharp

Copyright (c) 2014-2016, Marco Mastropaolo
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

* Redistributions of source code must retain the above copyright notice, this
  list of conditions and the following disclaimer.

* Redistributions in binary form must reproduce the above copyright notice,
  this list of conditions and the following disclaimer in the documentation
  and/or other materials provided with the distribution.

* Neither the name of the {organization} nor the names of its
  contributors may be used to endorse or promote products derived from
  this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
