# The collector from the side of the game: pauses, stacks, snapshots, and other runtimes

2026-12-27, follow-up to [the first attack](2026-12-27-lowered-heap-attack.md), on the merged core at commit “docs(csharp-wasm-core): merge where the collector's time slice stands” (2026-12-27, not in this repository). The first report left three doors open; this one walks through them. The question each time is the same: can anything but a `WasmTrap` come out of a collection?

**No new fault.** The one escape the static read could name — a null register array met with a non-zero size, which would be a `NullReferenceException` past `Clean`'s `IndexOutOfRangeException` catch — is not reachable through the game's calls, by proof and by 3,000 randomised orderings. The cross-runtime door is the one still ajar: the whole trap rests on the runtime throwing `IndexOutOfRangeException` for a bad array access, which Mono does but an IL2CPP WebGL build with checks off may not. That is the one thing to verify on the editor's machine.

## 1. The null register array, through Begin / Run / Stop / Snapshot / Restore

`RegistersOf` hands `Clean` the registers of every live frame — the main `Stack`, each paused call in `apart`, and each `Stacks` continuation — so their contents can be read as roots. `Clean` reads `registers[k]` for `k < size`. If a source ever returned a null array with a size above zero, that read would be a `NullReferenceException`, which the `IndexOutOfRangeException` catch does not hold.

It does not happen, because a register array and its size are always set together:

- **A paused call** (`apart`) gets both in `MakeRoom`: `y.Size = top - y.At` and, in the same breath, `y.Registers = new long[y.Size]` before the copy. While it sits in `apart` nothing nulls its registers; `Forget` (which does null them) runs only on a finishing call, which has already been taken out of `apart` by `Together`.
- **A suspended continuation** gets both in `Cut`: `c.Size = end - at`, then `c.Registers = new long[c.Size]`. A stopped one is pulled out of the store's `stacks` list by `store.Remove` the moment it stops (a swap-remove), so a collection never iterates it.
- **Snapshot / Restore** cannot inject a half-built state: `Save` and `Restore` both demand `Store.Idle()` (no paused call, no running module), `Save` refuses a state that holds a game object at all, and `Restore` rebuilds memory, globals and tables — not the `stacks` list. A collection after a restore walks only the fresh main `Stack`.

The `WASM_LOWERED` tick set leaves `WASM_SWITCHING` off, so the one other place that nulls a continuation's registers (`Switching.cs`) is not even compiled in.

A note on the two marks: the store's own mark for host references (`Stacks` mark) guards each continuation with `one.Owner != 0 && !one.IsOpen` before it reads the registers, while `RegistersOf` has no `Owner` guard and reads every suspended one. So `RegistersOf` is the *more* exposed of the two — and it still holds, because the exposure it adds is to dead-but-not-yet-removed continuations, and a stopped continuation is removed from the list at once rather than left in it with its registers nulled.

**Measured.** A driver builds an objects (heap) instance and a values (game) instance on one store, then runs 8–32 randomised operations per seed: `keep`/`churn`/`wide`/`collect` on the heap, `in_stack`/`in_variable`/`values`/`clear` on the game, `Begin`+`Run` to pause a call of either and leave it live across later collections, `Run` to finish a paused one, `Save`+`Restore` of the heap, `forget` — with the fuel limit set to a fresh random value (as low as 100) before each, so a collection is cut off anywhere, and a full collection forced after every operation. **3,000 seeds: only `WasmTrap` escaped — no `NullReferenceException`, no other exception, no crash, no hang** (a longer 12,000-seed run was underway at the time of writing). This is on top of the core's own `Paused`, `Given` and `Rest` scenarios, which already collect over a standing stack, a half-filled array, a paused page allocation and calls taken by turns, and are green.

## 2. Two modules on one memory

Not constructible for translated modules in the way the phrase first suggests: a `tools/lower` module **defines** its own linear memory and exports it (`(memory 22)`), it does not import one, so two of them cannot be instantiated over a single shared linear memory — each collection reads and writes only its own module's memory, with its own `at`/`heap`.

