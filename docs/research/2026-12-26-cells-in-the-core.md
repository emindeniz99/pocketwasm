# Cells of 8 bytes in the core

**The new form is in the core on this branch: 31 % less time on a Moto, 27 % less on a PC, and less than half the memory for translated code.** A game's download grows by 1 to 4 KB: Tiny from 131 to 135, Full from 201 to 204 ([sizes](../sizes.md)). The wish was that the core does not grow; that did not work out.

It puts two trials of 2026-12-26 together: [the cells](2026-12-26-is-our-fast-form-right.md) and the shorter main loop of another session (its report is `2026-12-26-faster-loop.md`).

| | core before | now |
|---|---:|---:|
| Time on a Moto G Play 2024, 22 programs ([measured on the device](2026-12-26-combined-form-on-devices.md), with an earlier state) | 100 | **69** |
| Time on the large core of an M2, the same | 100 | **91** |
| Time on this PC, 25 programs | 100 | **73** |
| Single operations of an ARM64 processor in the main loop, QuickJS | 100 | **59** |
| Memory for the steps of all of QuickJS | 2,275 KB | **1,049 KB** |
| the same for one event | 360 KB | **169 KB** |
| Until QuickJS is there, its file known | 6.6 ms | 5.8 ms |

**The main loop never reads outside of the code, whatever the compiler does wrong.** An earlier state of this branch left that check out and trusted the compiler. The check is in another place now, where it costs nothing on x64 and 1 to 5 % of the operations on ARM64. [How](#the-check-of-the-next-cell) is below.

---

## What an instruction is now

One `long`. [How it works](../how-it-works.md#how-things-are-laid-out) has the layout and an example. The short version: 8 bits for the operation, 12 for the register of the result, 12 for the first operand, 32 for a second register, a constant, an offset, a function or the length of a jump.

The first trial made the old instructions and packed them in a second pass. The compiler writes the cells at once now, so that pass and its 3.6 KB are gone.

## What each part brings

Each part went in alone, and stayed only when it was worth its bytes. Time: `bench/layouts.sh`, x64, `-O3`, against the core of a6c40415. Bytes: ARM64, stripping High, zipped, `-O3` / `-Os`.

| Part | Taken from | Without it | Its bytes |
|---|---|---:|---:|
| all | | **0.737** | |
| constants that a loop needs stay in 8 registers of the function | the other trial | 0.752 | 353 / 357 |
| a sum goes into the jump, the global variable or the table of jumps behind it | the other trial, made wider | 0.755 | 918 / 384 |
| two copies in one cell | the first trial (`fused.py`) | 0.741 | 215 / 359 |
| `a + (b << n)`, a place in an array | new | 0.746 | 82 / 184 |
| a loop has no step of its own; a jump that is taken looks at the fuel | the other trial | not taken out alone | -280 / -83 |
| `a > b` is `b < a`, so 20 cases of the `switch` are gone | the other trial | not taken out alone | fewer |
| `and` with a jump behind it | the other trial | nothing | **left out** |

## Time

x64, `-O3`, four alignments of the blocks in the main loop, three rounds by turns, the best of each. The core before is 3de0e2c4. The mean of each alignment alone is 0.723 to 0.728, so this is no luck of the place. The last column is another run of the same day.

| ms | core before | now | with the check at each cell |
|---|---:|---:|---:|
| C loop | 23.1 (1.00) | 16.5 (0.72) | 17.2 (0.75) |
| C fib | 2.09 (1.00) | 1.69 (0.81) | 1.91 (0.92) |
| C sieve | 11.2 (1.00) | 8.04 (0.72) | 8.53 (0.77) |
| C planets | 4.54 (1.00) | 2.8 (0.62) | 3.25 (0.72) |
| C matrix | 7.51 (1.00) | 4.95 (0.66) | 5.92 (0.79) |
| C checksum | 6.11 (1.00) | 3.67 (0.60) | 4.87 (0.80) |
| C sort | 3.5 (1.00) | 2.55 (0.73) | 2.79 (0.80) |
| C particles | 4.05 (1.00) | 3.03 (0.75) | 3.39 (0.84) |
| QuickJS starts | 12.3 (1.00) | 11.5 (0.93) | 11.6 (0.95) |
| JS fib(20) | 26.5 (1.00) | 19.6 (0.74) | 21.3 (0.81) |
| JS 20,000 objects | 169 (1.00) | 117 (0.69) | 128 (0.77) |
| JS entities | 6.72 (1.00) | 4.71 (0.70) | 5.2 (0.79) |
| JS vectors | 8.44 (1.00) | 5.9 (0.70) | 6.42 (0.78) |
| JS particles | 3.53 (1.00) | 2.56 (0.73) | 2.78 (0.80) |
| JS path | 7.48 (1.00) | 5.68 (0.76) | 6.05 (0.82) |
| JS events | 15.6 (1.00) | 12 (0.77) | 12.8 (0.83) |
| JS inventory | 6.64 (1.00) | 5.07 (0.76) | 5.46 (0.83) |
| JS results | 8.1 (1.00) | 5.88 (0.73) | 6.47 (0.81) |
| JS behaviour | 1.58 (1.00) | 1.15 (0.73) | 1.27 (0.81) |
| JS parse | 8.35 (1.00) | 6.74 (0.81) | 7.08 (0.85) |
| JZ fib | 9.25 (1.00) | 8.15 (0.88) | 9.04 (0.97) |
| JZ loop | 154 (1.00) | 99.2 (0.64) | 109 (0.71) |
| JZ objects | 33.8 (1.00) | 22.7 (0.67) | 26.4 (0.79) |
| JZ text | 251 (1.00) | 171 (0.68) | 203 (0.81) |
| JZ event | 13.2 (1.00) | 9.21 (0.70) | 10.6 (0.81) |
| **mean** | **1.00** | **0.725** | 0.812 |

Nothing got slower. "QuickJS starts" is mostly reading and checking the file, which did not change.

**The merge with the newest core cost a third of this at first, and shows how easily that happens.** Stacks in the main loop brought a new comparison at each call. It compared with a field of the store and not with the length of the array. clang then had no register of the processor left for the list of the memory and read it from the stack each time: 0.80 of the time and not 0.73, and 23 % more ARM64 instructions in QuickJS. No test shows such a thing. `count.sh` does, in five minutes, and the same number each time: run it after each change of `Store.Run`.

**On ARM64 less of it arrives**, because clang writes one indirect jump for the whole `switch` there, and on x64 one behind each case. The report from the devices found that this one jump is what holds Apple's large cores back, and tried a second `switch` behind the 8 most common cells: 18 % and not 9 % less time on the M2, 35 and not 31 % on the Moto, for 0.7 KB. That is not in here. In C# it would be 8 copies of a list with 256 lines.

ARM64 instructions of the main loop (`count.sh`, `-O3`):

| | core before | now | with a check at each cell | with a mask | without a check |
|---|---:|---:|---:|---:|---:|
| C loop 6000 | 1,014,519 | 492,329 (0.49) | 543,352 (0.54) | 514,837 (0.51) | 468,326 (0.46) |
| C fib 14 | 328,967 | 254,207 (0.77) | 266,540 (0.81) | 259,461 (0.79) | 250,789 (0.76) |
| C sort 150 | 1,158,659 | 670,548 (0.58) | 709,555 (0.61) | 691,210 (0.60) | 655,777 (0.57) |
| C planets 50 | 1,572,356 | 740,411 (0.47) | 805,043 (0.51) | 773,145 (0.49) | 730,753 (0.46) |
| QuickJS small-script | 49,405,293 | 29,367,213 (0.59) | 31,189,161 (0.63) | 30,091,860 (0.61) | 28,586,269 (0.58) |
| Lua small-script | 39,763,261 | 24,001,507 (0.60) | 25,529,471 (0.64) | 24,616,320 (0.62) | 23,343,978 (0.59) |
| Event offer | 3,240,204 | 2,019,459 (0.62) | 2,150,312 (0.66) | 2,068,155 (0.64) | 1,968,983 (0.61) |
| Event hunt | 16,035,498 | 9,869,573 (0.62) | 10,543,643 (0.66) | 10,119,163 (0.63) | 9,622,788 (0.60) |

## Memory and starts

| KB for all functions | before | now |
|---|---:|---:|
| QuickJS | 2,275 | **1,049** |
| Lua | 993 | **469** |
| `offer` / `daily` / `wheel` | 360 / 395 / 360 | **169 / 186 / 169** |
| `questions` / `hunt` | 398 / 421 | **188 / 199** |

The stack of each store is 32 KB longer, 64 with vectors.

| ms, x64, the best of 15 rounds, on 5988eb96 | before | now |
|---|---:|---:|
| QuickJS, file known | 6.60 | 5.80 |
| of it translating | 1.09 | 1.30 |
| and its first script | 10.73 | 11.78 |
| of it translating | 4.15 | 4.70 |
| the event `hunt`, file known | 3.38 | 3.31 |
| all functions of QuickJS translated | 9.18 | 10.23 |

Translating takes 9 to 35 % longer, and a script that runs only once does not bring that back on this PC. The rest of that millisecond in "and its first script" is noise of this machine as much as anything: single rounds differ by more.

## Size

The core alone, without the package, by `bench/size.sh`, ARM64, stripping High if nothing else is said, zipped, in bytes. *Everything* is without a define. *Before* is 3de0e2c4:

| | `-O3` before | now | `-Os` before | now |
|---|---:|---:|---:|---:|
| the smallest core | 57,129 | 59,312 (+2,183) | 52,041 | 54,335 (+2,294) |
| with the validator | 63,918 | 67,040 (+3,122) | 58,871 | 60,932 (+2,061) |
| everything | 186,301 | 189,138 (+2,837) | 167,728 | 169,691 (+1,963) |
| the smallest core, stripping Minimal | 60,272 | 65,177 (+4,905) | 55,846 | 58,387 (+2,541) |
| with the validator, stripping Minimal | 70,306 | 72,839 (+2,533) | 62,518 | 66,142 (+3,624) |
| everything, stripping Minimal | 198,347 | 201,198 (+2,851) | 181,637 | 183,340 (+1,703) |

`test/grows.sh` looks at the DLL, which grew by 4.6 KB: most of it is C# code of the compiler, for the steps that it joins. The main loop got smaller.

The machine code hardly grew: from 0.9 KB less to 2.0 KB more before it is zipped, by build. `Store.Run` went from 14.2 to 7.7 KB at `-O3`, and the compiler took that place. The rest is names in the metadata, 0.5 to 1.1 KB zipped, and code that repeats itself less and so packs worse.

## The check of the next cell

Two array checks stood in the way of the speed: one at each register, which the window of 4,096 makes needless, and one at each step that is taken from the code. With the second one each step has two ways to go on. Without it the way to the next step is one block, and clang copies that block behind each case for x64.

`Cell.At` has no check in a program of IL2CPP. `Store.Run` makes sure of the place before, with two rules:

1. **Each function ends in a cell that does not go on.** The compiler adds it behind everything it wrote, whatever that was: a 0, which is `unreachable`. A step alone moves the place by 1, so it cannot get past that cell.
2. **Whoever moves the place by anything else looks whether it is in the array**: a jump, a call, a return, and each step of more than one cell. A jump looks at the fuel there already. A place outside ends in a trap, "a jump out of the code".

So this does not rest on the compiler being right. `Damaged` in `test/Safety` cuts the code of functions off at each cell, gives each cell wrong lengths and turns single bits around. It runs in a program of IL2CPP without array checks too. Five planted faults, one for each place that looks, are noticed.

A new operation can forget the look. `tools/checks.py`, a part of `test/check.sh`, reads `Store.Run` for that: an operation that changes the place or the code may not take the next cell with a plain `break`, and neither may one that such an operation goes on in. It noticed each of twelve wrong ways that were tried, among them a new operation that adds 2 to the place, one that gives the place to another method, and a second call of `Cell.At`.

What was compared, `bench/layouts.sh` and `count.sh`:

| | time, x64 | ARM64 operations, QuickJS |
|---|---:|---:|
| no check at all, as this branch had it | 0.725 | 0.58 |
| **the two rules** | **0.725** | **0.59** |
| a mask on each place, with arrays of 2, 4, 8 and so on cells | 0.766 | 0.61 |
| the check of C# at each cell | 0.812 | 0.63 |

The mask also makes arrays longer than the code. The two rules cost one cell for each function, 14 KB of QuickJS's 1,049.

`Memory.In` is the other place on the list of those without a check (`tools/checks.py`, `bench/unchecked.py`). It cuts the place to the size of a piece, only `Memory.Make` makes pieces, and a planted fault that makes them one word shorter is noticed.

**Saved starts and kept modules need no new number.** Neither holds register code: a state can only be saved while nothing runs, and a kept module is the file as it came.

## What a reviewer should know

- **Steps are counted differently.** A loop costs nothing by itself, joined operations cost one, a constant of 64 bits costs two. `Limits.Fuel` means about the same work as before.
- **"Out of fuel" in a loop names the first instruction in it**, and no longer the `loop`.
- **A run stops at a loop or a call and nowhere else**, as `Execution.Run` says. An earlier state broke that, see below.
- **A function pays once for its translation**, though one with a loop is translated from its start again when the loop comes.
- **A function with a loop takes 8 registers more**, and clears those that it has no constant for. At first it did not, and a collector kept objects that nobody held; a test of the newest core found that.
- **A function without code, or one that meets old registers, starts in `Store.Begin`** and then goes on as after a call. A function without code says that it needs 2^30 registers, so one comparison finds both.
- **A deep call ends a little earlier** when the function has a loop, because of those 8 registers.
- **A function with more than about 4,080 registers takes a slower way.** None of the modules here has one. `test/Random` makes them now.
- **`Limits.Registers` is the only length of the stack.** The array is 4,096 longer. A new comparison with the length of the array would let a function use 4,096 too many; the merges had six of those.

## The fault that got through

**The version that the Moto and the M2 ran (86a8a92a) had a fault in the compiler, and it is repaired.** After `x = 5`, a jump on `x == y` took the 5 into itself and removed the instruction that had written it, although that one had written a variable. `x` kept its old value. The programs on the devices gave the right results all the same.

The official tests, 14 languages and thousands of random modules passed. One of the 500 modules that `test/Lower` translates showed it, a test that came with the newest core. The random modules had missed it because they hardly ever read a variable right after they wrote it, and programs do that all the time. `test/Random/make.js` writes conditions, sums and places in arrays as compilers do now, and finds the fault by itself. After the repair 3.7 million calls of 225,000 modules agree with V8.

**A second look at each rule that joins or drops steps found one more**. No official test and no program had shown it. After `i += c` had gone into the jump of an endless loop, the place of that sum stayed marked. The next jump, in code that nothing reaches, took the first jump for a sum and removed it, so the endless loop came to an end. `Jump` forgets the mark now, and `test/Safety` has the module.

**And a promise was broken that nobody had a test for.** A run of a paused call stopped behind a long `memory.fill`, a call of C# and a jump forward, and this report called that harmless. It is not. The converter of components moves a memory in straight code and then writes down where it is, and C# may ask the module something between two runs. 9 of 300 mixed games of `test/AttackTasks` went wrong, a test that came with a merge. Now a run stops at a jump back or a call of a function of the module, and all of 12,000 games are right, as with the core before. The main loop does not pay for it: only when no steps are left does it look which way the jump went. `Whole` in `test/Safety` holds the promise.

Whoever joins steps next has these questions to answer for each rule:

| Rule | What it takes back | Why nobody misses it |
|---|---|---|
| `Condition` | a comparison | its result is the condition itself, an operand that is gone after the jump |
| `Condition.WithConstant` | a constant before that | it went into an operand and not into a variable, and no jump comes between the two |
| `Sum`, for `global.set` and `br_table` | an addition | the same as `Condition`, and nothing was written since, so its operand still has the value |
| `Binary`, for `AddShifted` | a shift | the same |
| `Binary`, for `GlobalGetAdd` | nothing; the read of the variable changes | the same |
| `Set.Retarget` | a copy | the operand is gone, and the instruction writes its result last |
| `Copy`, for `CopyTwo` | nothing; two copies become one | they run in the same order, and no jump comes between them |
| `Jump`, for `AddBr` | an addition into a variable | the jump does the addition first, so a pause, a trap or a handler behind it sees the new value |
| `Compiler.Objects`, `ref.cast` | a cast | the jump right before found the same of the same register, and no jump comes between them |
| `Kept` | constants in a loop | their registers belong to no variable and no operand, and are written at the start of each call |

A `catch` and a handler of a suspended stack begin behind a jump of their own, so nothing before them joins with them. A saved state has no registers. Each rule has a planted fault.

## Tests

| | |
|---|---|
| `test/check.sh` | all 76 lines `ok`. A note says that the tables of sizes belong to an earlier state |
| `test/il2cpp.sh`, x64, all parts | right, but for five numbers whose last digits il2cpp writes in another way, as before |
| the same with `CHECKS=off`, as WebGL is built | `spec`, `random` and `safety` right, damaged code among them |
| the same for ARM64 in qemu | `spec` and `random` right |
| `test/mono.sh` | right, but for the same five numbers |
| `unity/check.sh`, `unity/Trial/check.sh` | right, with 23 parts in the app |
| `test/AttackTasks`, mixed games | 12,000 of 12,000 right |
| `test/Faults/plant.py` | 614 of 614 noticed: 425 in the core, 119 with objects, 47 with atomics, 23 with switching. Two tests had to be repaired for that: the loop with the highest fuel never went back, and the waiting calls with atomics did not say that they go on in any order |

## What I did not do

- **No device ran the repaired version.** The Moto and the M2 had 86a8a92a, whose cells are the same; the way into a function is new. The iPad waits. `before.sh` makes the app with the core before, to compare.
- `tools/lower` gives two wrong results that the core before gives too: `SEED=22 COUNT=4000 test/Lower/run.sh random`, seeds 1517693576 and -1620885260. The sharper random modules found them.
- The second `switch` behind the most common cells, see above.
- Cells of 4 bytes, and translating single blocks.
