# The engines, and the code of others in them

`quickjs.wasm`, `quickjs-fast.wasm` and `lua.wasm` run scripts for [`ScriptHost`](../../../docs/script-host.md) on Windows, macOS and Linux, and on each device of a game. [build.sh](../build.sh) made them on Linux and makes the same bytes again; `test/check.sh guests` compares. **A game that has one of them passes on this code of others, so put the notices into your credits.**

| File | Holds | Licence |
|---|---|---|
| `quickjs.wasm` | [QuickJS-ng](https://github.com/quickjs-ng/quickjs) 0.19.0, as its makers publish it | MIT |
| `quickjs-fast.wasm` | the same, changed by [quickjs.patch](../quickjs.patch): [when to take it](../../../docs/script-host.md#the-faster-quickjs) | MIT |
| `lua.wasm` | [Lua](https://www.lua.org) 5.5.1, changed by [lua.patch](../lua.patch) | MIT |
| all | [wasi-libc](https://github.com/WebAssembly/wasi-libc) with [musl](https://musl.libc.org) and a part of cloudlibc | MIT, BSD with two clauses |
| all | the code between them and C#, of this project | [as the project](../../../LICENSE) |

## MIT

For QuickJS-ng:

> Copyright (c) 2017-2026 Fabrice Bellard
> Copyright (c) 2017-2024 Charlie Gordon
> Copyright (c) 2023-2026 Ben Noordhuis
> Copyright (c) 2023-2026 Saúl Ibarra Corretgé

For Lua:

> Copyright (C) 1994-2026 Lua.org, PUC-Rio.

For musl, and for the authors of wasi-libc:

> Copyright © 2005-2020 Rich Felker, et al.

> Permission is hereby granted, free of charge, to any person obtaining a copy
> of this software and associated documentation files (the "Software"), to deal
> in the Software without restriction, including without limitation the rights
> to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
> copies of the Software, and to permit persons to whom the Software is
> furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in
> all copies or substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
> IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
> FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL
> THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
> LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
> OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
> THE SOFTWARE.

Some functions for numbers in musl have this notice:

> Copyright © 1993, 2004 Sun Microsystems. Permission to use, copy, modify, and distribute this software is freely granted, provided that this notice is preserved.

## BSD, for cloudlibc

> Copyright (c) 2015-2017 Nuxi (https://nuxi.nl/) and contributors.
>
> Redistribution and use in source and binary forms, with or without
> modification, are permitted provided that the following conditions
> are met:
> 1. Redistributions of source code must retain the above copyright
>    notice, this list of conditions and the following disclaimer.
> 2. Redistributions in binary form must reproduce the above copyright
>    notice, this list of conditions and the following disclaimer in the
>    documentation and/or other materials provided with the distribution.
>
> THIS SOFTWARE IS PROVIDED BY THE AUTHOR AND CONTRIBUTORS ``AS IS'' AND
> ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
> IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
> ARE DISCLAIMED.  IN NO EVENT SHALL THE AUTHOR OR CONTRIBUTORS BE LIABLE
> FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
> DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS
> OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION)
> HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
> LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY
> OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF
> SUCH DAMAGE.
