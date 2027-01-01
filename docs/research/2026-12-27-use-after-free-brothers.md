# Use-after-free: the brothers of the joined-module re-entry

Attack round against the newest core, commit 87aa117a7. The target is a whole
class of fault, named by one member found on 27 December and fixed in
84da4d9f7.

## The archetype

84da4d9f7: a module that may join others (holds `Joiner`) called a C#
function that let its own joined module go. `Joiner.Settle` decided "nobody
stands in this module any more" by looking at the frames of calls that
**wait** — and the call that **runs** is in none of them, because its frame
is the live one the interpreter is driving, not a saved frame. So the running
module's code was dropped and its function numbers freed. The next joined
module of the same caller took those numbers. When the first call returned,
it went on in the **new** module's code, in the middle of an instruction,
where the constants are the attacker's. With the register code of the cells
branch a constant can name any function of the store, so this is arbitrary
cross-module control; the code of today lands in the wrong function too.

The shape, stated so it can be looked for elsewhere:

> Something is **taken away, its number reused, or its code or array
> replaced**, while a frame that still refers to it is on the stack. The
> guard that says "nobody stands there" has to count the frame that **runs**,
> not only the frames that **wait**; and a thing that was half made and then
> failed is let go by the same rule, because its start may already have left
> a frame behind.

The fix made the running instance count (`one.Made == caller` in
`Store.Runs`) and routed a failed instantiation through the same release
(`Go`), not a bare `store.Part`.

## Method

Each guard below was read, then **probed**: the guard was weakened or removed
in a throwaway build and `test/Safety` was run (`callbacks` part, the one that
carries the lifetime suites — States, Shared, Thrown, Grows, Pauses, Joins,
NewCode). Build ticks are the object build, `WASM_SIGNATURES;WASM_PROPOSALS`
(GC and typed references on), the same `plant.py objects` uses.

A guard whose removal makes a test say `WRONG` is **load-bearing and tested**.
A guard whose removal leaves every test green is a **gap**: the rule holds in
the code but nothing proves it, so a later edit could break it silently. The
clean baseline is 333 tests, 0 wrong (334 with the test this round adds).

## The table

Who holds the number, who may give it anew, and what says nobody stands in it
when it is reused. "Where" is the release/reuse site; "Test" is the planted
fault that fails when the guard goes.

