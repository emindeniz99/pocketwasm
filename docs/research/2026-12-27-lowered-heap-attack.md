# Attacking the C# collector for translated modules: the most dangerous door

2026-12-27, at commit 7bd504e29 of the newest core (merged first). `tools/lower` now hands a module's mark-and-sweep to C#: `LoweredHeap.cs`'s `Store.Clean`, reached through the `lower.clean` import (`Lowered.cs`), with `WASM_LOWERED`. The module names where its heap, the per-page words, its types and its roots live — so any module, not only one of `tools/lower`, hands C# a set of addresses and asks it to walk its memory. The brief: a heap that begins at -1 or ends before it begins, pages outside memory, a type with a million fields or one that points into a cell, a chain of ten million (does the mark use the C# stack?), a collection after a trap or a restore, C# objects let go twice or never — and the rule that nothing but a `WasmTrap` may come out, every step costs fuel, and no C# memory stays for ever.

**No new fault. The collector reads every module-named address through one bounds-checked path, marks with an explicit worklist rather than the C# stack, and spends fuel in every loop a module can lengthen. A hostile-memory fuzz of ~8,000 seeds, a twelve-million-object chain, and the random differential against V8 all held.** The residual the static read leaves open is a register array that is null while its size is non-zero during a mark — reachable only through the engine's own pause/stack state, not through a module's memory; not provoked here (see "Not covered").

## Why a lying module cannot get past the reads

Every word the collector takes from the module goes through `Memory.At(m, e)`:

```csharp
int[] q = m[(int)(e >> Log)];                 // piece index; >= m.Length throws IndexOutOfRange
return q != null ? q[(int)e >> 2 & InWords] : 0;   // unwritten piece reads 0; in-piece index is masked
```

So a named address is one of three things: a real word; `0`, when the piece was never written (a hostile "heap" of null pages marks nothing); or an `IndexOutOfRangeException` when the piece index is past the memory — and `Clean` wraps its whole body in `catch (IndexOutOfRangeException) { Fail.Trap("no heap of tools/lower"); }`. `heap` arrives unvalidated (`store.Clean(Memory, (uint)Int(0), (uint)Int(1), Int(2), at)`), so a misaligned `heap` makes the per-page mark-clear `Array.Clear(q, (a & 0xFFFF) >> 2, 64)` run off the end of a 16384-int piece — but on this runtime `Array.Clear` throws `IndexOutOfRangeException` (checked: not `ArgumentException`), so that too becomes the trap, not an escape. Writes (`To`) create a piece on demand, bounded by the fuel the top-of-heap count already costs.

## The mark does not use the C# stack

`Follow` is an explicit worklist (`toFollow`, grown by `Array.Resize` under a fuel/memory check), not recursion, and `objects.wat`'s `wide` ("so many objects in one array that the mark stack is too small") exercises the growth. Measured: a kept chain of **12,000,000 nodes** collected and its `sum` came back exactly right across the collections — no `StackOverflow`, live objects preserved. A two-million-reference `wide` array collected the same way.

## Fuel in every lengthenable loop

`Clean` spends `top*8 + variables` before the page sweep, `size>>3` per register frame, `top*64` per re-mark pass and `top*32` before `Free`; `Follow` spends `steps + n` for a type's fields and for an array's length; `MarkAt`'s worklist growth is gated by `Has`/`Take`. A module that names a huge `top`, a million-field type or a giant array is stopped by fuel, not left to run. No loop a module can lengthen is free.

## What I ran

- **Hostile `lower.clean` (`/dev/shm` harness, this core at 7bd504e29).** A 149-byte module that imports `lower.clean` and exposes `poke` + `call_clean`: fill memory with nasty words, then call `clean(at, heap, vars)` with values drawn from {-1, 0, 7, 0x3FFF, 0xFF04, 0x144000, 2^31-1, 2^31, 2^32-1, in-range, page-shifted, random}. And the other way: churn the real lowered `objects.wasm` into a heap, overwrite random words of its control region (top, page table, types, roots) and heap, then make it collect. The only exception allowed back is `WasmTrap`; fuel must move; a call over 8 s is a suspected unfuelled loop. **~8,000 seeds: only `WasmTrap` escaped, fuel charged, no crash, no hang.**
- **The differential.** `test/Lower random` builds random modules with garbage collection, lowers them onto this C# collector, and compares every result to V8: **0 differ** (seed 501, 4 batches of up to 3,000 modules; more seeds running side by side). The official lowered suite is green on this commit (0 failed).

## Not covered here

- **A collection inside a pause, a `Stacks` turn, after a trap or after `Restore`.** `RegistersOf` walks `Stack`, the paused `apart` calls and the `stacks`; a closed `Stacks.One` whose `Registers` is null while its `Size` is non-zero would make the mark loop read a null array — a `NullReferenceException`, which the `IndexOutOfRange` catch would not hold. I could not reach that state from a module's memory alone (it is the engine's own stack state), and did not build the pause/stack/restore interleaving here; it is the first thing to drive next.
- **Two modules on one memory, and a collection re-entered during a collection** (`lower.clean` does not run module code, so re-entry needs a second path): not set up in this pass.
