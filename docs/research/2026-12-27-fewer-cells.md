# Fewer cells: what the register code still does in two that fits into one

**24 new cells take the place of pairs. Scripts run 11.5 % fewer cells, events 11.9 %, the programs in C 5.9 %.** On ARM64 with `-Os` that is 3 % fewer instructions in scripts and 8 to 9 % in events. On x64 the 25 programs take 0.93 of the time. The price is 2.4 KB of machine code, 1.6 KB in the download.

| | before | after |
|---|---:|---:|
| Cells that run: C / events / scripts | 100 | **94.1 / 88.1 / 88.5** |
| ARM64 `-Os`, instructions: QuickJS, Lua / two events | 100 | **97, 97 / 91, 92** |
| ARM64 `-Os`, jumps that are taken: the same | 100 | **98, 99 / 84, 86** |
| ARM64 `-O3`, instructions: the same | 100 | **96, 96 / 92, 93** |
| ARM64 `-O3`, jumps that are taken: the same | 100 | **98, 97 / 92, 93** |
| Time on x64, IL2CPP, `-O3` / `-Os`, mean of 25 programs | 100 | **93 / 94** |
| Time in .NET 10 / Mono, the editor, the same programs | 100 | **95 / 93** |
| Bytes on ARM64 `-Os`, stripping High: machine code / zipped | 85,392 / 63,709 | +2,384 / +1,632 |

**On devices,** measured afterwards: scripts in QuickJS take 0.91 of the time on a Moto G, 0.88 on an iPad with an M5 and 0.86 on an M2 Pro, programs in C 0.99, 0.95 and 0.89, events 0.99, 0.99 and 0.96. [The last round](2026-12-27-the-last-round.md) has all numbers, also with the second `switch` on top.

**What gets slower:** the program `loop` in C takes 4 % more instructions and 38 % more taken jumps on ARM64 with `-O3`, though it runs none of the new cells. `fib` takes 2 % and 8 % more. Clang lays the whole loop out anew when a case is added. On x64 `fib` takes 3 % longer, and JZ's `fib` 4 to 5 %.

---

## How it was counted

[record.sh](2026-12-27-fewer-cells/record.sh) puts a counter at each cell of a copy of the core and runs the 8 programs in C, the 11 scripts and the 5 events of `bench/programs/Work.cs`. The scripts there read its files:

- `look.py`: which cells run, which pairs and threes stand behind each other in a block, and whether the second one alone reads what the first one made.
- `why.py` and `fed.py`: what constants, global variables, copies and addresses are for.
- `changes.py`: what each change would save. `checks.py`: loads from a register that was checked before.
- `against.py`: two states of the core against each other.

A percentage is the mean over the programs of a group. The three groups count the same whatever a program weighs, so the QuickJS script with 66 million cells is one of eleven.

## What there was to save

In percent of all cells. **Built** is what this branch has. The bytes of what is not built are an estimate from the new cells: 40 for a sum, 75 for a jump, 105 for a load.

| Change | C | events | scripts | machine code | what gets harder to read |
|---|---:|---:|---:|---:|---|
| **Built: a jump holds its question**: 64 bits, `and` of two registers or with a constant, `eqz` behind `eqz` | 0 | 4.8 | 4.5 | 1,040 with the next line | `Condition` looks at up to three cells, and has to know that they are whole ones |
| **Built: a global that never changes is a constant** | 0 | 1.3 | 0 | | a restored state throws code away when it brings another number |
| **Built: the frame of a call**: the call copies its last argument; the stack pointer moves together with a register; it moves back and the function returns | 0 | 2.8 | 3.8 | 612 | one more place that a jump must not land behind (`movedAt`) |
| **Built: a load holds its address**: register + constant, register + shifted register, table of words | 5.9 | 3.0 | 3.2 | 732 | seven more loads in `Store.Run` |
| Constants of 64 bits in `shr_u`, `and`, `shl`, and `i32.eq` | 0 | 4.1 | 0.5 | 160 | little |
| Constants that each call uses, put into registers when it starts | -0.5 | 7.8 | 3.2 | 0 | little. **Costs what it saves:** each call then copies 10.5 and 8.5 constants for 100 cells |
| Two global variables in one cell | 0 | 2.4 | 0 | 40 | little |
| A jump holds a global / a load / a comparison of floats / `or` | 1.5 | 2.5 | 0.5 | 600 | eight more cases of the same kind |
| A store holds its address | 2.1 | 0.6 | 0 | 300 | four more stores |
| Copies whose result nobody reads | 0 | 0.1 | 0 | | |
| The old value of a variable, kept for an operand that is read before it changes | 0 | 0 | 0 | | |

**The answers to the single questions:**

- **Copies into a register that is overwritten:** there are none that count. The compiler gives an operand no instruction until something needs it.
- **A comparison that goes only into a jump:** this was the largest one, because only comparisons of 32 bits were joined. Engines that keep a value in 64 bits ask with 64.
- **`local.tee` chains:** some 2 % of the cells of scripts copy a variable that was just loaded, mostly into the place of an argument. The call takes the last one along now.
- **Constants in a loop:** 1.6 % in scripts, 1.2 % in C. They have registers of their own already, up to 8. What is left are constants for variables and arguments, and those behind the eighth.
- **The bounds of two loads beside each other:** 3.5 % of the cells in scripts, 3 % in C and 0.7 % in events are accesses from a register that was checked in the same block. No cell goes with it, only about 3 of the 25 instructions of the later one. The first check would have to cover the largest offset, and a trap would then come before the loads that the standard still wants done. Not built.

## Constants outside of loops do not pay

