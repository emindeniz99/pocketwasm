# Attacking the browser's engine: can a module run without a counting counter?

2026-12-26, on the browser engine at 87259bfbe (`src/PocketWasm/Counter.cs`, `Browser.cs`, `Glue.cs`, the `.jslib`). A module given to V8 or JavaScriptCore runs at the browser's speed; `Counter.Write` first rewrites it so it pays for its steps, because the browser has no fuel of its own. The question above all: **can a module ever run there without its counter, or with one that does not count?** And beside it: the memory of C#, and whether every result matches the interpreter.

**The counter is sound by construction, and the empirical runs bear it out. One real fault: a module the validator would reject makes `Counter.Write` throw and end the whole process, instead of refusing — reachable on a build without the validator. It is the worst thing here and it is first.**

**Repaired the same day (1a47bad14, one commit after the one attacked): the module is refused.** Tried again after the repair with seeds 1, 201, 202 and 203, now of 1,000 and 2,000 random modules of each kind and 57,000 damaged ones: 0 wrong. One detail below is not so: only the **start** gets to the counter. The module's reader refuses an export of something that is not there in each build, also without the validator, and has done so since the first version.

## Worst first: the counter crashes the process on a malformed module

`Counter.Write` is contracted to return the rewritten bytes, or `null` and a reason; the caller (`Browser.Use`, and the test's `Look`) handles only those two. On a module whose **export or start names a function, variable or table that is not there**, `Counter.Named` does `isThere[one.At]` with `one.At` past the end of the array and throws `IndexOutOfRangeException`. Nothing catches it: the process ends with SIGABRT (exit 134).

- **Deterministic repro:** a 72-byte module that exports a global, a function and has a start; change one byte — the exported function's index — to one that is not there, and `Counter.Write` throws. (`test/Browser/Program.cs` now has this as `Malformed()`, three fixed cases run before the fuzz; it reports the fault rather than aborting.)
- **How it is reached in a real game:** `new Module(bytes)` validates first and would reject such a module, so the normal path is safe. But `new Module(bytes, false)` is a public constructor, and **`WASM_NO_VALIDATOR` is a real build** in which `new Module(bytes)` does not validate at all. On that build a game that hands a malformed module to `Browser.Use` crashes, where the interpreter would trap. This breaks the rule that a module ends in a `WasmTrap` and in nothing else (`AGENTS.md`, rule 4).
- **Why it was not seen:** the feature's own `damaged` fuzz (no validator, on purpose) hits it — but only on some seeds (201 was clean; **202 and 203 aborted**), and an abort is not a `WRONG` line, so a run on the default seed 1 looks green. `Look` called `Counter.Write` without a `catch`, so a throw ended the run instead of being reported. Both are now fixed in the test: `Look` turns any throw from the counter into a `WRONG`, and `Malformed()` makes the fault deterministic.
- **The repair** (for the engine session, not done here): `Counter.Named` and the start handling must check each export/start index against the length of its array and refuse with a reason, as the rest of `Counter` already does for what it cannot take.

Until the engine is repaired, `test/Browser/run.sh` reports `the counter threw on a start that is not there instead of refusing` and exits non-zero.

## The counter is otherwise sound by construction

Every way a module can run forever passes a point that pays and traps when the steps run out:

- A **`loop`** gets a `Look` at its head (pay, and end the module when nothing is left). Every backward branch — `br`, `br_if`, `br_table`, `br_on_null`, `br_on_non_null`, `br_on_cast` — can only target a `loop` label, so it re-enters that head and pays each round.
- Every **function that calls or loops** (not "plain") gets the same `Look` at its entry. So a cycle through calls — ordinary recursion, `call_indirect`/`call_ref`, and the tail calls `return_call`/`return_call_indirect`/`return_call_ref` that reuse the stack and have no loop block — pays and traps on each entry. A tail-call loop was the one case that a mere subtract (no check) would miss; the entry is a `Look`, not a subtract, so it traps.
- A **plain** function — no call, no loop, no throw, no grow, no bulk op — cannot cycle, so it is free up to a small size and its caller pays. Nothing that can loop is ever free.
- **What takes long for its length pays for its length:** `memory.fill`/`copy`/`init`, `table.fill`/`copy`/`init`, and `memory.grow` (steps and the byte limit). Bulk operations on GC arrays (`array.fill`/`array.copy`) are not charged, but they are **unreachable**: a module that makes a GC array uses `array.new`/`struct.new`, which the counter refuses ("no browser lets anybody limit" that memory), and one that receives a reference goes to the interpreter.
  > **2027-01-01: that was wrong,** a security review showed it. An array can also come out of a constant: of a variable, of a table, of a segment of elements. `array.fill` on one of 100,000,000 bytes then took 64 ms in Node for 11 steps, so 20 million steps were a day. Now a module whose constants make objects is refused as one whose code does, and the four instructions for whole arrays are refused too.
  > The same review found what an exception can hold. It may have 1,000 values, or the exception before it, and a variable kept the last of such a chain: 791 MB in Node that nobody counted, for 20 million steps. Now no exception holds another one, none has more than 16 values, and no variable of the module keeps one. What is left is what the browser's stack has room for, some 100,000 in the variables of functions, of 0.8 KB each at most.
  > **Later that day, measured:** a second look found more than that. With 1,000 variables in a function and 16 vectors in each exception, 119,000 of them kept 122.6 MB in V8 (Node 22, a module with the counter in it, as deep as the stack goes), 1,080 bytes each. So no exception has a vector or more than 4 values any more. The worst is 21.1 MB then: 120,000 with four numbers of 64 bits. One number is 8 to 10 MB. Firefox and Safari were not measured.
- **What it cannot size, it refuses.** An unknown opcode, an over-long immediate, a second memory, a shared table across modules — all send the module to the interpreter rather than risk a hidden loop. A module cannot name the two counter globals: they are appended at indices it never sees, and `Counters()` proves a module that tries is refused.

### The empirical runs (no browser: the interpreter runs the rewritten module and counts for itself)

`test/Browser/run.sh`, which rewrites each module and runs it on the interpreter, checking it stops within the bound its counter allows:

| modules | taken | stopped by the counter | wrong |
|---|---|---|---|
| 62 "do-not-end" attacks (every loop form above) | 39 | 120 of 120 attacks | 0 |
| 2,547 official 3.0 | 1,613 | 141 | 0 |
| ~40,000 random (seeds 101–105 × 3,000) | all | thousands | **0** |
| ~24,000 random + ~480,000 damaged (seeds 201–203 × 4,000 ×20) | — | thousands | 0 soundness (1 is the crash above) |

No module ran past its counter's bound. The refused classes (extra memories, 64-bit memory, vectors in/out, references, GC objects, imported tables/globals/tags) all went to the interpreter, as intended.

## In the real browser (Chromium, emscripten + V8, il2cpp's checks off)

`test/Browser/web.sh`, the actual WebGL build in Chromium:

- **What a game does** matched the interpreter line for line: `compare` 50 right, 0 wrong; `edge` 4 right, 0 wrong.
- **The 124-memory limit** showed itself: Chromium gave 123 instances and then refused more with an out-of-memory it reports as a trap — a game with one module per enemy must dispose old ones, as the design says.
- **Deep recursion** ended as a trap: 32,433 calls of C# before the stack ended, three times, no crash.
- **The official tests and thousands of random modules** against V8 of Node ran in a separate Chromium pass; the no-browser pass below puts the same modules through the rewriter and the interpreter and finds 0 wrong, and the design's own measured run (Chromium, 255 files) had 60,151 right with the wrong ones all down to a memory shared between two modules, which a game leaves to the interpreter.

`jsc` (Safari's engine) is not installed in this container, so it was not run; the feature's own `known-jsc.txt` records its two extra differences (it hands back a fresh object where the standard wants the same one).

## What a team should fear, and where it stands

| Fear | Where it stands |
|---|---|
| a loop that does not pay (`br_table`, `br_on_*`, tail calls, indirect calls, `try_table`, the start function) | each passes a `Look` that traps; every form is an attack module that `run.sh` stops |
| a bulk op that costs one step for O(n) work | charged by length; GC array bulk ops are unreachable |
| a module that lies about the counter, or a name of the glue's | the counters are appended out of the module's reach; `Counters()` holds |
| a malformed module | **the crash above** — the one hole, in a build without the validator |
| the memory of C#, an instance after Dispose, 124 memories, C# exceptions through the module | memory is copied, not shared; the 124-memory limit traps cleanly; exceptions pass through and come back; all matched the interpreter in Chromium |

## Not covered here

`jsc` (not installed). Pausing a call (`Begin`/`RunFor`) and saved states — the design says the browser does not do these yet. Joined modules and shared memories — refused, sent to the interpreter. A real phone; this is the emscripten build in Chromium on a PC.
