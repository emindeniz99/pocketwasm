# Two trials in the main loop, and why both stop here

2026-12-28. Two ideas from [the sorted list](2026-12-28-eighteen-ideas-for-speed.md): keep the last result in a register of the processor, and make a call cheaper. A trial was to win with 5 % less time for scripts on two phones. **Neither can reach that, so nothing went to the phones and the core is unchanged.**

ARM64 numbers are counted instructions and taken jumps of `Store.Run` with the second `switch` of the phones' builds, under qemu. Times are from one shared x64 machine. No phone was used.

## 1. The last result in a register

**clang keeps it in a register, and pays with another one.** With `-Os` it lies in `x27` across the `switch`. All ten registers that survive a call were taken before, and `m`, the memory that each load reads, was on the stack already. With `-O3` the last result pushes `m` out too: the code of the loop touches the stack in 158 places, before it was 84.

| ARM64, against today | `-Os` instructions | `-Os` jumps | `-O3` instructions | `-O3` jumps |
|---|---:|---:|---:|---:|
| QuickJS script | 1.01 | 1.06 | 1.03 | 1.09 |
| Lua script | 1.01 | 1.10 | 1.03 | 1.13 |
| Event `hunt` | 1.01 | 0.99 | 1.04 | 1.00 |
| C `planets` | 1.05 | 1.03 | 1.08 | 1.13 |

- **What was built:** 14 forms of the most common cells ([last.py](2026-12-28-two-trials-in-the-loop/last.py) puts them into a copy of the project). 40 % of the cells in scripts read the result of the cell before, but spread over many operations: the 14 forms reach about 20 % of all cells. Each saves two instructions of some 29.
- **Time on x64, one pass:** 0.99 in the mean. An empty loop in C takes 0.84, scripts 0.92 to 1.05, programs of JZ up to 1.07.
- **Bytes:** 1.7 KB with `-Os`, 3.2 KB with `-O3`.
- **Safety:** each cell still wrote its register, so the last result was only a copy. Pausing, traps, exceptions, the collector and saved states read the registers and see what they see today. The forms stood only behind the cell that made the value, never at a place that a jump reaches.
- **The prototype has a mistake.** Of 3,433 calls of random modules one gave another global than V8. We did not look for the reason, because the trial was lost by then. A likely place is the start of an exception handler, which `last.py` does not mark as reached by a jump. All programs in the table gave the right results.

wasm3 and wasmi 2.0 hand their registers from one C or Rust function to the next. There a value costs no other one its place. C# has no such call.

**The chain of `pc` is not the slowest part.** This is a calculation. A cell adds 1 to `pc`, one cycle. A jump loads its cell, shifts and adds, about six cycles, and in the Lua script one cell of nine jumps. That is below two cycles for each cell, while its 29 instructions need five or more on a processor that does six at once.

## 2. The call

One call in the Lua script has 30 cells and 924 instructions with `-Os`. 212 of them are the call itself:

| Part | Instructions |
|---|---:|
| Find the function, see that it is not one of C# | 15 |
| Depth, save the place to go back to | 26 |
| Room for registers, window | 15 |
| **Clear variables, copy constants** | **81** |
| Vectors, memory, fuel, start of the code | 20 |
| Return: the result, depth | 12 |
| Go back: function, fuel, window, memory, code | 43 |

Arguments cost nothing here: they lie where the callee looks for them. `C fib` is an extreme case. It clears 11 registers for each call, and 7 of them are room for constants that it does not have.

**What was tried:** clear through the window, which needs no check for each register, and leave out that room. [clear.patch](2026-12-28-two-trials-in-the-loop/clear.patch) clears one register at a time. Two at a time saves a little more on ARM64 and loses more in JZ.

| Against today | ARM64 `-Os` instructions | jumps | time on x64 |
|---|---:|---:|---:|
| C `fib` | 0.83 | 0.84 | 0.88 |
| QuickJS scripts | 0.98 | 0.99 | 0.99 to 1.04 |
| Lua script | 0.96 | 0.97 | not measured |
| Event `hunt` | 0.98 | 0.99 | not measured |
| Programs of JZ | not counted | not counted | 0.99 to 1.04 |

It adds 24 bytes with `-Os` and 294 with `-O3`. **It loses for two reasons:** 2 to 4 % fewer instructions cannot become 5 % less time, and `JZ objects` got 4 % slower. That comes from clang's choice of registers on x64: the old work, with only the window made earlier, costs `JZ objects` 6 %. ARM64 may not have this loss.

No other part of the call is a loop, and the largest has 43 instructions of 924. A second change could not bring the rest.

**Safety of the patch:** 3,433 calls of random modules gave the same results as V8, and so did all programs. A register for a constant that the function does not have now holds what an earlier call left. No cell reads it. The collector does, so it may keep an object longer, as it may today for operands. Where stacks take turns, `Store.Begin` still clears all.

In `fib` our distance to wasm3 goes from 0.79 to about 0.9.

**If a small gain is worth a run:** scripts [became more important](2026-12-28-eighteen-ideas-for-speed.md) after these limits were set, and the patch is almost free in bytes. Expect 1 to 3 %, and look at `JZ objects`. In this project's folder, on the Mac:

```sh
git worktree add --detach /tmp/clear && patch -d /tmp/clear/projects/csharp-wasm-core -p1 < docs/research/2026-12-28-two-trials-in-the-loop/clear.patch && python3 /tmp/clear/projects/csharp-wasm-core/tools/twice.py && docs/research/2026-12-27-a-second-switch-from-csharp/players.sh /tmp/players before=. clear=/tmp/clear/projects/csharp-wasm-core
```

[players.sh](2026-12-27-a-second-switch-from-csharp/players.sh) says in its first lines how to build and start the project that this makes. The command ran here and made the project. Nobody has built it in Unity.

## The two small cells

They no longer count. Constants of 64 bits in `shr_u`, `and`, `shl` and `i32.eq` are 0.5 % of the cells in scripts, two globals in one cell 0 %. For events [we expected 1 %](2026-12-27-fewer-cells.md).

## Do it again

- `last.py FOLDER` changes a copy of the project. `patch -p1 < clear.patch` changes this one. Then run `tools/format.sh` and `tools/twice.py`.
- [jumps.sh](2026-12-27-a-second-switch-from-csharp/jumps.sh) with `TICKS=WASM_SECOND_SWITCH` counts the loop as phones have it.
- [parts.sh](2026-12-28-two-trials-in-the-loop/parts.sh) shows how often each instruction runs for one call.
- [clears.py](2026-12-28-two-trials-in-the-loop/clears.py) says what calls clear, from recorded cells.
