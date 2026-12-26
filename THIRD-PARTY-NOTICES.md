# Code of others in this project

| What | Where | From | Licence |
|---|---|---|---|
| Arithmetic of Ed25519 | `src/WasmCore/Signature.cs` | [TweetNaCl](https://tweetnacl.cr.yp.to), Daniel J. Bernstein, Bernard van Gastel, Wesley Janssen, Tanja Lange, Peter Schwabe, Sjaak Smetsers, written anew in C# | public domain |
| What JZ adds to the modules that it compiles | `unity/Samples/Offer/Resources/offer.wasm`, `unity/Samples/Event/Resources/event.wasm` | [JZ](https://github.com/dy/jz) 1.0.3 | MIT, [its notice](unity/THIRD-PARTY-NOTICES.md) |
| Nine small games for measuring, and the first form of the scripts that build with Unity's il2cpp | `bench/programs/games.js`, `bench/*.sh`, `bench/build.py`, `unity/meta.py` | [moonsharp](https://github.com/emindeniz99/moonsharp), by way of a JavaScript engine of the same author | BSD 3-Clause, below |

The pictures in `samples/scripts/pictures` were drawn for this project. The modules `orbit.wasm`, `greeting.wasm`, `wasi.wasm` and `files.wasm` hold only code of this project.

**Downloaded by the tests, tools and benchmarks, and not part of the project:** the official tests of [WebAssembly](https://github.com/WebAssembly/spec), its proposals, the [Component Model](https://github.com/WebAssembly/component-model) and [WASI](https://github.com/WebAssembly/wasi-testsuite), [wasmtime](https://github.com/bytecodealliance/wasmtime)'s programs, [Wycheproof](https://github.com/C2SP/wycheproof), QuickJS-ng in [quickjs-wasi](https://www.npmjs.com/package/quickjs-wasi), Lua in
[wasmoon](https://www.npmjs.com/package/wasmoon), [WaaS](https://github.com/ruccho/WaaS), [WACS](https://github.com/kelnishi/WACS), [wasm3](https://github.com/wasm3/wasm3), the compilers of `test/Languages`, SQLite with its source, and the programs and the font of [samples/ready](samples/ready/get.py), and packages of npm and crates.io by their lock files. The panel of `tools/scripts` puts CodeMirror and TypeScript into the page that it builds; whoever publishes that page passes on their licences too.

**Unity's files** are downloaded by `bench/unity.sh` from Unity. They may not be passed on in any form, nor a program that was built with them.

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
