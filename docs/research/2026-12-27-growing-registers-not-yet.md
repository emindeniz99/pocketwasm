# The growing register window is not in the core yet

The round's third target is "the registers that begin small", which grow as
a call needs more room instead of the store reserving the longest possible
stack up front, and the attacks on them: growth while calls stand below the
growing one, growth through a C# call, growth in the slices of a paused
call, growth at the limit of `Limits.Bytes`, and a trap in the middle of
growing. The round itself flagged that the core brings these only after the
fast form, so this note verifies before attacking.

## Verified absent

The register store does not begin small and does not grow, on the core
(`origin/feat/csharp-wasm-core` at `cf5a7dce9`) or on this branch:

- `Store.Stack` is `internal readonly long[]`, allocated once in the
  constructor — `new long[limits.Registers]` on the core, `new
  long[limits.Registers + Cell.Window]` on this fast-form branch — and never
  reassigned or resized. `readonly` and the absence of any `Array.Resize(ref
  Stack ...)` make that certain.
- `limits.Registers` defaults to `1 << 17`, so the window is a fixed 1 MB of
  longs from the start, not a small seed.
- Every place that could exceed it **traps**, it does not grow: the entry
  checks in `Store.Call` (`at + max(params, results) >= Stack.Length`),
  `Compiled.Enter` (`end + f.Native.Most + 3 >= Stack.Length`), `Heap`
  constants (`at + k > Stack.Length`), the pause and stacks admission checks,
  and the switching copy all compare against `Stack.Length` and fail the call
  when it would not fit.
- The only register arrays that are made to size are a paused or switched
  call's **saved** registers (`Pause.cs` `y.Registers = new long[y.Size]`,
  `Stacks.cs` `c.Registers = new long[c.Size]`), cut to what that suspended
  call holds. Those are snapshots, not a growing live window.

So there is nothing to attack here yet. No test or report claims otherwise;
this note is the baseline for when the feature lands.

## The attack when it lands

A growing window turns the register store into a resizable array, which puts
it in the same family as the memory's `Words` and a table's `Items`: the
thing it names can move. The first invariant to check is therefore the one
from the use-after-free round (`2026-12-27-use-after-free-brothers.md`):
**after any grow, every holder of a `Stack` reference has to read it again.**
Holders to find before trusting a grow:

- the SIMD companion `high`, made as `new long[Stack.Length]` (`Simd.cs`):
  a grow of `Stack` has to grow or drop `high` in step, or the high halves
  of v128 values fall out of range or land in a stale array;
- any local `long[] s = store.Stack` kept across an instruction in the
  interpreter's and the compiled form's hot loops — a grow between taking
  the local and writing through it writes into the dead array;
- the `clean`, `top`, `depth` and `room` bookkeeping, which index into
  `Stack` and must still mean the same places after it moves.

Then the five the round named, each against rule 4 (a module ends in a
`WasmTrap` and nothing else) and rule 5 (nothing static that changes):

1. **growth while calls stand below** — a deep chain of frames, the deepest
   forcing a grow; the frames below hold indices into the old array.
2. **through C#** — a grow during a host call, whose externref arguments sit
   in `Stack[at, at+params)` and must survive the move (the collector's live
   range already has to; a grow adds a second mover).
3. **in slices** — a grow inside one `Run` slice of a paused call, and a grow
   that straddles the cut and resume of a paused call.
4. **at the limit of `Limits.Bytes`** — a grow that would cross the byte
   budget must trap cleanly through `Fits`/`Take`, not allocate first and
   trap after, and not leave `taken` counting a window it did not keep.
5. **a trap in the middle of growing** — `Array.Resize` that throws, or a
   budget trap taken mid-grow, must leave `Stack`, `top` and the frame table
   consistent, so the next call sees a whole state and not a half-grown one.
