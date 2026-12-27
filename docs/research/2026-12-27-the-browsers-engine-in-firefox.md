# The browser's own engine in Firefox, and what it brings in each browser

Until 2026-12-27 nobody had tried `WASM_BROWSER` in Firefox. It works there. [docs/browser.md](../browser.md) says when a game should take it; this page has the numbers behind it.

Measured on 2026-12-27 in a container with 4 cores, with Unity 6000.0.85f1's il2cpp and emscripten, `-O3`, without the editor. Firefox is 162.0.2 from Mozilla without a window. Chromium is the one of Playwright. `jsc` and WebKitGTK are the engine of Safari, as a program and in a page. No real Safari and no phone.

## What Firefox does

- The official tests of 3.0: 60,362 passed, 0 failed, 154 failed for the reasons that Chromium has too.
- 35,402 calls of random modules do the same as in V8, and 20,000 damaged modules do no harm.
- 221 attacks end in time, the 16 modules that make garbage without end stop, and so do the calls without end.
- 300 instances with a memory fit into a page. Chromium has room for some 124.

One thing was wrong: the kind of an error. Firefox says "index out of bounds" for a memory and for a table, and "indirect call to null" for an empty place in a table. The second is now "uninitialized element", as the standard says. The first stays as Firefox says it, because nobody can know which of both it was. Before, a call behind the end of a table was called an error of the memory.

## How fast

`bench/browser.sh speed chromium jsc webkitgtk firefox`: the best of three rounds. Another run in Firefox gave 19.1 times, so read the mean as good to about 3.

| ms, interpreted / browser | Chromium | Firefox | `jsc` | WebKitGTK |
|---|---:|---:|---:|---:|
| C loop | 33.4 / 2.54 | 45.1 / 2.56 | 40.6 / 1.9 | 40.9 / 1.9 |
| C fib | 2.98 / 0.195 | 4.36 / 0.34 | 3.46 / 0.26 | 3.42 / 0.3 |
| C sieve | 17 / 1.19 | 23 / 1.3 | 19.3 / 1.14 | 19.5 / 1.14 |
| C planets | 6.89 / 0.215 | 8.98 / 0.18 | 7.58 / 0.2 | 7.6 / 0.2 |
| C matrix | 10.8 / 0.255 | 13.3 / 0.3 | 12.3 / 0.26 | 12.3 / 0.28 |
| C checksum | 8.58 / 0.475 | 11.2 / 0.46 | 9.78 / 0.42 | 9.7 / 0.44 |
| C sort | 5.04 / 0.41 | 7.18 / 0.56 | 5.66 / 0.46 | 5.88 / 0.42 |
| C particles | 5.81 / 0.175 | 7.8 / 0.38 | 6.32 / 0.18 | 6.36 / 0.18 |
| QuickJS starts | 18.4 / 24.8 | 18.6 / 41.5 | 19 / 52.1 | 18.2 / 46.3 |
| JS fib(20) | 40.8 / 3.43 | 52.7 / 2.62 | 41.9 / 3.18 | 42.4 / 3.1 |
| JS 20,000 objects | 265 / 9.71 | 345 / 19.3 | 271 / 14 | 273 / 13.9 |
| JS entities | 10.1 / 0.625 | 12.7 / 0.68 | 10.3 / 0.88 | 10.3 / 0.84 |
| JS vectors | 11.8 / 0.48 | 14.8 / 0.7 | 12.7 / 0.62 | 12.7 / 0.62 |
| JS particles | 5.37 / 0.21 | 6.64 / 0.38 | 5.36 / 0.42 | 5.48 / 0.42 |
| JS path | 10.5 / 0.405 | 12.9 / 0.84 | 11 / 0.66 | 11 / 0.7 |
| JS events | 21.1 / 0.88 | 25.9 / 1.68 | 22.2 / 1.5 | 22.2 / 1.46 |
| JS inventory | 9.21 / 0.36 | 11.1 / 0.74 | 9.52 / 0.56 | 9.62 / 0.56 |
| JS results | 11.2 / 0.345 | 13.7 / 0.66 | 11.8 / 0.54 | 12.1 / 0.52 |
| JS behaviour | 2.38 / 0.105 | 2.92 / 0.16 | 2.4 / 0.2 | 2.42 / 0.2 |
| JS parse | 11.1 / 0.6 | 13.3 / 0.88 | 11.7 / 0.84 | 11.8 / 0.86 |
| **mean, times as fast** | 1.0 / 18.2 | 1.0 / 16.0 | 1.0 / 15.1 | 1.0 / 15.2 |

## What single things cost

`test/Browser/web.sh costs`, one run each. Chromium compiles a function when somebody calls it first, so the first script of QuickJS is slower there.

| Interpreted / browser | Chromium | Firefox | `jsc` |
|---|---:|---:|---:|
| Read QuickJS, ms | 13.05 / 23.32 | 16.84 / 35.26 | 13.38 / 37.72 |
| Start QuickJS, ms | 20.08 / 27.50 | 21.62 / 38.20 | 21.18 / 55.16 |
| Its first script, ms | 4.08 / 11.40 | 4.22 / 0.26 | 3.70 / 1.80 |
| A call of the module, ns | 71 / 226 | 91 / 331 | 66 / 367 |
| A call of C#, ns | 58 / 192 | 96 / 251 | 51 / 254 |
| `Memory.ReadInt`, ns | 8 / 16 | 8 / 13 | 6 / 13 |
| `Memory.Read` of 1 KB, ns | 16 / 830 | 21 / 854 | 26 / 1031 |
| `Memory.Write` of 1 KB, ns | 63 / 75 | 70 / 90 | 67 / 130 |

A start in the browser costs 18 ms more in Chromium, 35 in Firefox and 58 in `jsc`: read and start together. Each millisecond of interpreted work saves some 0.94. So the browser pays off after 20, 40 and 60 ms of such work.

A call costs 130 to 300 ns more, and an interpreted instruction some 3 ns. So a function has to run for 50 to 100 instructions before the browser is quicker.
