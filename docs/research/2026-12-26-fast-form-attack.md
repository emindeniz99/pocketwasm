# Attacking the combined fast form: a joined step seen from somewhere else

2026-12-26, on `research/csharp-wasm-fast-form` at ce4d65389 (newer than the required 091529a6c). The fast form adds `Cells.cs` and rewrites the compiler and interpreter so the register code "joins steps": a constant load folds into the compare that reads it, a compare folds into the branch, `i += c` folds into the jump, two copies become one. Its own session found the first real fault of this kind — after `x = 5`, a jump on `x == y` took the 5 into itself and **removed the write**, so `x` kept its old value — and fixed it (091529a6c). The question for this round, from that fault: **is there a sibling — a joined or dropped step whose value is seen from somewhere other than the next instruction** (a loop's second turn, another block, an exception's handler, a trap's trace, a paused call, a saved state, a waiting stack, a call that comes back through C#)?

**No sibling found. Every merge is guarded against being observed from another path, and the fast form agrees with V8 and with the interpreter everywhere it was pushed: the lowered-code differential, the register-code differential, paused calls, waiting stacks, the vantage probes, and QuickJS compiled to wasm.** The pre-existing faults the fix commit named (two `tools/lower` seeds, one validator/V8 disagreement) are older than the cells and present in `main` too; they are not of this class and were not reopened here.

## The merges, and why each is safe when seen from elsewhere

The register `L` splits the frame: below `L` are the parameters and locals (**variables**, observable at any later point), at or above `L` are the scratch registers of the operand stack (**each written once and read once**). Every merge that removes or rewrites an instruction is allowed only when the value it touches is a scratch, and only when no branch lands between the merged pair. There are four trackers (`Cells.cs`), and each carries the guard:

| Merge | What it joins | Guard against "seen from elsewhere" |
|---|---|---|
| `constantAt`/`constantIn` → `WithConstant` | a 16-bit constant into `BrIfCompareConst`, dropping the load | `constantIn >= L` (scratch, not a variable — **this is the fix**) and `target != last` (no jump lands on the load) |
| `copyAt` → `CopyTwo` | two `Copy` into one cell | `target != cn` (no branch between them); **both destinations are kept**, so no write is dropped |
| `sumAt` → `AddBr` | `i += c` into the unconditional `Br` | the add still runs, in place (`A == D`), before the jump; `target != cn` and `!distant` |
| `leaped` → drop a repeat `RefCast` | a cast a `BrOnCastFail` just proved | `target != cn`, the cast is right after the branch, and the same reference and type — on the fall-through the value is of that type, so the cast is redundant |

The author guards every one; the known bug was the single place that checked `target != last` but not `constantIn >= L`. Nothing else drops a write to a variable, and nothing merges across a point another branch can reach.

## The fast form against V8 and the interpreter

The lowered path (`tools/lower` → a core with none of 3.0's parts, the cells doing the work) and the register path, each module's result compared to V8 of Node, plus paused calls in tiny slices and waiting stacks:

| Part | What it exercises | Result |
|---|---|---|
| `test/Lower random` (the cells path) | random modules lowered and run, vs V8 | 0 differ (seeds 301–304 × 3,000 done; 305–306 ongoing) |
| `test/Random` | register code vs V8 | 0 differ |
| `test/Random SLICES=1` | a **paused call** resumed step by step | 0 differ |
| `test/Stacks` | a **waiting stack** suspended and resumed in any order | 25,626 tests, 0 wrong |
| `test/Compilers js2` | **QuickJS** compiled to wasm, running fib/loop/objects/event/text | all right |
| `test/Compilers test262` | **QuickJS running the JS conformance suite** (398 modules) vs V8 | 315 pass both places, 398 end as in V8, 0 differ |

Across the seeds run so far the differential is clean in every mode (115 batches, 0 differ, no run over its fuel). The endurance run continues in parts side by side.

### Vantage probes, fast form vs V8

Five hand-written modules put a value where a merge might touch it and then read it from a second path. Fast form and V8 gave identical results on all:

- `x=5; b=(x==5); return x*10+b` — the known-bug shape, `x` read after the compare (51 when it matches, 50 otherwise).
- `x=7; if (x==y) break; else x=99; return x` — `x` read past a forward branch.
- `x=42; call host(x); return x` — `x` live across a call that returns through C#.
- `x=11; try { x=22; throw } catch { return x }` — `x` read in the handler (22).
- a loop summing `i` to a stop — `i` compared, incremented and re-read each turn (`p5sum(100)=5050`).

## Not of this class (pre-existing, older than the cells)

The fix commit records them and they reproduce on `main`: `tools/lower` gives two wrong results at `SEED=22 COUNT=4000 test/Lower/run.sh random` (seeds 1517693576 and -1620885260), and the validator refuses one damaged module that V8 takes ("type mismatch", objects.js 14008 20000 "simd exceptions damage", module 11237). They are not joined-step faults and were left to their owners.

## Not covered here

Real toolchain languages (Kotlin, Dart, OCaml, C via LLVM) need the multi-gigabyte `test/Languages` build, not done here — their lowered forms are the natural next makers. A trap's trace (`Calls`) and a saved state (`Snapshot`) were reasoned through the static audit but not given a dedicated differential here; the fuzz exercises traps throughout.
