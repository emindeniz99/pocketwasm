# Attacking the fast form: the register window without a per-cell check

2026-12-27, on the cells form at commit a5e78c37a (the lead named 62cb280fd; the window design is the same). The form the report [Is our fast form right?](2026-12-26-is-our-fast-form-right.md) describes packs an instruction into one 64-bit cell, with the register fields 12 bits each, and reads registers through a window — `new Span<long>(s, fp, Cell.Window)`, `Cell.Window = 4096` — so that IL2CPP can prove the index is in range and leave the per-register bounds check out. The question: now that the check at each cell is gone, can a module reach a register outside the window, or outside the stack array?

**No. The two rules hold, and the edge of each is clean.** A 12-bit field cannot name a register at or past the window's end; the window itself cannot be placed so that it runs off the stack, because the one quantity that could do that is bounded at every write; and the computed index that a `br_table` carries is clamped. Measured at the boundary — functions from 4,070 to 5,000 registers, spanning and passing the 4,096-register window — and against V8 on random modules.

## Rule one: a 12-bit field names a register inside the window

The window is a `Span<long>` of exactly `Cell.Window` (4,096) longs. `regD` and `regA` are bits 8–19 and 20–31 of the cell, `regB` the low 12 bits of `C`: each is at most 4,095, so `r[regD]`, `r[regA]`, `r[regB]` are always below 4,096 and inside the span. There is nothing to check — the type of the field is the proof.

A computed index is the exception, and `br_table` is the only one. It is clamped before it is used (`Interpreter.cs`): `k = r[A] + bias`, then `go = k < count ? k : count`, so an out-of-range selector takes the default, and the target it then reads, `c[pc + go]` with `go` in `[0, count]`, stays within the `count + 1` table cells the compiler lays down after the instruction.

## Rule two: the window never runs off the stack

The stack is `new long[limits.Registers + Cell.Window]`, so there are always `Cell.Window` longs past the last register a module may use. The window is safe exactly when `fp + Cell.Window ≤ s.Length`, i.e. when `fp ≤ limits.Registers`. On entry the loop takes the fast path only when `fp + f.Frame ≤ s.Length - unclean`, where `unclean = s.Length - clean`; so the fast path needs `fp + f.Frame ≤ clean`. The whole of window safety therefore rests on one invariant:

> **`clean ≤ limits.Registers`.**

It holds at every write to `clean`:

- `Store.cs` resets it as `Math.Min(end + 64, limits.Registers)` — capped.
- `Pause.cs` sets `clean = top` only after `top + x.Size > limits.Registers` has been made a trap (`Fail.Limit`). This is the line that matters most: the non-cells core bounds the same step by `Stack.Length`, which would let `top`, and so `clean`, reach into the window margin; the cells form tightened it to `limits.Registers`, which is what keeps the margin intact.
- `Stacks.cs` sets `clean = most` only after `most > limits.Registers` has been made a trap, and elsewhere only lowers it (`Math.Min`).
- `Switching.cs` only lowers it.

So `unclean ≥ Cell.Window` always, and `fp + Cell.Window ≤ clean + (Cell.Window - f.Frame) ≤ limits.Registers + Cell.Window = s.Length`. The resume path builds the window with no guard of its own, but it uses a saved `fp` that was `≤ clean` when it was saved, and `clean` never climbs past `limits.Registers`, so the saved `fp` is still safe when the state comes back. A function that would need more registers than the window can hold does not slip through either: the compiler refuses one whose count exceeds `limits.Registers` (`Compiler.cs`, "a function needs too many registers"), and one between about 4,080 and the window's end has its registers copied in and out.

## At the edge, and against V8

**The boundary of rule two, measured.** A generated module per size N holds a function with N locals, sets local *i* to *i*, and returns their sum; the engine runs it with the register count climbing through and past the window: N = 4070, 4078, 4080, 4082, 4086, 4088, 4090, 4094, 4096, 4098, 4100, 4200, 5000. **Every one returned the exact sum** — including the sizes above 4,096, where the copy-in/out carries the registers the window cannot hold — with no crash and no wrong value. This is the case random modules almost never reach, so it is worth making by hand.

**The broad net.** `test/Random` builds random modules — with exceptions, tail calls, several memories, SIMD, and deliberate damage — runs each in V8 and on the cells core, and compares every result. It is running here in bounded pieces that each write their verdict to a file outside the repo, so a container restart costs only the piece in flight rather than the whole run; the pieces so far are clean (no value differs, no non-trap escape). This net is what covers the lead's remaining shapes that are not a single edge to craft — a function whose last operation spans more than one cell, an exception handler that lands on the last cell, and a state that returns through a snapshot or a stack — since the generator produces all of them and the comparison against V8 would show any divergence or any escape that is not a `WasmTrap`.

## Where it stands

No fault. Register access under the cells form is sound by construction — a 12-bit field cannot leave the window, the window cannot leave the stack while `clean ≤ limits.Registers`, and `br_table`'s computed index is clamped — and the boundary of the window-size rule computes correctly from below it to well above it. The random differential against V8 is the standing check for the rest and is running in restart-safe pieces; this page will carry its tally and the handful of crafted edge cases (a two-cell operation as a function's last, an exception handler on the last cell) as they complete.