A call that copies a constant saves one cell each time the function comes past it. `against.py` counts both: with registers for all constants events run 7.9 % fewer cells than without, and copy 10.5 more numbers for each 100 cells. `planets` got 4 % slower, because constants from in front of the loop took the places of those in it. With only those that stand in no block it was 0.9 % against 0.9 %.

A global that never changes is another thing. JZ writes its masks and tags so, and each use was a cell. As a constant it goes into a comparison, a mask or an offset like any other.

## A joined load needs a body of its own

The first version jumped from the new loads into the old ones. That is 30 lines less, and on ARM64 with `-Os` it gave back every taken jump that the other two changes had saved in scripts: 98 % before it, 101 % with it.

With a body for each it is 98 %. The way for a number that lies in two words left the cases at the same time and stands once behind them. Before, clang jumped twice in the ordinary way of each load.

| QuickJS and `hunt`, taken jumps, before = 100 | jumps into the old loads | bodies of their own | and the rare way outside |
|---|---:|---:|---:|
| `-Os` | 101, 89 | 98, 89 | **98, 86** |
| `-O3` | 111, 106 | 93, 90 | **98, 93** |
| Time on x64, `-O3` / `-Os` | 95 / 95 | 93 / 95 | **93 / 94** |

The last two columns are within what clang's layout moves by itself. The last one is built because its source is shorter and it is the smallest.

**One more try is worth a device:** when all jumps read their length at one place, taken jumps fall to 84 % (QuickJS) and 76 % (`hunt`) with `-Os`, and rise to 108 % and 107 % with `-O3`. On x64 it is 3 % slower than what is built. So it is not in the core.

## What the review of my own change found

- **The place before the last cell can be a number.** A constant of 64 bits takes two cells, and the second one can look like any operation. A module could have chosen it so that a jump asks the wrong registers. `Compiler.row` now counts how many cells before the last one are whole.
- **The call stood where the copy had stood**, and the next copy went into the call. An event found it at once.
- **A state from another host** can bring another number for an imported global that never changes. Code has that number now, so `Instance.Restore` lets the code of the store go when one differs.
- **That repair broke something else, and a second look the same evening found it.** It let the code of all functions go, also that of `resume` and `suspend`, which `Stacks` writes by hand. After such a restore every module of the store that uses stacks trapped. `Store.Remake` leaves the two alone now, `test/Stacks` tries it, and a planted fault takes the repair away.
- **A Lua engine with a full store stays unusable.** `test/AttackGuests2` fills 128 MB, and the next `return 1 + 1` finds no memory. It was there before and showed itself because the code is smaller now: the old core does the same when the limit is 16 KB higher. It is in `known.txt`.

**Steps:** a step is still one cell, so a limit of the same number of steps lets a script run about an eighth further.

## Tests

- `test/Spec/own/fused.wast`: each new cell in both directions, with a jump between the two halves, with numbers that look like cells, with addresses that begin again at 0. The core before gives the same answers.
- `test/Faults/faults.txt`: 37 planted faults for the new joins.
- Four numbers in tests moved because a run has fewer cells: the rounds of `test/Stacks` for a million steps, the bound for the fuel of compiled code against cells (the sieve now takes 2.07 times as much), and the sizes of `test/grows.txt`.

**What ran:** `test/check.sh` on the core before and after the merge of the newest one. Before that merge also `test/il2cpp.sh` whole on x64, its official tests and random modules on ARM64, both and `safety` without the checks of arrays, `unity/check.sh`, `unity/Trial/check.sh` and the whole list of planted faults. Of these 6 got through the first time. Five are noticed now, four with more tests and one with its line put right.

**Two things that were there before:**

- The planted fault "a new file over the one that the game takes" (`Loader.cs`) is noticed by no test, on the core before either. That is open.
- `test/mono.sh` ended with 1: "a store that ran last on this thread stays in memory", on the core before too. Since the core of the same evening it is right.

The tables of `docs/sizes.md` still show the core before: `tools/sizes.py` measures them again.

## States of the version before

[states.sh](2026-12-27-fewer-cells/states.sh) saves with one core and restores with the other, with a module whose constant globals stand in a loop, a comparison, a mask and a sum, one of them given by the game. **A state from a core without fewer cells is read rightly, and the other way round.** It does not matter whether the game now gives another number, or whether functions ran before: 16 of 16 ways give the same result, and the numbers of the state count, as before. A state holds no place in the code, so the cells may be others. One that begins with `WCS2` is refused, as `test/Versions` says.

## After the devices

- **No pair has to go back.** [On phones](2026-12-27-the-last-round.md) fewer cells alone are 13 to 14 % slower in one program, `loop`, and faster in the mean of each group. That program runs none of the new cells: clang lays the loop out anew. Leaving pairs out would be a guess at that layout. The second `switch`, which every phone has, turns it round: 0.72 and 0.87 of the time before.
- **ARM64, with the loop for phones:** the official tests, the random modules and all of `test/Safety` are right under qemu, built with `-Os`; `callbacks` has 369 tests, 0 wrong. That part had not ended after 80 minutes and looked as if it hung. It was one loop: 20 times 5 million steps of exceptions that cross C#, four minutes each under qemu. With `SLOWER` it goes once.
- **Planted faults on the joined core:** 38 for the new cells and 49 in the loop for phones, all noticed.

## What I would do next

1. Constants of 64 bits in `shr_u`, `and`, `shl` and `i32.eq`: 4 % of the cells of events for some 160 bytes. Events gained 1 to 6 % on the devices from 11.9 % fewer cells, so expect 1 %. Not worth it now.
2. Nothing more of this kind for scripts. The largest pair that is left saves 1.8 %.
