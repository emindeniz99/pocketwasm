# Is our fast form right?

**The idea is right. The form is twice as large as it has to be.** Tried on 2026-12-26 in a copy.

**Update, the same evening:** the better form is in the core now, together with the best parts of another trial: [the report](2026-12-26-cells-in-the-core.md). On the Moto it takes 31 % less time, on this PC 27 %. This page is about the first trial.

Before the engine runs a downloaded module, it rewrites it into steps of its own. All fast engines of this kind do that. Ours writes 16 bytes for each step, and 8 are enough. The small step has a second gain: the engine no longer has to check at each step whether it stays inside its own notes, because the numbers in it cannot get so large.

| | today | the better form |
|---|---:|---:|
| Memory for the steps, QuickJS with one small script | 0.9 MB | **0.45 MB** |
| the same for all of QuickJS | 2.2 MB | **1.1 MB** |
| the same for one event | 0.27 MB | **0.13 MB** |
| Work for a phone's processor while a script runs, in single operations | 100 | **70** |
| Time on a PC, 25 programs | 100 | **94** |
| Time to rewrite a module, once at each start | 100 | 113 to 130 |
| Download of the game | | 3 to 4 KB more |

**Is it faster on a phone?** [Yes](2026-12-26-cells-on-a-phone.md): this trial takes 19 % less time on the Moto, and 3 % less on the large core of an M2.

**And the file on the disk?** Your question was fair: the first reports looked at a PC only. What a file with ready steps saves at each start, at most:

| Start | here on the PC, today's form / better form | a phone like the Moto, 5 times slower | a phone 10 times slower |
|---|---:|---:|---:|
| QuickJS | 0.5 / 1.1 ms | 3 / 6 ms | 5 / 11 ms |
| QuickJS and its first script | 2.4 / 4.4 ms | 12 / 22 ms | 24 / 44 ms |
| an event, three days of it | 0.6 / 1.1 ms | 3 / 6 ms | 6 / 11 ms |

The phone columns are only multiplied. So the file helps more on slow phones than the first reports said, and it is still at most three pictures of a game at 60 a second, once at each start. What the core has already saves more: not checking a file twice saves 9 ms here for QuickJS, by the same multiplication 45 on the Moto.

**What I would do:**

1. Measure the better form on the Moto. When scripts run at least a tenth faster there, take it into the core. When they do not, it still halves this memory, and that alone may be worth 4 KB.
2. Leave the file for now. Build it only when the Moto says that it saves more than 20 ms of a start. By the table it is just at that line for QuickJS with a script and far below it for an event, so the measurement decides.
3. Leave the idea of running modules without rewriting them. In C# it would be slow and nearly a second engine.

---

## 1. What others do

Read on 2026-12-26 in their sources, papers and blog posts. "Fits us" means: safe C# that IL2CPP compiles, where one method with one `switch` runs everything.

