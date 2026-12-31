# Attacking the kept code: no wrong instance, and the rule that keeps it so

**A `Module` hands the register code of its functions to the next instance whose store gives the same numbers. I looked for an instance that gets code wrong for it — across other numbers, compatible imports, other limits, restore and snapshot, several instances in one store, four threads, exceptions, atomics and switching — and found none. The feature rests on one invariant, and every place that could break it already sets `alone` or is caught by a planted fault. This page writes the invariant down, because it is the thing a later change must not break.**

The target was the newest code, tested so far only by its author: `KeptCode.cs` with `Compiler.Compile`, `Store.Compile` and `Function.Take`, and the lines that commits `e06863a78` and `5870abe6e` took out of calls, stacks, fuel and jumps as "deciding nothing".

## The invariant

A `FunctionCode` (its `Code`, `Constants` and `Regions`) is shared, unchanged, between every instance whose `sees` matches. So it is safe to keep **only if everything baked into it is one of two kinds**:

1. **A store-relative index, id, address, or an immutable value — and it is in `sees`.** At runtime each instance reads it against *its own* store, so a baked function/table/global address, a type id, or a folded immutable-global value is correct for any instance that reaches the same numbers. `Keeps()` (`KeptCode.cs`) puts exactly these in `sees`: per type `Types[i].Id` (and `Numbers[i]` with function-references), the addresses of `Items[0]` (functions), `Items[1]` (tables) and `Items[3]` (globals), and for each immutable global its value `Store.Globals[address]`. Memories (`Items[2]`) and tags (`Items[4]`) are referenced by **index**, resolved per instance through `home.Items[2]`/`home.Items[4]`, so they are correct without being in `sees`.

2. **Nothing compared by object identity, and no store-internal address that is not in `sees`.** These cannot be shared, because two instances hold different objects even when their numbers agree. Every such place sets `alone`, which blocks the write to the cache (`Compiler.cs`: `if (home.Kept != null && !alone) …`). There are exactly two triggers, and together they are complete:
   - **`alone |= regionCount > 0`** (`Compiler.cs`). An exception `catch` and a switching `on`/`resume` clause both build a `Region` holding the resolved `Tag` **object** (`Try()` and `Switching.cs`: `Tag = (Tag)home.Items[4][…]`), and `Unwind` matches tags by reference (`one.Tag != x.Tag`). A second instance's tag is a different object (`new Tag(Store, …)` per instance, `Instance.cs`), so a shared `Region` would never match it. Both clause kinds flow through the one `regionCount`, so the single comparison covers both.
   - **`alone = true` in `AtomicWait`** (`Atomics.cs`). The wait bakes `store.Waiter().Address`, a per-store internal function that is in no `Items` array and so not in `sees`. Other atomic operations bake only the per-instance memory index and need no `alone`.

That is the whole surface. I checked every place the compiler bakes an address or an object (`Fixed(home.Items[0][X].Address, …)` for `ref.func`, `Fixed(store.Globals[g.Address], …)` for an immutable global, `GlobalGetWide` by global address, `call_indirect` baking `table.Address << 20 | type.Id`): each is a `sees`-guarded index, id or value. No object other than a `Region`'s `Tag` is ever baked, and no store-internal address other than the waiter.

## The dimensions, and where each is already held

The author's `Kept()` test in `test/Safety/Program.cs` exercises the reuse path across the dimensions directly, and `test/Faults/faults.txt` (and `faults-atomics.txt`) plants a fault for each guard. I confirmed the mapping rather than add to it.

| Attack | Held by | Test / planted fault |
|---|---|---|
| Other numbers of functions, tables, globals | addresses in `sees` | "the next instance takes code with the numbers of another store" |
| Another value for an immutable global | its value in `sees` | "…another number for a global that never changes" |
| Other types | `Types[i].Id` in `sees` | "…other numbers for types" |
| An import of a compatible but different type | the import changes the function's number; `Instance.cs` sets `Kept = null` | "an instance with a changed import shares its code" |
| Other store limits (fuel) | reuse charges `made.Steps`; see below | `Kept()` runs fuel 1..400, alone vs. with |
| `Restore` / `Snapshot` with other constants | `Remake` nulls `Module.Kept` (`Store.cs`) | "a restored state shares its code with other constants" |
| Several instances in one store | each gets different numbers, so no reuse within a store | `Of(module, 5, null, 3)` |
| Four threads starting one `Module` | `Volatile` read/write on `Module.Kept` and `All[]` | `Kept()` runs 50×4 threads |
| `try`/`catch` with a tag, two stores | `alone` (catch is never cached) | "a handler in two stores"; "…handlers with the tags of another store" |
| `AtomicWait`, two stores | `alone` | "the next instance takes the code that calls the waiter of another store" |

