# What the core adds to a game, and how fast it is

`size.sh` builds programs for Linux with Unity's own compiler, linker, il2cpp and libil2cpp (6000.0.85f1), without the editor and without a licence, and compares each with the same program that has an empty class
in the place of the core. `where.py` lists the functions that make the difference. `ARCH=arm64` builds for phones, and qemu can run such a program.

`speed.sh` runs 25 programs, small ones in C, JavaScript in QuickJS and scripts that JZ compiled, on this core and on [WaaS](https://github.com/ruccho/WaaS) and [WACS](https://github.com/kelnishi/WACS), which it downloads by hash. `speed.sh ours wasm3 waas wacs` adds [wasm3](https://github.com/wasm3/wasm3) and makes [the table](../docs/research/2026-12-27-speed.md). On a machine that others share, run it ten times and let [table.py](../docs/research/2026-12-27-speed/table.py) take the least times. Each engine is linked in several orders, because the place of a function alone changes its time by some percent.
Leave the machine alone meanwhile. `ONLY=fib` runs one of them; `speed.sh before=FOLDER ours` compares with another checkout. For a change of the main loop take `layouts.sh before=FOLDER now=.`: it builds each with four alignments of the blocks inside of that loop and runs them in turn. The alignment alone moves a program by a tenth.

`guests.sh` measures classes with `[Guest]`: the time and the garbage of a call from a plugin in C, from QuickJS and from Lua. `calls.sh` measures a call between a script and C# in steps too, says where its machine instructions go, and does both for engines as C#. `guest-size.sh` says what they add to a game. `formats.sh` compares ten forms for the same values, from the layout of WIT to JSON: [what came out](../docs/research/2026-12-27-ways-to-pass-values.md).

`converter.sh` measures the C# beside a component that became a module on the device ([what is in it](../docs/research/2026-12-27-values-in-the-module.md)).

`web.sh` brings Unity's own emscripten. With `WEB=js` or `WEB=wasm` the scripts then build for a browser, and `web.mjs` runs such a program in Playwright's Chromium, or with `--browser firefox` in the Firefox that `FIREFOX` names, one [from Mozilla](https://archive.mozilla.org/pub/firefox/releases/). It has no engine of Unity around it, and one long run in the place of frames. `WEB=js tools/sizes.py try FULL TINY` says what the package adds to such a build. `CHECKS=off` leaves out il2cpp's checks of arrays and of null, as Unity does for WebGL at first.

`browser.sh speed` and `browser.sh size` measure modules in the browser's own engine ([docs/browser.md](../docs/browser.md)). `programs/loads.js` and `programs/jsc-border.c` do it for JavaScriptCore as an app has it, without machine code ([docs/phones-engine.md](../docs/phones-engine.md)); each says how at its top.

You need the SDK of .NET 10, clang, lld, ninja, llvm, node and Python 3. The first run reads 5.3 GB and keeps 0.3 GB in `~/.cache/csharp-wasm-core-bench`, or in the folder that `BENCH` names.

**Everything there holds Unity's code. Never commit, publish or upload it, nor a program that was built there.**

The scripts come from a JavaScript engine of the same author. [Whose code is in them](../THIRD-PARTY-NOTICES.md).
