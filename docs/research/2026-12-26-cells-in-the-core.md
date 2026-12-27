# Cells of 8 bytes in the core

**The new form is in the core on this branch: 31 % less time on a Moto, 27 % less on a PC, and less than half the memory for translated code.** A game's download grows by up to 3 KB: Tiny from 130 to 133, Full from 200 to 202 ([sizes](../sizes.md)). The wish was that the core does not grow; that did not work out.

It puts two trials of 2026-12-26 together: [the cells](2026-12-26-is-our-fast-form-right.md) and the shorter main loop of another session (its report is `2026-12-26-faster-loop.md`).

| | core before | now |
|---|---:|---:|
| Time on a Moto G Play 2024, 22 programs ([measured on the device](2026-12-26-combined-form-on-devices.md), with an earlier state) | 100 | **69** |
| Time on the large core of an M2, the same | 100 | **91** |
| Time on this PC, 25 programs | 100 | **73** |
| Single operations of an ARM64 processor in the main loop, QuickJS | 100 | **58** |
| Memory for the steps of all of QuickJS | 2,275 KB | **1,035 KB** |
| the same for one event | 360 KB | **167 KB** |
| Until QuickJS is there, its file known | 6.6 ms | 5.8 ms |

**One thing to decide:** in a build for a phone, the main loop reads its next step without asking C# whether the place exists. That is worth 10 % of the time on a PC and 5 to 15 % of the operations on ARM64. [What can go wrong](#the-read-without-a-check) is below. Two deleted lines bring the check back.

---

## What an instruction is now