## The steps are the same (question 2)

The reuse path charges `Spend(made.Steps)` once (`Interpreter.cs`), and a fresh compile charges the store through the compiler's own `Spend`, which does `steps += k; store.Spend(k)` together (`Compiler.cs`). `steps` is zeroed once before the `do Translate(f); while (again)` loop, so it accumulates every pass; no other call charges the store during a compile. So `made.Steps` equals the full fresh-compile charge, and the second instance pays exactly what the first did — not less. A module cannot run on without paying: the compile cost is identical whether it is paid by compiling or by `made.Steps`, and the run that follows is charged normally. `Kept()` proves this for every fuel from 1 to 400: the instance with kept code and the one without end at the same place and with the same fuel left.

## The bytes are counted, and the Module holds one copy (question 3)

Both paths charge the code to the instance's own store: the fresh compile does `store.Take(bytes)` (`Compiler.cs`), the reuse does `Take(made.Code.Length * 8L, "code")` (`Interpreter.cs`). So a memory limit stays a limit for every instance even though the bytes are physically one shared array — a thousand instances each pay for the code, and the limit holds per store. Within one store there is no sharing at all (successive instances get different numbers), so nothing escapes a single store's limit. What the `Module` holds for ever is one `KeptCode` — the `Sees` and one `FunctionCode` per function, for the last store shape seen; it is replaced, not grown, when the numbers change. `Kept()` checks `first.Store.BytesUsed == second.Store.BytesUsed`, and that the second instance allocates under a quarter of the first ("code that is there is not made again").

## The lines taken out (question 4)

The one that mattered for components is already restored: `5870abe6e` removed `Execution.Runs`, and the author put it back under `#if WASM_COMPONENTS` (`Pause.cs`), where a store can hold several running executions at once and the per-store `nesting` counter is not enough. The author owns that one. I looked at the rest, for calls, stacks, fuel and jumps in the standard build:

- **`Runs` in the standard build.** In one store `x.Runs` was true exactly while `x` executed, which is exactly while that store's `nesting > 0`. The removed re-entrancy guard (`if (x.Runs) Fail.State(…)`) is replaced by `if (nesting > 0) Fail.State(…)` at the top of `Go`, which catches a host callback trying to start any call, the same one or another. Sound.
- **The `far` register guards** (`e06863a78`, `Cells.cs`: `if (register < Cell.FarEnd)` without `far &&`). `far` is set in `Push` the moment `L + n > Cell.Far - 2`, which is below `FarEnd`. So any register at or past `FarEnd` means `far` was set when that register was pushed, before `In`/`To` ever use it — the `far &&` was redundant. `test/Branches/cells.txt` locks that the cells are identical on both sides of the edge.
- **The early `break` at 50,000 variables** (`Compiler.cs`). Removing it only lets the count finish before the same `Fail.Limit` fires; the loop is bounded by the function's declared locals, i.e. by the file.
- **`Rare` reading a second cell** (`Interpreter.cs`). Gated to `!WASM_NO_SIMD || !WASM_NO_GC`; only vectors and objects have that cell. No change in a build that has them.

## What a later change must keep

The feature is safe only while **the sole object ever baked into a `FunctionCode` is a `Region`'s `Tag`, and the sole store-internal address is the waiter, and both set `alone`.** Any new instruction that bakes another per-instance object, or a store function's address that is not in `sees`, must set `alone` — or that store value must join `sees`. A change that adds to `sees` must also add the matching planted fault, the way the existing ones map one-to-one to the slots they guard. Nothing found here needs a repair; the note exists so the next change does not quietly break the rule.
