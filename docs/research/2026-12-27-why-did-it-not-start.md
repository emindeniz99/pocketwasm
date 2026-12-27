# Why did the event not start on this phone?

2026-12-27, on 82f950593. Somebody in a team has a phone, the log and this question, and did not choose the engine. The package ran on the stand-in for Unity of `unity/check.sh`, as a finished game and as a development build, with *Full*, *Tiny* and *One class for all guests*. No real phone and no real network took part: what Unity says without a network is Unity's own text, with the address behind it.

| Mistake | What the log said | Now |
|---|---|---|
| a wrong address | `HTTP/1.1 404 Not Found` and the address | the same |
| the server sends a web page, half of the file or nothing | `no .wasm file. A web page, zipped, text?`, `the file is cut off or damaged`, `the file is empty`, all without the address | the address too |
| an old file on the device, the server has a newer one | **nothing**, and the old one ran | a development build: `takes version 1, which this device kept, and does not ask the server. A higher Lowest Version makes it ask` |
| a member that the class does not have | Lua: `shop:2: attempt to call a nil value (field 'pays')`. JavaScript: **`TypeError: not a function`**, no place | `shop:2:8: TypeError: not a function` |
| the same, only read | Lua: an error when it is used. JavaScript: `undefined`, no error | the same. The types for an editor find it |
| a typing error in a script | Lua: the line. JavaScript: **no line** | the line and the column |
| a plugin for another version | `unknown import: game.seen. Imports.Add has to give it as ":"` | a development build asks whether the module is for a newer version of the game |
| a plugin for a class with `[Guest]` that is not given or older | **the same advice, `Imports.Add`, which is wrong here** | `A class of the game with [Guest] gives it, with AddTo`, or the tick |
| a function with another name | `the module exports no function begin. See Module.ExportNames` | a development build adds the names that are there |
| too little memory | `memory too large` | `it begins with 2 MB, above Limits.Bytes`, and that this is *Megabytes* |
| a tick that is off | the define, and in a development build the page of settings | the same |
| a component without its tick | the define and the tick | also that it can become a module before you publish it |
| a WASI program without WASI | `This is WASI: take the class Wasi or Services` | the same |
| a mistake of the game in `Started` | **`could not load it`** | `could not end what the game does in Started`, with the calls in the script |

A development build says more than a finished game: which tick, which field. These hints are not in the finished game and cost it nothing.

**What it costs a game,** ARM64, `-Os`, zipped, by `tools/sizes.py try` before and after, in two steps:

| | Minimal | High |
|---|---:|---:|
| Tiny, the first step only | 58 | 342 |
| Full | 164 and 406 | 191 and 139 |
| with classes for guests | 144 and 163 | 426 and 306 |

A line of such a table is good to some hundred bytes, for zip packs the whole program again.

**Not looked at:** the host of events in `samples/scripts/host`, which has reports of its own, and Python, which was not built here.
