# A hostile reader: what the pages claimed too much

2026-12-27. An AI agent read the README, features, sizes, the page on speed and the one on security as four people would: the maintainers of wasm3, WACS and WaaS, and somebody who sells a Unity plugin. It compared each number with the script that made it, read the rivals' own pages and sources, and measured the table of speed again, twice. Everything below is repaired unless it says otherwise.

## Wrong

| The page said | What is true |
|---|---|
| WaaS refuses the scripts of JZ, and WACS gives 0 for four of five | **Our own program was wrong:** it read a fraction as a whole number. WACS computes all five right, WaaS three. The other two need tail calls and exceptions, which it does not have |
| A program in C takes about twice as long as on wasm3 | 2.4 times on the mean of eight, up to 2.9 |
| Loops with SIMD take about as long as without | 1 to 2.1 times as long, by our own table, and 2.8 times for two physics engines |
| Nothing in `src` refers to a package | The generator for `[Guest]` uses Microsoft's compiler. Nothing of it runs in the game |
| "201 KB with every part" | Components (98 KB) and one class for all guests (43 KB) come on top |
| Nobody has run `Defaults.cs` yet | It ran that night, and its output was in the repository |

## Not fair to others

| The page said | What was missing |
|---|---|
| WaaS is slower in most rows of the table | **We measured WaaS without its fast loop.** With the package Burst it uses another one, and its page puts that near our speed. We have no Unity editor here, so the number is still missing. The page says so |
| WaaS adds 1.08 MB and WACS 1.94 | From a build for a PC and with another stripping level, beside our numbers for phones, and no script made them. `bench/engine-sizes.sh` does it for all in the same way now: 1.6 and 2.5 MB, or 1.0 and 1.8 with High. The old numbers flattered them, and a reader could not check either |
| WACS starts QuickJS in 589 ms and not in 15 | True, 472 and 14 now, but not why: it compiles all functions first, and this core one at its first call |
| Nothing about engines that compile | On a server or a PC they are many times as fast. The README names Wasmtime near its top now |
| Nothing about the libraries that WACS makes ahead | The page on speed names them beside `tools/to-csharp` |

## Not proven

| The page said | What came of it |
|---|---|
| Burst could win 14 % at most | A guess, and WaaS's page speaks against it. "We do not know", and worth a trial |
| Script engines in C# add 0.7 MB and more | No page had that number. The README names MoonSharp, which is measured |
| Compiled modules are 7 to 10, 5.7, or 5 to 6 times as fast | Three pages, three numbers. Measured twice more: 7.3 and 8.8 on the mean of 20, on a PC. All pages say 7 to 10 on a PC. On a phone nobody measured it |
| 14 hours of random modules | Computing time of four processes. The page says so, with the number of modules |
| 50 to 90 times as long as in our JavaScript engine | Nobody can check it before that engine is public. The page says so |
| "Without a new version of the app, also on iPhones" | **No page named the rules of Apple and Google.** The README has them now, with links |

## What held

- The official tests: 64,201 and 1,876, run again on this core. For 50 more the core refuses the wrong module with other words than the test, and `features.md` says so.
- The sizes of the package: real builds for Android and iOS add 2 to 5 KB more.
- wasm3 ran at its newest commit with `-O3`, and WACS at its newest version in the fastest mode that it has for IL2CPP.
- `unsafe` stands nowhere in `src`. The tests plant more than 800 faults, and the page says 600.
- The list of open faults is that of the `known.txt` files.
- The page on security says itself what nobody showed. I found nothing there that is too large.

## What a hostile reader can still say

1. **All speeds are from one PC in a cloud.** No phone ran the rivals.
2. **WaaS with Burst is not measured.** A Mac with Unity can do it in an hour or so, a guess: a project with WaaS and Burst, and the programs of `bench/programs/Loads.cs`.
3. **The sizes of the rivals are for a program without a game.** A real one shares some classes of .NET with them.
4. **Agents wrote it, attacked it, and wrote this page.** The security page says so of itself.

I did not read the guides for scripts, Lua and components this way, nor the reports.