| Engine | Its form | Size, against the file | Fits us? |
|---|---|---|---|
| [wasm3](https://github.com/wasm3/wasm3/blob/main/docs/Interpreter.md) | each instruction begins with the address of a small C function, which ends by calling the next one. Operands in slots, one whole number and one float in registers of the processor | 2 to 4 times ([Titzer](https://arxiv.org/abs/2205.01183), Figure 9) | **The slots: we have them.** The calls do not: neither C# nor IL2CPP promises that a last call becomes a jump. [Tried here](2026-12-26-unsafe-trial.md): a debug build dies |
| [WAMR's fast interpreter](https://www.intel.com/content/www/us/en/developer/articles/technical/webassembly-interpreter-design-wasm-micro-runtime.html) | stack code becomes slot code when the file is read, as here. Constants lie in a part of the frame | up to 4 times | The slots: we have them. Constants in the frame have to be copied at each call; wasmi's author names that as a cost of wasm3. Ours cost an instruction only where they are used |
| [wasmi 0.32 to 1.0](https://wasmi-labs.github.io/blog/posts/wasmi-v0.32/) | registers, a loop and a `match`, translated at the first call. **The nearest relative of our core.** Since 0.30 an instruction takes 8 bytes and no longer 16; [its author](https://github.com/wasmi-labs/wasmi/blob/main/CHANGELOG.md) tried 4 as well and calls 8 "the sweetspot" | not published | **Yes: this step we had not made.** It is the trial below |
| [wasmi 2.0](https://wasmi-labs.github.io/blog/posts/wasmi-v2.0/), September 2026 | the last result stays in a register of the processor; each instruction jumps to the next | the form with function addresses needs "significantly" more than the one with numbers, and is 10 to 15 % faster | No for the jumps. The register for the last result needs up to three forms of each operation. That is bytes in each game's download, and x64 has no register left in our loop |
| [Pulley](https://github.com/bytecodealliance/rfcs/blob/main/accepted/pulley.md) of Wasmtime | instructions of 1 to some bytes, 32 registers, made by the whole optimizing compiler | not published | The compiler: no, it is larger than our core. "Simple to decode, no clever packing" and "each operation knows its operands without a second question": yes, taken over |
| [LLInt](https://webkit.org/blog/9329/a-new-bytecode-format-for-javascriptcore/) of JavaScriptCore | each instruction narrow (1 byte a number) or wide (4 bytes), with a mark in front of wide ones | about 1 time for WebAssembly (Titzer). The narrow form halved the memory of its JavaScript code | Two forms of each operation double the `switch`. **Taken over: the reason.** JavaScriptCore gave up speed of single instructions for memory and for a cache on disk, and won |
| [IPInt](https://github.com/WebKit/WebKit/blob/main/Source/JavaScriptCore/llint/InPlaceInterpreter.asm) of JavaScriptCore, [Wizard](https://arxiv.org/abs/2205.01183) | run the file as it is, with a small table for jumps. In hand-written machine code | 0.3 times for the table | Not in C#: see part 4 |
| [DrumBrake](https://github.com/v8/v8/tree/main/src/wasm/interpreter) of V8 | as wasm3: addresses, slots, one number and one float in registers, joined instructions. A compact form with slots of 16 bits is in the source, and [switched off for good](https://github.com/v8/v8/blob/main/src/flags/flag-definitions.h) | not published | As wasm3 |

Three conclusions:

1. **Slots and translation at the first call are right.** Every fast interpreter without its own machine code arrived there. Titzer's in-place interpreter comes near them only with hand-written machine code: without a jump table of its own the older one of WAMR takes more than twice the time.
2. **What makes wasm3 and wasmi 2.0 faster than us is the way from one instruction to the next,** and C# cannot say it. I was half wrong there: when the `switch` is one block without a check, clang writes the jump behind each case for x64, though not for ARM64. [More](2026-12-26-cells-in-the-core.md#the-check-of-the-next-cell).
3. **Our instruction was the largest of its kind.** wasmi went from 16 to 8 bytes, JavaScriptCore halved its own.

## 2. What our instructions are

`form.sh` counts this on .NET in a copy of the core. An operation is one of WebAssembly's that does something; `block`, `loop`, `else` and `end` are left out.

| What ran | instructions for one operation | constants, % | copies, % | `loop`, % | `br`, % | registers read or written for one | reads and writes of memory for one |
|---|---:|---:|---:|---:|---:|---:|---:|
| C, eight loops | 0.45 to 0.56 | 0 to 16 | 0 to 18 | 2 to 17 | 0 to 2 | 1.45 to 2.32 | 0 to 0.28 |
| QuickJS starts | 0.53 | 6.6 | 11.5 | 4.2 | 3.3 | 1.72 | 0.19 |
| QuickJS, 20,000 objects | 0.56 | 7.9 | 12.6 | 2.4 | 2.5 | 1.73 | 0.23 |
| its hottest function, the main loop of QuickJS, 28 % | 0.57 | 11.0 | 11.5 | 3.7 | 4.2 | 1.68 | 0.22 |
| Lua, 20,000 objects | 0.54 | 8.3 | 9.8 | 2.4 | 2.7 | 1.76 | 0.25 |
| its hottest function, the main loop of Lua, 28 % | 0.49 | 5.6 | 10.4 | 2.4 | 4.3 | 1.78 | 0.25 |
| five events | 0.66 to 0.69 | 9.6 to 10.0 | 8.1 to 10.0 | 1.8 to 2.0 | 2.6 to 3.5 | 1.66 to 1.70 | 0.05 to 0.06 |

- **One of ours does the work of 1.5 to 2.2 of theirs.** That is good: [Intel's article on WAMR](https://www.intel.com/content/www/us/en/developer/articles/technical/webassembly-interpreter-design-wasm-micro-runtime.html) quotes a study in which registers save 47 % of the instructions of a stack. We save 31 to 55 %.
- **An instruction has four whole numbers and uses 3.3 to 3.5 of them.** The waste is not in unused numbers. It is in numbers that are too large: **95 to 99 % of all instructions fit in 8 bytes**, and 86 to 98 % even in 4.
- **Constants are 6 to 10 %**, and in most cases the next instruction reads them. In QuickJS nearly half of them need 64 bits. **Copies are 8 to 14 %**, and a third of them stand in pairs, before calls. The rest are values that a block or a jump hands over.
- **Jumps to jumps are not there** (0.2 % at most), and a jump to a `return` is 1.4 %.
- **The check that repeats is the one of registers.** Each instruction reads or writes 1.7 registers. For each, IL2CPP adds the start of the frame, compares with the length of the whole stack and loads that length again.

### Where the machine code goes

ARM64, from the machine code that clang makes of IL2CPP's C++:

| | today | with cells |
|---|---:|---:|
| from the end of one instruction to the start of the next | 17 | 12 |
| for each register | 5, and a length once for each instruction | 2 |
| size of the main loop | 13.6 KB | 8.6 KB |

## 3. A denser form

### The trial

`cells.patch` changes the core, and `trial.sh` makes a copy of the project with it. An instruction becomes a cell, one number of 64 bits:

```text
bits     0-7         8-19        20-31       32-63
         operation   register D  register A  C: a constant, an offset, a function, a jump,
                                                or register B in its lowest 12 bits
```

1. **C has all of its 32 bits.** So a load with any offset, a call and an addition of any constant stay one cell. Two cells: an indirect call, a constant that needs both halves, and the rare operations of objects and vectors, which are read back into the old form.
2. **The main loop sees registers through a window**, `new Span<long>(stack, frame, 4096)`. A `Span` is safe C#, and il2cpp turns an access into a comparison and a read. The comparison is with a constant here, and an index of 12 bits is always below it. **So clang leaves the check out, and proves that it may.** Nobody promises anything: with another number in the code the check would be back.
3. **The operation has 8 bits and all 256 cases exist**, so the check before the table of the `switch` goes too.
4. **A function with more than about 4,080 registers** copies the others in and out of the window. None of the modules here has one.
5. **The stack gets 32 KB more** for each store, so that the window never reaches behind its end.

A wrong register number can now reach only registers above the start of its own function, never those of its callers.

### What it brings

| ARM64 instructions of the main loop | today | only the window | cells | cells, and pairs in one |
|---|---:|---:|---:|---:|
| C loop | 100 | 79 | **55** | 55 |
| C fib, calls | 100 | 95 | **75** | 74 |
| C sort, indirect calls | 100 | 92 | **73** | 71 |
| C planets, floating point | 100 | 82 | **64** | 64 |
| QuickJS starts and runs a small script | 100 | 89 | **70** | 68 |
| Lua starts and runs a small script | 100 | 88 | **70** | 69 |
| event `offer` | 100 | 92 | **72** | 69 |
| event `hunt` | 100 | 91 | **71** | 69 |

`count.sh`, `-O3`, in percent of today. qemu counts each instruction in `Store.Run`, so these numbers are the same each time. With `-Os`, as small Android builds have it, the cells need 0.57, 0.75, 0.73, 0.65, 0.71, 0.71, 0.72 and 0.71 of today. They say nothing about caches and guessed jumps.

**Time**, x64, `-O3`, the programs of `bench/speed.sh`: three orders of the linker, three passes by turns, the best of each (`again.sh`). The table shows 14 of the 25 programs. Of those that lose with cells only "JS inventory" (1.01) is missing:

| ms | today | cells | cells, and pairs in one |
|---|---:|---:|---:|
| C loop | 27.5 | 26.4 (0.96) | 27.3 (0.99) |
| C fib | 2.7 | 2.73 (1.01) | 2.71 (1.00) |
| C sieve | 15.4 | 16.9 (1.10) | 16.3 (1.06) |
| C planets | 6.16 | 5.13 (0.83) | 5.12 (0.83) |
| C matrix | 9.92 | 8.14 (0.82) | 8.39 (0.85) |
| QuickJS starts | 16.6 | 16.6 (1.00) | 18.6 (1.12) |
| JS fib(20) | 33.1 | 30.4 (0.92) | 30.5 (0.92) |
| JS 20,000 objects | 220 | 196 (0.89) | 186 (0.84) |
| JS entities | 8.45 | 7.79 (0.92) | 7.56 (0.89) |
| JS events | 20.6 | 20.6 (1.00) | 18.9 (0.91) |
| JS parse | 10.9 | 11.1 (1.02) | 10.4 (0.95) |
| JZ fib | 11.6 | 12.8 (1.11) | 12.5 (1.08) |
| JZ text | 328 | 293 (0.89) | 283 (0.86) |
| JZ event | 17.5 | 15.2 (0.87) | 14.5 (0.83) |
| **mean of all 25** | **1.00** | **0.94** | **0.93** |

- **On this PC the cells take 0.94 of the time.** My first run, with one pass, said 0.88, and a second one 0.95: this machine belongs to others too. In the run above today's core needs what [the report on speed](2026-12-26-speed.md) measured on a quiet day (27.5 and 27.8 ms for the loop, 2.70 and 2.58 for `fib`), so I trust this one. Floating point and objects win most, byte loops (`sieve`) and one recursion lose a tenth.
- The window alone took 0.93 in the noisy first run. I did not repeat it.
- **Why not 30 % less, as in the count?** This PC does several things at once, and a check that never fails costs it nearly nothing. It waits for the jump of the `switch`, which it has to guess, and that jump is still there. wasm3 has another one behind each instruction and needs 0.43 of our time (first, noisy run). The small processor cores in cheap phones do at most two things at once and in the order of the program, so their time should follow the count more closely. Larger cores of phones lie between them and this PC. **That is what I expect, not what I measured.**

**Memory**, all functions of a module, as the store counts it (`memory.sh`):

| KB | file's code | today | cells |
|---|---:|---:|---:|
| QuickJS | 531 | 2,275 | **1,140** |
| Lua | 231 | 993 | **498** |
| event `hunt` | 77 | 421 | **211** |
| the module of 41 MB in [the report before](2026-12-26-translated-code.md) | 12,700 | 53,800 | about 27,000, not measured |

A phone also reads this code through a small cache: 32 KB hold 2,048 instructions today and 4,096 cells.

**What it costs:**

- **The download:** ARM64, `-Os`, zipped: 4.3 KB more for the smallest core and 3.8 KB for everything with Unity's stripping level Minimal, 2.7 and 3.4 KB with High. The main loop gets 5 KB of machine code smaller; packing the cells takes 3.6 KB, and `Span<long>` brings its methods. A compiler that writes cells at once, without the step through the old form, should take a good part of that back.
- **Translating:** all functions of QuickJS take 14.2 ms and not 12.6, those of `hunt` 2.4 and not 2.1: 13 to 18 % more, and up to 30 % for the few functions that QuickJS needs to start (best of six rounds). The cells are made in a second pass over the instructions of before.
- **32 KB more** for the stack of each store. The upper halves of vectors have the same length, so a module with vectors takes 64.
- **Steps:** `Fuel` counts cells, so a constant of 64 bits or an indirect call costs two. The tests of the limits pass.
- **Limits:** a function whose registers go beyond 2^24 is refused. Today it ends at the size of the stack, which is smaller.

### Beside the other trial of the main loop

Another session worked on the same loop without knowing of this one: `2026-12-26-faster-loop.md`, a main loop that takes a tenth less time. It keeps instructions of 16 bytes, sees registers through a `Span` too, takes the step out of loops, and joins some steps. Both patches on core `ea9d9044`, by the same tools:

| | today | the other patch | cells |
|---|---:|---:|---:|
| Time, x64, `-O3`, 25 programs, 4 placements of the code (`bench/layouts.sh`) | 1.00 | **0.88** | 0.95 |
| ARM64 instructions, C loop / fib / sort / planets | 1.00 | 0.84 / 0.90 / 0.83 / 0.78 | **0.55 / 0.75 / 0.73 / 0.64** |
| ARM64 instructions, QuickJS / Lua / `offer` / `hunt` (`count.sh`, `-O3`) | 1.00 | 0.85 / 0.86 / 0.88 / 0.88 | **0.70 / 0.70 / 0.72 / 0.71** |
| The core with everything, zipped, ARM64 `-O3`, High | 171,321 | 174,202 | 175,518 |
| the same, `-Os`, High | 155,171 | 158,164 | 158,682 |
| the same, `-O3`, Minimal | 182,854 | 184,907 | 185,150 |
| the same, `-Os`, Minimal | 164,700 | 168,434 | 168,402 |
| Register code of all of QuickJS, KB | 2,275 | 2,094 | **1,140** |
| Register code of `hunt`, KB | 421 | 402 | **211** |
| QuickJS starts, ms | 14.8 | 14.5 | 14.7 |

They win in different places: the other patch has fewer steps, the cells have shorter ones. So they add up. `layouts.sh` is the better tool for time, because the place of the code alone moves a program by a tenth; it says 0.95 for the cells, as `again.sh` said 0.94.

### Is it right?

On the trial, in the form of `cells.patch`:

| | |
|---|---|
| `test/check.sh` | all lines `ok`: 64,201 official tests of 3.0, 52,853 of 2.0, components, languages, attacks, random programs against V8, each part taken out alone. The script itself did not try the component of C#, because its tool is not here |
| `test/mono.sh` | all right, so also Unity's editor should run it; its own Mono was not there |
| `test/il2cpp.sh` | x64: `spec`, `random`, `safety`, `use`, all right. ARM64 in qemu: `spec`, `random`, before the repair below |
| functions with 5,000 variables and 5,000 operands | right (`registers.py`), on the core of today too |
| each function treated as if it had too many registers | 64,189 of 64,201. The other 12 call deeply and find the stack full, because each call takes 4,000 registers then |

**The tests of the attack found a fault in the trial.** The stack is 4,096 registers longer now, and four checks still compared with its whole length. So a function could use up to 4,096 registers more than `Limits.Registers` allows. Nothing outside of the stack was in reach, because the main loop compares rightly at each call. The patches in the earlier commits have the fault, and I had missed the line `FAILED attack` in its log. It is repaired, and all of `check.sh`, `mono.sh` and the four programs for x64 ran again after that. If the cells go into the core, only one place should know the length of the stack.

The times, counts and sizes in this report come from before that repair. It changes a number in four comparisons, none of them in the main loop.

Not done: `test/Faults/plant.py`, which asks whether the tests notice faults, and a review by a second person. The new promises for [how it works](../how-it-works.md) are: *no cell names a register above 4,095* (12 bits cannot), *the window lies inside of the stack* (`Store.Run` compares at `Enter`), *a jump lands at the first cell of an instruction* (`Compiler.Pack`), and *what stands behind a rare operation belongs to it* (`Cell.More`).

### The other forms of the question

| Idea | What the counts say | Tried? |
|---|---|---|
| `ushort[]` with wide forms | An instruction would be 2 to 4 entries, and each entry is a check of its own: four in place of one. One entry of 64 bits has one check and holds the same | No. The cells are its better half |
| Two numbers in one `int` | That is what a cell does, with 12 bits for a register, because a window of 4,096 then needs no check | Yes |
| 4 bytes for most, 8 for the rest | 86 to 98 % would fit. That is some 40 % less memory again, but each operation needs two forms, and the main loop and its tests double. wasmi's author tried 4 bytes and found 8 better for speed | No |
| A table of constants | Only constants of 64 bits need it: 3 to 4 % of what runs in QuickJS, less than 0.5 % elsewhere. Most have an empty lower half, and a cell holds the upper one. The others take a second cell | No need |
| Two copies in one cell, a constant inside of the operation, `return` in place of a jump to one | 6 % fewer cells and 16 more cases. 1 to 3 % fewer machine instructions, 1 to 2 % less time on x64 | Yes, `fused.py`. Too little for its code now; easy to add later |
| A shorter way to read numbers of one byte | The validator needs 6 % fewer machine instructions, the compiler 3 % | Yes, `reader.py`. Not worth it alone |

## 4. Without translation?

An interpreter that runs the file as it is needs no register code. **I would not build it here.**

- **What it could win.** To translate an instruction takes as long as to run some 25 to 30. Of the code that is translated until QuickJS has started, 72 % belongs to functions that ran less than that, and in the five events 85 to 96 %. So for them the translation costs more than the work.
- **What it costs in speed.** The file has 1.5 to 2.2 times as many operations as we have instructions, and in C# each one pays the way through the `switch`. Wizard and JavaScriptCore do it in machine code that they write by hand. WAMR has both ways in C, and its makers measure 2 to 2.5 times the speed for the one with registers.
- **What it costs in code.** A second main loop with all operations, a table of jumps from the validator (30 % of the file's code in Wizard), and pausing, exceptions, traces, fuel and the collector for a second kind of frame. That is a second thing to audit, and every game downloads it.
- **What it would save on a phone.** At most the translation of the rare functions: some 1.0 ms of the 8.5 that QuickJS needs here to start, and 1.3 ms of the 4.6 of `hunt`, less what the slower run takes.

**Translate only what is called often** needs the same second interpreter, because a function has to run somehow until then.

**Forget code that is not needed any more** needs none: `Store.Drop` is there, and the next call translates again. But functions that are called once hold only a quarter of the code after the start of QuickJS, 30 KB with cells. Not worth it today.

**Half of the translated code never runs**, in every program here: 50 to 58 %. These are the branches for errors and rare cases. To translate only the blocks that run would halve the memory once more, and the work too. It makes each jump into something that may have to stop and translate. I did not try it. It is the next idea to look at if memory is still short after the cells.

| Until it has started, or a whole event | functions | called once: functions, their code, what ran in them, % | fewer than 25 instructions ran for each one: functions, their code, % | code that never ran, % |
|---|---:|---:|---:|---:|
| QuickJS | 163 | 25 / 26 / 1 | 56 / 72 | 50 |
| Lua | 99 | 24 / 19 / 3 | 78 / 80 | 50 |
| `offer` | 155 | 16 / 24 / 2 | 81 / 94 | 52 |
| `daily` | 150 | 15 / 21 / 2 | 84 / 96 | 58 |
| `wheel` | 145 | 10 / 10 / 1 | 73 / 93 | 51 |
| `questions` | 159 | 14 / 12 / 1 | 76 / 93 | 54 |
| `hunt` | 191 | 6 / 9 / 7 | 59 / 85 | 50 |

## 5. The disk, once more

`starts.sh` runs `bench/programs/Starts.cs`: IL2CPP for x64, `-O3`, the best of six rounds in which the two took turns. *Checked* is a file that the engine sees for the first time. *Known* is one that `Loader` has checked before, so the validator does not run. *With ready code* is a known file whose translated code comes from a second file: it is read, its sum is compared, and each function takes its code from it at its first call.

| ms, x64 | checked | of it reading and checking | known | of it translating | with ready code | of it reading that file | taking the code | saved | KB of code |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| QuickJS, today | 17.4 | 9.6 | 8.5 | 1.4 | 8.0 | 0.6 | 0.4 | 0.5 | 228 |
| QuickJS, cells | 17.9 | 9.8 | 8.8 | 1.8 | 7.6 | 0.4 | 0.4 | 1.1 | 114 |
| and its first script, today | 22.7 | 9.6 | 14.2 | 5.5 | 11.8 | 1.9 | 1.1 | 2.4 | 908 |
| and its first script, cells | 24.0 | 9.6 | 15.2 | 6.5 | 10.8 | 1.1 | 0.6 | 4.4 | 455 |
| the event `hunt`, today | 6.2 | 1.7 | 4.6 | 1.5 | 4.0 | 0.5 | 0.3 | 0.6 | 268 |
| the event `hunt`, cells | 6.4 | 1.7 | 4.8 | 1.8 | 3.7 | 0.3 | 0.2 | 1.1 | 134 |

I took the best round of each column. This machine was slowed down in four of the twelve rounds and in part of a fifth, where the same work took half as long again, so the middle of the rounds says more about the machine than about the code. In single rounds the file saved 0.4 to 0.6, 2.1 to 3.6 and 0.5 to 1.0 ms today, and 0.2 to 1.9, 4.3 to 7.3 and 1.0 to 1.7 ms with cells.

- **A file saves 6 to 17 % with the form of today, and 13 to 29 % with cells, of a start whose module is known, and that is the most it can save.** The trial does not check the numbers in the file, and does not put right those of functions and variables. A real one has to do both.
- **With cells a start is not faster on this PC, but 0.2 to 1.3 ms slower,** because translating takes 0.3 to 1 ms more, and so little code runs until then that the faster loop does not bring it back. That is also why the file saves more with cells: it takes away a dearer translation.
- **Cells help the file as they help the memory:** it is half as large, so reading it takes half as long. They also make it a little safer, because a wrong register cannot reach those of the callers. A wrong jump, function or variable still can do harm, so a validator for our own code is still needed.
- **On a phone** I multiply by five. The Moto took 51.5 ms for the loop of 1,000,000 that takes 9.3 here on a quiet day, and 1,008 ms for 20,000 objects in QuickJS, which take 207. With a phone ten times slower, double the numbers. **So on such a phone a file could save 5 to 44 ms of a start.** That is more than the reports before it said, and it is still once for each start.
- **What stands against it has not changed:** a second validator for our own code, a file that is bound to the version of the engine, and 0.1 to 1 MB on the disk for each module.
- **If a phone shows that the first calls are too slow,** the order is: `Loader` and `SavedStart`, which are there; `Prepare` behind the loading screen, which is there; a compiler that writes cells at once; and only then a file.

### On the phone

The app [unity/Trial](../../unity/Trial) has a new part, `ready-code`, with the table above for the device it runs on, and `ONLY` makes an app that tries only some parts. On the Mac, once for the core of today and once for the trial:

```sh
ONLY="speed ready-code" unity/Trial/make.sh ~/wasm-trial/now
docs/research/2026-12-26-is-our-fast-form-right/trial.sh ~/wasm-trial/copy
ONLY="speed ready-code" ~/wasm-trial/copy/projects/csharp-wasm-core/unity/Trial/make.sh ~/wasm-trial/cells
for one in now cells; do SERIAL=... unity/Trial/run.sh android ~/wasm-trial/$one ~/wasm-trial/moto-$one; done
```

Compare the lines of `speed` in the two reports, and in each table of `ready-code` the columns `known` and `with ready code`. On Linux with the stand-in for Unity all 21 parts are right. The app made of the trial runs both parts right there too.

**Take the cells into the core** when `speed` on the Moto is at least a tenth faster with them, or for the memory alone. **Look at the file again** when `with ready code` saves more than 20 ms there.

## What I did not do

- **No phone, no Unity editor, no iPad, no browser.** The count for ARM64 is exact, and it is a count, not a time.
- An interpreter that runs the file as it is: part 4 is an estimate from counts and from what others publish.
- 4 bytes for most instructions, and translating single blocks. Both would save memory again.
- A second copy of the way through the `switch` behind the most common instructions. It could help the processor to guess, and costs bytes.
- `test/Faults/plant.py` on the trial, and `test/Attack` as an IL2CPP program.
- The memory of a whole game: only the code that the store counts.
- [How it works](../how-it-works.md), [sizes](../sizes.md) and the plan say nothing of the cells, because they are not in the core. My build of the core of today adds 62 KB with `-Os` and stripping Minimal, where README.md says 55: that table may be older than the core.

## Files

| | |
|---|---|
| [`trial.sh`](2026-12-26-is-our-fast-form-right/trial.sh), `cells.patch`, `registers.py` | the trial as a copy of the project, with its own test |
| `form.sh`, `form/` | what our instructions are: part 2 and the table of part 4 |
| `count.sh` | ARM64 instructions of whole programs |
| `starts.sh`, and in `bench/programs` `Starts.cs`, `ReadyCode.cs`, `Work.cs` | part 5, also in the app for phones |
| `memory.sh` | KB of code |
| `windows.py`, `fused.py`, `reader.py` | the smaller trials |
| `modules.sh` | brings the modules |

The patch belongs to commit `ea9d9044` and fits as long as `Compiler.cs`, `Interpreter.cs`, `Store.cs`, `Heap.cs`, `Externs.cs` and `Trace.cs` do not change.
