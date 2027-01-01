# The original QuickJS, and what our changes were worth

2026-12-31. Scripts in JavaScript ran on QuickJS-ng 0.18.0 with 14 changes of ours. We asked ourselves whether that is not a risk. It was: 0.18.0 has a fault that we shipped, 0.19.0 had repaired it eight days before, and 11 of our 48 places did not fit the new version as they stood. Now **everybody gets 0.19.0 as its makers publish it**, and an engine with two changes lies beside it for who wants it.

| IL2CPP for x64, `-O3` | Before | Original | Fast |
|---|---:|---:|---:|
| QuickJS-ng | 0.18.0 | 0.19.0 | 0.19.0 |
| lines of it that we change or add | 263 | **0** | 76 |
| nine games, mean of the best times | 37.4 ms | 54.5 ms | 44.6 ms |
| the same in million steps | 15.8 | 19.9 | 17.8 |
| the file, zipped | 308 KB | 300 KB | 300 KB |
| finds a long text in a `Map` | not always | yes | yes |

## What was read

**The 40 changes of [0.19.0](https://github.com/quickjs-ng/quickjs/releases/tag/v0.19.0),** and closer those that concern us:

- [1931](https://github.com/quickjs-ng/quickjs/pull/1931): a new hash for each key of a `Map`, also for a text that was put together, and for the tables of objects. It has a key that is random at each start.
- [1923](https://github.com/quickjs-ng/quickjs/pull/1923): 16 repairs, most of them of memory errors that a script alone can reach, such as `clear()` of a `Map` in its own loop. Here such an error stays inside of the module, but it can break the engine.
- 1826 and 1827: two more, in `Array.find` and with regular expressions. 2042: async generators that lost answers.
- 2040: an app can give the time, the time zone and the random bytes. So two of our tricks went, and the module asks WASI for nothing without them.

**The 14 issues and 24 pull requests since then.** None is worse in 0.19.0 for us:

| Issue | Here |
|---|---|
| 2090, 2091: `catch` with a function that keeps its error, and `catch ({x})` with `finally` | wrong in 0.18.0 too, tried |
| 2028, 2055: `super.m` that is a getter, `Set` methods and `size` | wrong in 0.18.0 too, tried |
| 2043: a regular expression such as `/.+/` takes 24 bytes for each letter | since 0.16.0; repaired behind 0.19.0 |
| 2070: 1.2 to 1.9 times slower as a library of Linux | not in WebAssembly |
| 2075: `JS_NewObjectFrom` frees twice | we do not call it, and QuickJS itself does not |
| 2038, 2079, 2084, 2085 | bytecode, modules, shared memory and files, which scripts here do not have |

## What the original needs here

No line of it is changed. [quickjs-settings.h](../../plugins/guests/quickjs-settings.h) is read before it, and that is ours as the bridge is:

- **The time and random bytes** come from the bridge, by the new door of 0.19.0. They begin with `Clock`, as `ScriptHost` promises.
- **Depth.** WebAssembly keeps most of a frame where QuickJS cannot measure it. So 28 of [91 ways to go deep](scripts/quickjs/deep.mjs) ended all calls that the core allows, and with them the engine, among them `JSON.parse` of 100,000 brackets. Eight places of our patch took care of it. Now the settings give the compiler another way to ask for the stack, which takes 64 bytes of it, and tell it by a declaration that six functions keep their variables there. **None of the 28 ends the engine any more**, and a function calls itself as deep as before, 836 times. It costs 2.5 % of the steps that reading a script takes.

**Below the 8,192 calls of `Limits.Depth` this does not hold.** With 5,000, 14 more of the 91 end the engine, where the one of before had none. Who sets it lower gets a stopped engine for a script with thousands of brackets, and not an error that it can catch.

Three of the 91 end as they did before: `s = 'a' + s + 'b'` takes too long, and a function bound 100,000 times has a name of 600 KB each time.

## Speed without a change in QuickJS

| Tried on the untouched source | Steps | KB, zipped | |
|---|---:|---:|---|
| `-O2`, as before | 20,233 | 311 | |
| `-Os`, the same limit for inlining | 20,189 | 302 | taken |
| `--rse` of wasm-opt | -0.6 % | -3 | taken |
| four functions always inlined, by a declaration in the settings | -1.5 % | +1 | taken |
| the `switch` that QuickJS takes with Emscripten | +0.6 %, **-5 % time** | 0 | taken |
| limits for inlining from 100 to 225 | -0.2 to -1.7 % | +6 to +43 | no |
| `-O3`; only functions marked `inline` | 0; +23 % | +8; -33 | no |
| a profile of the nine games (`-fprofile-instr-use`) | +4 % | -10 | no |
| 25 passes of wasm-opt; `-O2` to `-O4` of it | -0.1 to +4.8 % | -6 to +2 | no |
| a later start of the garbage collection | 0 | 0 | no |
| one thing of each size kept, so that no block is made anew | games 0, a small script -25 % | 0 | no: the start takes 17 % longer, and 0.07 ms for each script is nothing |

All of it together is 7 % of the time. The rest is in how QuickJS works.

## Each of our changes, once more

By itself on the original, one on top of nothing. Steps are exact. **Times are good to 4 %:** the same file took 52 ms in one run and 54.5 in another, whatever the number of rounds, for its place in memory decides too.

| Change in 0.18.0 | Steps | Time | Now |
|---|---:|---:|---|
| Shapes of small objects stay | -7.0 % | **-14 %** | **kept**, shorter: a shape is looked at when it is made, and not at each object |
| `f(...list)` without an iterator | -4.5 % | **-11 %** | **kept**, shorter |
| malloc and free with one look at the size | -1.3 % | -5 %; -3 % behind the two | dropped: 45 lines in somebody else's allocator for what cannot be told from chance |
| `for (x of list)` | -1.1 % | -4 %; -2 % | dropped |
| Numbers with a fraction compared at once | -1.5 % | -3 %; -4 % | dropped, the nearest to the line |
| A shorter hash for names | -1.4 % | -2 % | dropped. The new one is there against made-up names |
| A field of a literal goes straight in | -0.9 % | -2 % | dropped |
| Two hints for clang in the main loop | 0 | -2 % | dropped |
| The next element of a list that C makes | -1.0 % | -1 % | dropped |
| `f.apply(x, list)` without a copy | -0.6 % | -1 % | dropped |
| Equal texts by their address; `i++` of a `let` | -0.3; -0.5 % | 0 | dropped |
| No counter for interrupts | -1.3 % | +2 % | dropped |
| A `switch` as the main loop | +0.5 % | -5 % | a setting |
| Stack for what goes deep | 0 | 0 | a setting |
| Whole numbers as keys of a `Map` | | | 0.19.0 does it |

All that were dropped are worth 15 % together: 37.8 ms with everything, 44.6 with the two.

**Steps are not time.** We chose by steps at first and saw 1.25 times as many for the original. On the clock it was 1.53 times, and the `switch` alone, which steps called worse, brought a seventh of that back.

## What it means for a game

| The best of 16 that took turns, µs | Before | Original | Fast |
|---|---:|---:|---:|
| two numbers into C#, one back | 0.90 | 1.01 | 1.02 |
| a text there and back | 1.8 | 2.1 | 2.0 |
| read a property | 0.71 | 0.82 | 0.82 |
| a record with three fields into C# | 9.9 | 14.7 | 11.0 |
| C# calls a function of the script | 1.9 | 1.9 | 1.9 |

| Steps | Before | Original | Fast |
|---|---:|---:|---:|
| a frame of the sample *Towers*; its longest | 10,805; 44,338 | 13,930; 52,000 | 13,690; 51,300 |
| a window with 100 parts, two calls | 48,834 | 49,232 | 49,247 |
| the same, each part fetched, a function each | 767,077 | 853,087 | 825,282 |
| a script of one line, `Run` | 12,520 | 21,211 | 19,748 |
| to read 455 KB of scripts, for each byte | 144 | 157 | 157 |
| `JSON.parse` of 578 KB | 71 million | 86 million | 78 million |

*Towers* is the mean of four plays. *Arena* throws dice, and takes 15,700 to 18,200 steps with any of the three, so it does not tell them apart. **A game like these gains 2 % from the fast one:** it is for scripts that make many objects.

No sample gets too slow. *Arena* needs 0.2 ms of the 8.3 that a frame has at 120 a second, calculated for the Moto G Play with 13.2 ns for a step. **Nobody ran these files on a phone.**

## Is it still JavaScript?

- **[test262](scripts/quickjs/test262.sh)**, at the commit that 0.19.0 names: 82,550 tests, 64 errors, the same with our two changes and without. They are in QuickJS's list of known ones. 0.18.0 has 92 on the same tests: 28 for `Date` are repaired, and **0.19.0 has none that 0.18.0 had not.**
- **With AddressSanitizer and UBSan** the fast one ends the same way: `language` and `Map`, `Set`, `Array`, `String`, `Object`, `WeakRef` and `FinalizationRegistry` of the built-ins, 31,600 tests, no wrong access. The lists, objects, calls, classes and loops once more with a garbage collection at each allocation, 2,500 tests.
- **Our own tests** run with both files: `test/check.sh guests fast`.
- **New tests:** a `Map` with a long text that was put together, `console.engine`, an object with 4,000 names, an object of the game in a prototype that goes, lists put together with holes. The one for the text fails with the engine of before. Whole numbers as keys had one.
- **The package for Unity:** `unity/check.sh` fails at the commit that this work began with, for a warning of TextMeshPro in the sample with windows. With the newer main below this work it passes.
- **An app of before with the new files:** the C# of 2026-12-28 and that of the morning of 2026-12-31, each built from history, ran their own tests for JavaScript with both files: 6,341 and 23,800 checks, none wrong. **The app of today with the file of before:** all right but the text in the `Map` and the name of the engine.

## Lua

5.5.1 of 3 August 2026 is still the newest. Its [page of faults](https://www.lua.org/bugs.html) has 13, each with a repair in its repository and none in a release. Two can give a wrong number: a `for` with a bound that is no number, and `-0.0 - 0`. The others are rarer still. We wait for 5.5.2, for the reason of this page.

## What was not tried

- A phone, and Unity's editor.
- test262 on the `.wasm` files themselves. It ran on the same source for x64, compiled by gcc; the tests of ours are what runs on the files.

## Do it again

`2026-12-31-the-original-quickjs/run.sh original= shapes=SHAPES two="SHAPES SPREAD"` builds 0.19.0 with any of the old changes and prints steps and times. `scripts/quickjs/try.sh steps FILE.wasm` counts steps alone, `try.sh deep` goes deep.