One `long`. [How it works](../how-it-works.md#how-things-are-laid-out) has the layout and an example. The short version: 8 bits for the operation, 12 for the register of the result, 12 for the first operand, 32 for a second register, a constant, an offset, a function or the length of a jump.

The first trial made the old instructions and packed them in a second pass. The compiler writes the cells at once now, so that pass and its 3.6 KB are gone.

## What each part brings

Each part went in alone, and stayed only when it was worth its bytes. Time: `bench/layouts.sh`, x64, `-O3`, against the core of 7e1a0717. Bytes: ARM64, stripping High, zipped, `-O3` / `-Os`.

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

x64, `-O3`, four alignments of the blocks in the main loop, three rounds by turns, the best of each. The core before is 110af101. The mean of each alignment alone is 0.724 to 0.734, so this is no luck of the place.

| ms | core before | now | now, with the check |
|---|---:|---:|---:|
| C loop | 22.4 (1.00) | 16.5 (0.73) | 17.4 (0.77) |
| C fib | 2.04 (1.00) | 1.67 (0.82) | 1.95 (0.96) |
| C sieve | 11 (1.00) | 8.31 (0.75) | 8.56 (0.78) |
| C planets | 4.55 (1.00) | 2.89 (0.64) | 3.24 (0.71) |
| C matrix | 7.52 (1.00) | 4.9 (0.65) | 5.83 (0.77) |
| C checksum | 6.25 (1.00) | 3.57 (0.57) | 4.92 (0.79) |
| C sort | 3.5 (1.00) | 2.49 (0.71) | 2.87 (0.82) |
| C particles | 4.05 (1.00) | 2.96 (0.73) | 3.37 (0.83) |
| QuickJS starts | 12.2 (1.00) | 11.6 (0.95) | 11.8 (0.97) |
| JS fib(20) | 26.2 (1.00) | 19.6 (0.75) | 21.4 (0.82) |
| JS 20,000 objects | 169 (1.00) | 118 (0.70) | 130 (0.77) |
| JS entities | 6.6 (1.00) | 4.71 (0.71) | 5.22 (0.79) |
| JS vectors | 8.4 (1.00) | 5.96 (0.71) | 6.43 (0.77) |
| JS particles | 3.52 (1.00) | 2.58 (0.73) | 2.79 (0.79) |
| JS path | 7.51 (1.00) | 5.71 (0.76) | 6.06 (0.81) |
| JS events | 15.6 (1.00) | 12.2 (0.78) | 12.9 (0.83) |
| JS inventory | 6.67 (1.00) | 5.1 (0.76) | 5.47 (0.82) |
| JS results | 8.11 (1.00) | 5.88 (0.73) | 6.45 (0.80) |
| JS behaviour | 1.57 (1.00) | 1.15 (0.73) | 1.27 (0.81) |
| JS parse | 8.43 (1.00) | 6.75 (0.80) | 7.11 (0.84) |
| JZ fib | 9.37 (1.00) | 7.93 (0.85) | 9.26 (0.99) |
| JZ loop | 154 (1.00) | 99.3 (0.65) | 108 (0.70) |
| JZ objects | 33.4 (1.00) | 22.8 (0.68) | 26.8 (0.80) |
| JZ text | 249 (1.00) | 174 (0.70) | 205 (0.82) |
| JZ event | 13.2 (1.00) | 9.06 (0.69) | 10.8 (0.82) |
| **mean** | **1.00** | **0.728** | 0.812 |

Nothing got slower. "QuickJS starts" is mostly reading and checking the file, which did not change.

**The merge with the newest core cost a third of this at first, and shows how easily that happens.** Stacks in the main loop brought a new comparison at each call. It compared with a field of the store and not with the length of the array. clang then had no register of the processor left for the list of the memory and read it from the stack each time: 0.80 of the time and not 0.73, and 23 % more ARM64 instructions in QuickJS. No test shows such a thing. `count.sh` does, in five minutes, and the same number each time: run it after each change of `Store.Run`.

**On ARM64 less of it arrives**, because clang writes one indirect jump for the whole `switch` there, and on x64 one behind each case. The report from the devices found that this one jump is what holds Apple's large cores back, and tried a second `switch` behind the 8 most common cells: 18 % and not 9 % less time on the M2, 35 and not 31 % on the Moto, for 0.7 KB. That is not in here. In C# it would be 8 copies of a list with 256 lines.

ARM64 instructions of the main loop (`count.sh`, `-O3`):

| | core before | now | now, with the check |
|---|---:|---:|---:|
| C loop 6000 | 1,014,519 (1.00) | 468,329 (0.46) | 543,355 (0.54) |
| C fib 14 | 328,967 (1.00) | 250,792 (0.76) | 266,543 (0.81) |
| C sort 150 | 1,158,659 (1.00) | 655,780 (0.57) | 709,558 (0.61) |
| C planets 50 | 1,572,356 (1.00) | 730,756 (0.46) | 805,046 (0.51) |
| QuickJS small-script | 49,405,293 (1.00) | 28,586,272 (0.58) | 31,189,164 (0.63) |
| Lua small-script | 39,763,261 (1.00) | 23,343,981 (0.59) | 25,529,474 (0.64) |
| Event offer | 3,240,204 (1.00) | 1,968,986 (0.61) | 2,150,706 (0.66) |
| Event hunt | 16,035,498 (1.00) | 9,622,811 (0.60) | 10,543,658 (0.66) |

## Memory and starts

| KB for all functions | before | now |
|---|---:|---:|
| QuickJS | 2,275 | **1,035** |
| Lua | 993 | **464** |
| `offer` / `daily` / `wheel` | 360 / 395 / 360 | **167 / 183 / 167** |
| `questions` / `hunt` | 398 / 421 | **185 / 196** |

The stack of each store is 32 KB longer, 64 with vectors.

| ms, x64, the best of 15 rounds, on f3b99c23 | before | now |
|---|---:|---:|
| QuickJS, file known | 6.60 | 5.80 |
| of it translating | 1.09 | 1.30 |
| and its first script | 10.73 | 11.78 |
| of it translating | 4.15 | 4.70 |
| the event `hunt`, file known | 3.38 | 3.31 |
| all functions of QuickJS translated | 9.18 | 10.23 |

Translating takes 9 to 35 % longer, and a script that runs only once does not bring that back on this PC. The rest of that millisecond in "and its first script" is noise of this machine as much as anything: single rounds differ by more.

## Size

The core alone, without the package, by `bench/size.sh`, ARM64, stripping High if nothing else is said, zipped, in bytes. *Everything* is without a define. *Before* is 110af101:

| | `-O3` before | now | `-Os` before | now |
|---|---:|---:|---:|---:|
| the smallest core | 56,278 | 58,334 (+2,056) | 52,071 | 53,791 (+1,720) |
| with the validator | 63,335 | 65,619 (+2,284) | 58,179 | 60,116 (+1,937) |
| everything | 185,435 | 188,061 (+2,626) | 166,288 | 167,990 (+1,702) |
| the smallest core, stripping Minimal | 62,215 | 65,859 (+3,644) | 55,723 | 58,523 (+2,800) |
| with the validator, stripping Minimal | 70,361 | 73,633 (+3,272) | 62,285 | 66,326 (+4,041) |
| everything, stripping Minimal | 196,275 | 199,719 (+3,444) | 178,875 | 181,506 (+2,631) |

`test/grows.sh` looks at the DLL, which grew by 5.6 to 6.1 KB: most of it is C# code of the compiler, for the steps that it joins. The main loop got smaller.

The machine code hardly grew: from 0.9 KB less to 2.2 KB more before it is zipped, by build. `Store.Run` went from 14.2 to 7.7 KB at `-O3`, and the compiler took that place. The rest is names in the metadata, 0.5 to 1.1 KB zipped, and code that repeats itself less and so packs worse.

## The read without a check

`Cell.At` asks il2cpp to leave out two checks: that the code is not null, and that the place is inside of it.

- **Why it matters.** With the check, each step has two ways to go on. Without it the way to the next step is one block, and for x64 clang copies that block behind each case. That is what wasm3 gets from C and what we thought C# cannot say. `bench/layouts.sh` says 0.81 with the check and 0.73 without. On ARM64 the block is not copied, and the three saved instructions are the whole gain: 0.58 of the core before in QuickJS, and 0.63 with the check.
- **Why the place is right.** Only our compiler writes it. Each function ends with a cell that goes somewhere else, and each jump comes from the place of a cell that is there. The file of a module has no word in it.
- **How we would notice a mistake.** .NET and Mono keep the check with the same source, so each test there looks for it: 64,201 official tests of 3.0 and 52,853 of 2.0, 20,000 random modules, damaged modules with and without the validator, and 14 languages. None of them reached outside.
- **If it is wrong all the same.** The loop would take numbers behind the code for steps. Registers, memory, globals and tables keep their checks, so such a step writes nowhere outside. It can read a place that the process does not have, and then the game ends.

The core has a list of the places without a check (`tools/checks.py`, `bench/unchecked.py`), and this one is on it. So is `Memory.In`, whose place is cut to the size of a piece.

## What a reviewer should know

- **Steps are counted differently.** A loop costs nothing by itself, joined operations cost one, a constant of 64 bits costs two. `Limits.Fuel` means about the same work as before.
- **"Out of fuel" in a loop names the first instruction in it**, and no longer the `loop`.
- **A run may stop once more** behind a rare operation that took all its steps, such as a large `memory.fill`.
- **A function with a loop takes 8 registers more**, and clears those that it has no constant for. At first it did not, and a collector kept objects that nobody held; a test of the newest core found that.
- **A function without code, or one that meets old registers, starts in `Store.Begin`** and then goes on as after a call. A function without code says that it needs 2^30 registers, so one comparison finds both.
- **A deep call ends a little earlier** when the function has a loop, because of those 8 registers.
- **A function with more than about 4,080 registers takes a slower way.** None of the modules here has one. `test/Random` makes them now.
- **`Limits.Registers` is the only length of the stack.** The array is 4,096 longer. A new comparison with the length of the array would let a function use 4,096 too many; the merges had six of those.

## The fault that got through

**The version that the Moto and the M2 ran (f204e607) had a fault in the compiler, and it is repaired.** After `x = 5`, a jump on `x == y` took the 5 into itself and removed the instruction that had written it, although that one had written a variable. `x` kept its old value. The programs on the devices gave the right results all the same.

The official tests, 14 languages and thousands of random modules passed. One of the 500 modules that `test/Lower` translates showed it, a test that came with the newest core. The random modules had missed it because they hardly ever read a variable right after they wrote it, and programs do that all the time. `test/Random/make.js` writes conditions, sums and places in arrays as compilers do now, and finds the fault by itself. After the repair 3.7 million calls of 225,000 modules agree with V8.

Whoever joins steps next: an instruction may only be taken back when its result is an operand that nobody else can read. The compiler does it in four places: `Condition` with `WithConstant`, `Sum`, `Binary` for `AddShifted`, and `Jump` for `AddBr`.

## Tests

| | |
|---|---|
| `test/check.sh` | all 66 lines `ok`. `test/grows.txt` has the new size of the DLL |
| `test/il2cpp.sh` | x64, all 12 parts; ARM64 in qemu, `spec` and `random`; `CHECKS=off`, as WebGL is built, `spec`, `random` and `safety` |
| `test/mono.sh` | all right |
| `test/Faults/plant.py` | 403 faults in the core, 118 with objects, 47 with atomics, 23 with switching. Eleven got through at first because of the cells. They had eight gaps in the tests behind them, which are closed; two were no faults, and one only lost speed. Three get through in the core before too: "a deep call above a paused one", "the objects of a paused call are gone when another one took its place", "the list of paused calls mixes up the last one" |
| `unity/check.sh`, `unity/Trial/check.sh` | both right, with 22 parts in the app, `ready-code` among them, which was wrong in the report from the devices |

## What I did not do

- **No device ran the repaired version.** The Moto and the M2 had f204e607, whose cells are the same; the way into a function is new. The iPad waits. `before.sh` makes the app with the core before, to compare.
- `tools/lower` gives two wrong results that the core before gives too: `SEED=22 COUNT=4000 test/Lower/run.sh random`, seeds 1517693576 and -1620885260. The sharper random modules found them.
- The second `switch` behind the most common cells, see above.
- Cells of 4 bytes, and translating single blocks.
