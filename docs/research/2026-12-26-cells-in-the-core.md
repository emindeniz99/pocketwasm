# Cells of 8 bytes in the core

**The new form is in the core on this branch: 31 % less time on a Moto, 27 % less on a PC, and less than half the memory for translated code.** It adds 1 to 3 KB to a download of 50 to 180. The wish was that the core does not grow; that did not work out.

It puts two trials of 2026-12-26 together: [the cells](2026-12-26-is-our-fast-form-right.md) and the shorter main loop of another session (its report is `2026-12-26-faster-loop.md`).

| | core before | now |
|---|---:|---:|
| Time on a Moto G Play 2024, 22 programs ([measured on the device](2026-12-26-combined-form-on-devices.md)) | 100 | **69** |
| Time on the large core of an M2, the same | 100 | **91** |
| Time on this PC, 25 programs | 100 | **73** |
| Single operations of an ARM64 processor in the main loop, QuickJS | 100 | **58** |
| Memory for the steps of all of QuickJS | 2,275 KB | **1,035 KB** |
| the same for one event | 360 KB | **167 KB** |
| Until QuickJS is there, its file known | 6.6 ms | 5.8 ms |

**One thing to decide:** in a build for a phone, the main loop reads its next step without asking C# whether the place exists. That is worth 12 % of the time on a PC and 12 % of the operations on ARM64. [What can go wrong](#the-read-without-a-check) is below. Two deleted lines bring the check back.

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

x64, `-O3`, four alignments of the blocks in the main loop, three rounds by turns, the best of each. The mean of each alignment alone is 0.727 to 0.739, so this is no luck of the place.

| ms | core before | now | now, with the check |
|---|---:|---:|---:|
| C loop | 20.7 (1.00) | 16.3 (0.79) | 17.6 (0.85) |
| C fib | 1.93 (1.00) | 1.37 (0.71) | 1.74 (0.90) |
| C sieve | 11.3 (1.00) | 8.19 (0.73) | 8.25 (0.73) |
| C planets | 4.4 (1.00) | 2.81 (0.64) | 3.32 (0.76) |
| C matrix | 6.96 (1.00) | 4.94 (0.71) | 5.64 (0.81) |
| C checksum | 5.77 (1.00) | 3.6 (0.62) | 5.05 (0.88) |
| C sort | 3.3 (1.00) | 2.46 (0.75) | 2.82 (0.85) |
| C particles | 3.9 (1.00) | 2.98 (0.76) | 3.37 (0.86) |
| QuickJS starts | 12.2 (1.00) | 11.5 (0.95) | 11.7 (0.96) |
| JS fib(20) | 25.1 (1.00) | 19.5 (0.78) | 20.8 (0.83) |
| JS 20,000 objects | 159 (1.00) | 113 (0.71) | 125 (0.79) |
| JS entities | 6.25 (1.00) | 4.51 (0.72) | 5.06 (0.81) |
| JS vectors | 8.02 (1.00) | 5.67 (0.71) | 6.34 (0.79) |
| JS particles | 3.37 (1.00) | 2.54 (0.75) | 2.73 (0.81) |
| JS path | 7.19 (1.00) | 5.51 (0.77) | 5.98 (0.83) |
| JS events | 15.1 (1.00) | 11.6 (0.77) | 12.8 (0.84) |
| JS inventory | 6.39 (1.00) | 4.85 (0.76) | 5.42 (0.85) |
| JS results | 7.88 (1.00) | 5.69 (0.72) | 6.37 (0.81) |
| JS behaviour | 1.49 (1.00) | 1.12 (0.75) | 1.22 (0.82) |
| JS parse | 8.13 (1.00) | 6.54 (0.80) | 7.04 (0.87) |
| JZ fib | 8.65 (1.00) | 7.37 (0.85) | 8.72 (1.01) |
| JZ loop | 160 (1.00) | 97.9 (0.61) | 111 (0.69) |
| JZ objects | 31.8 (1.00) | 20.8 (0.65) | 27.2 (0.85) |
| JZ text | 237 (1.00) | 170 (0.72) | 202 (0.85) |
| JZ event | 12.3 (1.00) | 8.68 (0.71) | 10.7 (0.87) |
| **mean** | **1.00** | **0.734** | 0.835 |

Nothing got slower. "QuickJS starts" is mostly reading and checking the file, which did not change.

**On ARM64 less of it arrives**, because clang writes one indirect jump for the whole `switch` there, and on x64 one behind each case. The report from the devices found that this one jump is what holds Apple's large cores back, and tried a second `switch` behind the 8 most common cells: 18 % and not 9 % less time on the M2, 35 and not 31 % on the Moto, for 0.7 KB. That is not in here. In C# it would be 8 copies of a list with 256 lines.

ARM64 instructions of the main loop (`count.sh`, `-O3`):

| | core before | now | now, with the check |
|---|---:|---:|---:|
| C loop 6000 | 987,507 (1.00) | 489,354 (0.50) | 579,390 (0.59) |
| C fib 14 | 320,061 (1.00) | 212,841 (0.67) | 235,062 (0.73) |
| C sort 150 | 1,128,451 (1.00) | 657,844 (0.58) | 744,277 (0.66) |
| C planets 50 | 1,534,632 (1.00) | 738,905 (0.48) | 865,305 (0.56) |
| QuickJS small-script | 48,201,463 (1.00) | 27,924,581 (0.58) | 31,892,885 (0.66) |
| Lua small-script | 38,797,891 (1.00) | 22,781,876 (0.59) | 26,136,885 (0.67) |
| Event offer | 3,155,339 (1.00) | 1,955,761 (0.62) | 2,194,384 (0.70) |
| Event hunt | 15,614,591 (1.00) | 9,538,353 (0.61) | 10,758,094 (0.69) |

