# Tiny, late plugins and fast scripts in a browser

Three questions about a WebGL game, answered on 2026-12-27 for the core `fa2e8fdd384485f3`, with the il2cpp and emscripten of Unity 6000.0.85f1, `-O3`, without il2cpp's checks of arrays, as Unity builds it. Chromium is that of Playwright; `jsc` is the engine of Safari as a program. No Unity editor, no real Safari and no phone.

## Does a plugin that came later run?

**Yes, all 44.** The game is built with Tiny and knows no language. Plugins and programs come as files: Rust, C, C++, Zig, Go (also of TinyGo), AssemblyScript, MoonBit, Kotlin, Java, Dart, OCaml, JavaScript, Lua, Python, components, and WASI 0.1, 0.2 and 0.3. `test/Later/run.sh web` gives each a page of its own, in Chromium and in `jsc`. The results are those of .NET.

Each needs its own page for a reason that games know too: a browser gives C#'s memory back between two frames only, and the whole test is one frame.

## Do the ticks Fast JavaScript and Fast Lua work?

**They compile, and the results are the same,** in 8,087 checks of `test/Guests` in both engines. il2cpp's C++ has 2,504 functions of ours in it, and each checks its arrays: `Checks.cs` reaches the generated files too.

**But a WebGL game should take the browser's own engine for scripts.** It brings more and weighs a tenth:

| Times as fast as interpreted | Nine small games, interpreted | Ticks | Browser's engine | A call into C# or back, interpreted | Ticks | Browser's engine |
|---|---:|---:|---:|---:|---:|---:|
| JavaScript, Chromium | 44 ms | 3.9 | **22.0** | 2.2 µs | 3.2 | 3.0 |
| JavaScript, Safari's engine, `jsc` | 46 ms | 4.6 | **10.2** | 2.9 µs | 3.2 | 2.2 |
| Lua, Chromium | 28 ms | 4.9 | **21.5** | 3.1 µs | 3.4 | 3.9 |
| Lua, Safari's engine, `jsc` | 30 ms | 5.5 | **21.8** | 3.9 µs | 3.4 | 2.9 |

`docs/research/scripts/later-on-the-web/fast.sh speed`: the mean of nine each, the best of three pages, after a warm-up. A browser compiles busy code a second time while it runs, so the first seconds of a game are slower: without the warm-up the browser's engine made the games 16 times as fast in Chromium and not 22.

Scripts behave the same there: values, errors, questions that wait, objects, 232 checks in each engine. Two things are missing, because no instance in the browser can be saved:

- **`ScriptHost.Remember` ends in an error.** After a script that ran into a limit no other one runs in that engine. Make a new one: this morning a QuickJS started in 28 ms in Chromium and in 55 in `jsc`.
- A call that the game began itself with `Begin` runs to its end in one frame.

A game that lives with neither takes the ticks.

## How large is it?

| KB more than the same game without it, stripping level Minimal | `.wasm`, `.js` and metadata as they are | gzip | Brotli |
|---|---:|---:|---:|
| **Tiny** | 314 | 106 | 82 |
| **Full** | 451 | 149 | 117 |
| **The smallest**: Tiny without files, translated modules, calls of a trap, stacks and services | 238 | 76 | 58 |
| *One class for all guests*, on top of Full | 98 | 32 | 23 |
| *Fast JavaScript*, on top of that | 471 | 153 | 108 |
| *Fast Lua*, on top of that | 443 | 138 | 92 |
| both of them | 883 | 273 | 194 |
| *The browser's engine*, on top of Full | 58 | 24 | 13 |

**Read it as good to 2 KB with gzip and 4 with Brotli.** Measured with `WEB=js LEVELS=Minimal tools/sizes.py try`, in 5 minutes. Since [this morning](2026-12-27-the-size-in-webgl.md) Tiny grew by 5 KB with gzip, for files and translated modules, and Full by 1.

### With requests

Measured again on 2026-12-28 in the same way, since *Tiny* and *Full* have [requests to servers](../../unity/settings.md#plugins-that-ask-a-server) and the newest core:

| KB more than the same game without it | as they are | gzip | Brotli |
|---|---:|---:|---:|
| **Tiny** | 389 | 129 | 95 |
| **Tiny** without *Modules from a server* and *Requests of modules* | 327 | 109 | 80 |
| **Full** | 510 | 172 | 129 |
| **The smallest** | 243 | 77 | 59 |

## What was wrong

- **No WebGL game with the tick *The browser's engine* compiled.** Two merges had changed names that only `Browser.cs` uses, and that file is empty in every other build. The part `core` of `test/check.sh` builds it and says so; nobody had run it since. It compiles again, and its tests pass: 51 things of a game, 221 attacks and 35,379 calls of random modules in each engine.
- **`Task.Delay` and `Task.Run` never end in a page,** and nothing says so: there is no second thread. A function of the game that awaits one never answers its plugin. That is .NET in WebGL and no fault of the core, and [guests.md](../guests.md) says it now. An answer that the game gives with a `TaskCompletionSource` comes.
- `Thread.Sleep(1)` comes back at once there, so a loop that sleeps counts no time.

## Not tried

A build of the Unity editor, real Safari, an iPhone, Firefox with these programs, and Python with the fast scripts. `Browser.Use` with the 44 plugins: those that `lower.mjs` made are refused there and stay interpreted.