What two modules *do* share, when they live in one store, is the store's `stacks` and `apart` lists. So a collection by module A reads, as possible roots, the register values of module B's paused calls and continuations. Those are B's numbers, read against A's heap: a value only marks in A if `(uint)x - heap < top << 14` and `IsObject` finds a cell of A's at that place. A coincidental hit marks a cell that is already A's to mark or conservatively keeps a dead cell of A one collection longer; it never writes outside A's mark bitmap, which `Clean` clears and rebuilds each time, and it never changes a value (the differential against V8 would show it if it did). The 3,000-ordering driver runs exactly this two-instances-one-store shape throughout, with paused calls on both sides, and stays clean.

## 3. The same seeds on another runtime (IL2CPP, and as for WebGL)

The first report's "a misaligned `heap` makes `Array.Clear` run off the page, but `Array.Clear` throws `IndexOutOfRangeException`, which the catch holds" was measured on .NET only. The whole collector leans on this: `Memory.At` reads a word as `m[e >> 16][…]`, and a piece index past the memory is caught only because the array access throws. If another runtime throws a different type, or does not throw at all, a hostile `heap` is no longer a clean trap.

**Measured on Mono** (the runtime Unity's editor uses), against .NET 10:

| operation | .NET 10 | Mono |
|---|---|---|
| `Array.Clear(int[16384], 16321, 64)` (off the page) | `IndexOutOfRangeException` | `IndexOutOfRangeException` |
| `Array.Clear` with a negative start | `IndexOutOfRangeException` | `IndexOutOfRangeException` |
| `q[20000]` / `q[-1]` (a bad `ldelem`) | `IndexOutOfRangeException` | `IndexOutOfRangeException` |

So on Mono the misaligned-`heap` `Array.Clear` and every out-of-range word read trap exactly as on .NET — the catch holds, and the editor is covered. (`Array.Resize` to a huge length differs — `OutOfMemoryException` on .NET, no throw on Mono — but `Clean` never reaches a huge resize: it grows `toFollow` only by doubling, and only after a fuel-memory `Take` that traps first.)

**Not covered here, and the one thing left to verify:** IL2CPP itself, and above all an IL2CPP build **with exceptions off**, as a WebGL player is built when a game leaves "Enable Exceptions" at its default. The collector's safety is the runtime turning a bad array access into a throwable `IndexOutOfRangeException`; a build that omits bounds checks would, on the same hostile `heap`, either read and write out of the piece array (silent corruption of C#'s own heap) or abort — neither of which is a `WasmTrap`. Mono agreeing is good evidence but not this case. The seeds of the first report's fuzz and this one's orderings should be run through `test/il2cpp.sh` on the editor's machine, once with checks on and once as `CHECKS=off` (the `web` shape), and the outcome of a hostile `heap` under checks-off confirmed to be a trap or, if it is not, the `heap` validated at the top of `Clean` rather than left to the array access.

**Resolved on an x64 Linux IL2CPP build** (`test/il2cpp.sh lower`, Unity 6000.0.85f1's own il2cpp, libil2cpp, clang/lld), run twice — once as built, once `CHECKS=off`:

| run | collector differential | hostile seeds |
|---|---|---|
| checks on (default) | 26088 / 26088 / 26090 right, **0 wrong** | 4080 calls, 1519 with a result, **0 wrong** |
| `CHECKS=off` (the WebGL shape) | the same, **0 wrong** | 4080 calls, 1519 with a result, **0 wrong** |

The hostile `heap` traps under IL2CPP with the array checks off exactly as on .NET and Mono: `Checks.cs` asks il2cpp to keep the array checks for the whole assembly whatever the player's "Enable Exceptions" is, so the catch in `Clean` still holds, and no silent out-of-piece read or write appears. The collector differential and the full seed set agree with V8 on both runs. The open item is closed; nothing needs validating at the top of `Clean`.

(One difference showed on both runs, outside the collector: the `numbers` test of `test/Languages` prints 54 doubles with a last decimal digit that .NET and il2cpp round differently — the stored bits are identical, only the shortest decimal string differs. It is a `double`-to-string formatting difference in that test, not in the engine, and it is the same with checks on and off.)
