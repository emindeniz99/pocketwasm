# js2 on the core, and a main loop that parts do not slow down

2026-12-26, branch `feat/csharp-wasm-gc`, after [garbage collection](2026-12-25-garbage-collection.md). Three answers:

- **js2's modules run on the core as they do in V8**, also in js2's own test of itself.
- **js2's compiler runs on the core too, and is far too slow there:** ten minutes for a script of a few lines.
- **A module pays almost nothing for parts that it does not use.** On x64 it was a fifth.

## js2 against its own number

js2 0.71.0 states that it passes 88.2% of test262 without a JavaScript engine beside it (42,560 of 48,232). `test/Compilers/run.sh test262 600` takes 600 random files and js2's own runner: the official harness, each test plain and in strict mode, with what waits for promises and what the test prints.

| | |
|---|---:|
| tests that js2's runner does not skip | 595 |
| pass in its runner, on V8 | 470 (79.0%) |
| the same without Temporal | 466 of 537 (86.8%) |
| pass on the core | **the same 470**; in 60 of them js2 has to refuse a wrong program, and nothing runs |
| modules that ran | 576; **all end as in V8, with the same text** |
| an average module | 520 KB with the harness, 47 ms on .NET with reading and checking |
| the largest store | 84 MB |

js2's tests of Temporal need one more module, which js2 builds in minutes; it was not there, so 54 of 58 fail. With 537 tests the share is right to about 3 points, so 86.8% fits what js2 states.

No module of this sample imports anything. The report of the day before said that 381 of 600 pass: that was an older way to wrap the tests, which js2 no longer uses for its number.

## Five scripts

`bench/js2.sh`, IL2CPP, x64, `-O3`, stripping Minimal, ms, the median of three runs on a shared machine:

| Script | csharp-js-engine | js2 on the core | JZ on the core |
|---|---:|---:|---:|
| `fib` | 16.9 | 12.9 | **9.5** |
| a loop with numbers | **59.4** | 281 | 152 |
| many small objects | 30.6 | 80 | 33.1 |
| an event of a game | 12.8 | 135 | 12.7 |
| texts | **35.2** | 111 | 244 |

The day before, `fib` took js2 18 ms and the loop 430. JZ and our engine stay the choice for a game; js2 is for JavaScript that JZ refuses and that has to behave by the book.

## js2's compiler on the core

js2 cannot compile itself yet; its documents name that as a goal. But its bundle with TypeScript, 23 MB of JavaScript, runs in QuickJS without any host, and QuickJS runs on the core (`scripts/js2-in-quickjs`). It compiles `fib.js` to the same 157,052 bytes there as in QuickJS on V8.

| | loads | compiles `fib.js` | memory |
|---|---:|---:|---:|
| Node | 1 s | 3.3 s | |
| QuickJS.wasm on V8 | 5 s | 23 s | 260 MB |
| QuickJS.wasm on the core, IL2CPP x64 | 105 s | 528 s | 261 MB |

So a game cannot compile with js2 on the phone. Compile on a server or a build machine and send the module.

## The main loop

`bench/count.sh`: machine instructions of the main loop for three programs in C, against a build without any part. It gives the same number each time.

| | x64 before | x64 now | ARM64 before | ARM64 now |
|---|---:|---:|---:|---:|
| `loop` | +23.0% | +0.6% | +3.0% | 0 |
| `fib` | +19.1% | −0.5% | +5.6% | +1.0% |
| `sort` | +22.7% | +2.1% | +7.7% | +3.2% |

Without garbage collection the numbers of now are the same to the last instruction, on both. What is left in `sort` is mostly memory in pieces.

The loop has more values than x64 has registers, and x64 keeps only six over a call. So each of these cost every instruction of every module, whether it used the part or not:

1. **Each further place that calls something and comes back.** Operations of objects and vectors, checks for other memories and `ref.as_non_null` stand behind one call now, `Rare`. Those of objects made a call before too.
2. **The address of the instruction as an argument**, for `Simd`.
3. **A second way into the loop**, for a call that was paused. It comes in like every other call now, with a function whose one instruction goes on.
4. **The globals in a variable of their own.**

What did not help: `throw` in a method of its own, one call for each operation of objects that does all of it (worse, 11% instead of 5), and the rare arithmetic behind `Rare` (the same count, and loops with remainders 20% slower).

25 programs of `bench/speed.sh` (C, QuickJS, JZ), x64, against the core before: the geometric mean of the time is 9% lower with the first four, and 11% lower again when the rare arithmetic went back into the loop. Both runs shared the machine with others, so read them as 10 to 20%.

The game gets 234 bytes smaller (ARM64, `-Os`, stripping High, zipped: 135,220 before, 134,986 now).

## Checked

`test/check.sh` and `test/il2cpp.sh` on x64 pass. Of 87 planted faults in references and objects the tests notice 86, of the 186 others 181. The six that they miss are not in this work: a compact import, memories and tables of other kinds, joined modules and a function while it is made. The branch `test/csharp-wasm-attack` has tests for the memories and tables.

Not tried: ARM64 under an emulator since this change of the loop (only counted there), a real phone, js2 with Temporal, js2's module for `eval`.