| Site | The number / thing | Who may give it anew | What says nobody stands there | Where | Test |
|---|---|---|---|---|---|
| **Joiner** (the archetype) | a joined module's function numbers (`Function.Address` slots), freed into `caller.Free(typeId)` | `Part` returns them; the next joined module of the same caller+type takes them | `Runs(one, caller)`: the **running** instance (`one.Made == caller`), `nesting > 1`, waiting `frames`, `apart[]` paused frames, `stacks[]`; `Settle`/`Go` free only when `!Runs`. A **failed** start frees by the same rule (`Go`), because its start may hold a stack | `Joiner.cs:205` (Runs), `:143` (Settle), `:119` (Go), `:130`/`:246` (Part) | faults `a joined module goes while C# stands between its calls`, `… of another caller`, `… is let go twice`, `a start function that fails` |
| **Collect — arguments path** | externref handles in `Stack[0..at+n]` | a collection reuses swept outside slots | runs only at the outermost call (`crowded && nesting == 0`) and marks the whole live stack `Stack[0..at+n]` | `Store.cs:400` | fault `references to C# objects are not collected at a call` |
| **Collect — inside a C# call** | externref handles the call **carries as arguments**, at `[at, at+params)` | a collection reuses swept outside slots | the marked range reaches `end = at + max(params, results)`, i.e. **past** the caller's registers and over the arguments the collection is about to hand the C# function | `Store.cs:442` | **new** fault `the collection at a call does not reach the reference the call carries` + test `a collection at a call keeps the reference the call got` |
| **Memory grown mid-call** | the cached `m` (the `int[][]` `Words`), replaced by `Array.Resize` on grow | any grow — here, by a called module or a C# callback | the loop re-reads `m = f.Home.Main.Words` after `memory.grow`, after a call returns (Resume), and after a C# call returns | `Interpreter.cs:730`, `:340`/`:410`, `:445` | faults `a memory that grew is not looked at again`, `the memory of the other module stays after a call`; `:445` crashes a `callbacks` test when removed |
| **Table grown mid-call** | the `Items` array | `table.grow` (`Array.Resize`) | table ops re-fetch `home.Table(x).Items` each op; nothing is cached across a call | `Interpreter.cs:212` (grow), `:64`/`:216`/`:226` | the random differential (grow then use) |
| **Function compiled at first call** | `Function.Code`, null → compiled | — (the number is not reused) | compilation is pure C# — it reads the bytes and writes `Code`, runs no module code, so it cannot be re-entered; a failed compile leaves `Code` null and retries, it does not hand the number on | `Interpreter.cs:83`‑`104`, `:323` | `NewCode()` + the differential |
| **Stacks ended while resumed** | a continuation's slot in `all[]` | `Remove` frees the slot; a new stack takes it | `End` traps when `IsOpen` (“the stack runs”); `IsOpen` ⟺ its frames are live on `Stack`; a suspended one has them copied out by `Cut`. `Stop` skips `IsOpen` ones; `Lost` acts only on frames already gone | `Stacks.cs:188` (End), `:289` (Stop), `:277` (Remove), `:369` (Lost) | faults `a stack runs in itself`, `the stack runs` |
| **Execution.Stop from a C# function** | the on-stack execution | `Leave` frees it | Stop of the live one throws when `nesting > 0 || x.Runs`; an **apart** (off-stack) execution stops without the throw, because no live frame is in it | `Pause.cs:490`‑`495` | `a call that stops itself` (verified: removing the guard → WRONG) |
| **Go / resume from a callback** | another execution of the store | — | `Go` throws when `nesting > 0`: a C# function a module called may not drive another call | `Pause.cs:339`‑`341` | fault `a C# function that a module called cannot go on` (nesting `> 0` → `> 1`) |
| **Restore / Save / instantiate while running** | the store's memory, globals, tables | — | `Store.Idle()` throws on `nesting > 0`, `stackCount > 0`, or a paused/apart call; a callback runs at `nesting > 0`, so it is refused | `Store.cs:172`; `Snapshot.cs:29`/`:89`; `Instance.cs:313`/`:333` | fault `an instance is saved while it runs` (nesting `> 0` → `> 1`) |
| **Instance.Dispose from a callback** | the browser guest of the instance | — | browser `Dispose` calls `Store.Idle()` (refused under `nesting > 0`); the non-browser `Dispose` frees nothing; `Store` has no `Dispose` (it lives as long as the C# object) | `Browser.cs:100`‑`104` | the `Idle` fault, in the browser build |
| **A paused call where another runs** | a paused execution's registers | — | the bookkeeping keeps a paused call off a slot another call runs in (`!y.Runs`) | `Pause.cs` | fault `a paused call stays where another one runs` (`!y.Runs` → `y.Runs`) |
| **Exception through modules** | the in-flight `Thrown` (and any externref it carries) | a collection reuses slots | a dedicated collect keeps the thrown value (`Collect(Thrown, used)`); `Heap.Collect` preserves `outside[i] is Thrown`/`Suspended`; the `when` filter keeps it to its own store | `Exceptions.cs:270`; `Heap.cs:602`/`:683`; `Store.cs` when-filter | faults `an exception of another store` (×2) |
| **Services / Loader re-entry** | — | — | no release or reuse site: `Loader` only parses bytes into a `Module`; `Services.Start` is an entry API, not reachable from a running module's callback; the host functions `Services` adds touch files, memory and fuel only | `Loader.cs`, `Services.cs` | n/a — nothing to break |

## What the round found

> **2027-01-01: two were missed,** both only with `WASM_SWITCHING`. A continuation that stands still is in none of the lists that `Runs` looked through, so a joined module could go under it, and the call went on in the code of the next one. And `Instance.Link`, which throws code away too, asked for stacks and paused calls and not for continuations. `Store.Stands` answers both now, and `faults-switching.txt` has them. The table above looked for who frees a number, and `Link` frees code under a number that stays.

**No new fault.** Every brother of the archetype is already guarded, and each
guard counts the running frame the way the fix taught `Joiner.Runs` to: the
callback guards all turn on `nesting > 0` (Stop, Go, Idle, Dispose), the stack
guard on `IsOpen`, the collector on the live range `Stack[0..top]`, and the
array caches are all re-read after any call. The engine holds the rule the fix
stated, everywhere it was looked for.

**One gap in coverage, now closed.** The collection that runs *inside* a C#
call (`Store.cs:442`, `Collect(end)`) had no test. Its sibling — the
collection on the way *into* a call from idle (`Store.cs:400`,
`Collect(at + n)`) — does (`references to C# objects are not collected at a
call`). The in-call one is the one that matters for this class: it fires while
a module stands on the stack and is about to hand references to a C# function,
so its marked range must reach over those arguments. The range is
`end = at + max(params, results)`; shortening it to `at` drops the call's own
arguments.

Probe: with `Collect(end)` shortened to `Collect(at)`, all 333 existing tests
stayed green — the range was untested. A test was added that exposes it
deterministically:

- A module `relay()` does `call mark; call churn; call grab`. `mark` (a C#
  import) returns a reference to a marker object and leaves it as the one live
  operand. `churn` (a C# import) makes four thousand held references, which
  grows the collector's outside list and leaves the store **crowded**, so the
  next call into C# collects first. `grab` then receives the marker as its one
  argument; the collection at `grab`'s entry must keep it.
- With the full range the marker survives and `grab` finds it (`relay()` is
  1). With the range stopped at `at`, the marker — whose only root is that
  argument — is swept, and `grab` reads a reference whose object is gone
  (`relay()` is 0).

Forcing the collection needed the `churn` step: `crowded` is adaptive (a
collection that keeps more than half the list grows it and clears `crowded`
instead of staying armed, `Heap.cs:700`), so holding references from C# before
the call does not keep it armed through the outer arguments-path collection.
Growing the list from inside the call, between `mark` and `grab`, arms it
again right where the test needs it.

The new test is `Collects()` in `test/Safety/Program.cs` (run from
`Callbacks()`, GC build only) and the planted fault
`the collection at a call does not reach the reference the call carries` in
`test/Faults/faults-objects.txt`.

## Verdict

The joined-module re-entry was one gap in a rule the rest of the engine keeps.
Reading every sibling site against that rule found no second instance: the
running frame is counted, failed and half-made things free by the same rule,
and replaced arrays are re-read. The only thing missing was a **test** for the
in-call collection's range, which is now present. `test/Safety`'s `callbacks`
part ends at 334 tests, 0 wrong.