## Memory and starts

| KB for all functions | before | now |
|---|---:|---:|
| QuickJS | 2,275 | **1,035** |
| Lua | 993 | **464** |
| `offer` / `daily` / `wheel` | 360 / 395 / 360 | **167 / 183 / 167** |
| `questions` / `hunt` | 398 / 421 | **185 / 196** |

The stack of each store is 32 KB longer, 64 with vectors.

| ms, x64, the best of 15 rounds | before | now |
|---|---:|---:|
| QuickJS, file known | 6.60 | 5.80 |
| of it translating | 1.09 | 1.30 |
| and its first script | 10.73 | 11.78 |
| of it translating | 4.15 | 4.70 |
| the event `hunt`, file known | 3.38 | 3.31 |
| all functions of QuickJS translated | 9.18 | 10.23 |

Translating takes 9 to 35 % longer, and a script that runs only once does not bring that back on this PC. The rest of that millisecond in "and its first script" is noise of this machine as much as anything: single rounds differ by more.

## Size

`bench/size.sh`, ARM64, stripping High if nothing else is said, zipped, in bytes. *Everything* is without a define. *Before* is f3b99c23:

| | `-O3` before | now | `-Os` before | now |
|---|---:|---:|---:|---:|
| the smallest core | 56,636 | 58,061 (+1,425) | 50,016 | 51,859 (+1,843) |
| with the validator | 62,393 | 65,148 (+2,755) | 56,670 | 59,192 (+2,522) |
| everything | 180,805 | 183,132 (+2,327) | 162,352 | 163,400 (+1,048) |
| the smallest core, stripping Minimal | 61,341 | 64,785 (+3,444) | 54,685 | 58,060 (+3,375) |
| with the validator, stripping Minimal | 69,284 | 73,029 (+3,745) | 62,026 | 65,119 (+3,093) |
| everything, stripping Minimal | 190,644 | 192,649 (+2,005) | 174,229 | 175,334 (+1,105) |

`test/grows.sh` looks at the DLL, which grew by 4.1 to 4.6 KB: the compiler has 3.2 KB more of C# code, for the steps that it joins, and the main loop 0.4 KB less.

The machine code grew by 0.7 KB in the smallest core and 2.2 in the largest, before it is zipped. `Store.Run` went from 14.0 to 8.1 KB at `-O3`, and the compiler took that place. The rest is names in the metadata, 0.4 to 0.6 KB, and code that repeats itself less and so packs worse.

## The read without a check

`Cell.At` asks il2cpp to leave out two checks: that the code is not null, and that the place is inside of it.

- **Why it matters.** With the check, each step has two ways to go on. Without it the way to the next step is one block, and for x64 clang copies that block behind each case. That is what wasm3 gets from C and what we thought C# cannot say. `bench/layouts.sh` says 0.835 with the check and 0.734 without. On ARM64 the block is not copied, and the three saved instructions are the whole gain: 0.58 of the core before, and 0.66 with the check.
- **Why the place is right.** Only our compiler writes it. Each function ends with a cell that goes somewhere else, and each jump comes from the place of a cell that is there. The file of a module has no word in it.
- **How we would notice a mistake.** .NET and Mono keep the check with the same source, so each test there looks for it: 64,201 official tests of 3.0 and 52,853 of 2.0, 20,000 random modules, damaged modules with and without the validator, and 14 languages. None of them reached outside.
- **If it is wrong all the same.** The loop would take numbers behind the code for steps. Registers, memory, globals and tables keep their checks, so such a step writes nowhere outside. It can read a place that the process does not have, and then the game ends.

The core has a list of the places without a check (`tools/checks.py`, `bench/unchecked.py`), and this one is on it. So is `Memory.In`, whose place is cut to the size of a piece.

## What a reviewer should know

- **Steps are counted differently.** A loop costs nothing by itself, joined operations cost one, a constant of 64 bits costs two. `Limits.Fuel` means about the same work as before.
- **"Out of fuel" in a loop names the first instruction in it**, and no longer the `loop`.
- **A run may stop once more** behind a rare operation that took all its steps, such as a large `memory.fill`.
- **A function with a loop takes 8 registers more.** One that calls itself very deep finds the end of the stack a little earlier.
- **A function with more than about 4,080 registers takes a slower way.** None of the modules here has one. `test/Random` makes them now.
- **`Limits.Registers` is the only length of the stack.** The array is 4,096 longer. A new comparison with the length of the array would let a function use 4,096 too many; the merges had three of those.

## Tests

| | |
|---|---|
| `test/check.sh` | all lines `ok`. Two bounds changed: the size of the DLL (`test/grows.txt`) and the steps of a turn between stacks, 112 and not 105 |
| `test/il2cpp.sh` | x64, all 12 parts; ARM64 in qemu, `spec` and `random`; `CHECKS=off`, as WebGL is built, `spec`, `random` and `safety` |
| `test/mono.sh` | all right |
| `test/Faults/plant.py` | 358 faults in the core, 104 with objects, and those with atomics. Seven of the new ones got through at first. Four were gaps in the tests and are closed, two were no faults, one only lost speed. One old fault gets through, in the core before too: "a deep call that can pause above a paused one" |
| `unity/check.sh`, `unity/Trial/check.sh` | 147 good, 0 bad; 22 parts right, `ready-code` among them, which was wrong in the report from the devices |

## What I did not do

- No device ran the version after the merge with the newest core. The Moto and the M2 had f204e607, whose main loop is the same but for the place that a trap names. The iPad waits. `before.sh` makes the app with the core before, to compare.
- The second `switch` behind the most common cells, see above.
- Cells of 4 bytes, and translating single blocks.
