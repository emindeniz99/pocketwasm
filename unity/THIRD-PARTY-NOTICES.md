# Third-party notices

**In the C#:** the arithmetic of Ed25519 in `Runtime/Signature.cs` was written after [TweetNaCl](https://tweetnacl.cr.yp.to) by Daniel J. Bernstein and others, which is in the public domain. It is only in a game with the define `WASM_SIGNATURES`.

**In the editor only, never in a game:** `Tools~/typescript.wasm` takes the types out of TypeScript. It holds [swc](https://github.com/swc-project/swc) under Apache-2.0 and the crates that it needs. `Tools~/typescript-LICENSES.txt` names each with its licence. A game that sends this file to its players puts that text into its credits.

**In modules of the samples:** `Samples~/Event/Resources/event.wasm` holds [Ryū](https://github.com/ulfjack/ryu), copyright 2018 Ulf Adams, by way of JZ. Its Boost Software License 1.0 asks for no notice beside a compiled program.

`Samples~/Offer/Resources/offer.wasm`, `Samples~/Event/Resources/event.wasm` and **each script that you compile with JZ yourself** hold code that [JZ](https://github.com/dy/jz) 1.0.3 adds to what it compiles, under this licence. A game that ships or downloads such a module puts it into its credits:

> MIT License
> 
> Copyright (c) 2024 Dmitry Iv
> 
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
