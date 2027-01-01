# PocketWasm, security review before 0.1.0

Commit f4b4a948, reviewed on 2027-01-01.

> As it came to the maintainer, but for one sentence that said it was private. The proofs that it names are not here; each repair has a test of its own in this repository. [What became of each finding](../2027-01-01-security-review.md).

## The answer

**Can a module, a component or a script do more than its limits and its imports allow? Yes, in some parts. Not in the core as it is built by default, as far as two reviews could find.**

- **The core, default build** (validator, compiler, main loop, memory, collector, pause, saved state): no way out found. No unchecked index or register, no overflow in a bounds check, and nothing that the validator takes and the standard refuses. Both reviews compared random and damaged modules with V8, several hundred thousand in all. What is left there is one wrong result and a few exceptions of the wrong kind (15 and the table of small ones).
- **Components** (`WASM_COMPONENTS`): yes. A stranger's file of 246 bytes ends the process, one of 448 bytes makes each step of fuel 10,000 times as long, so fuel no longer limits time, and one of 645 bytes holds far more memory than `Limits.Bytes` (1, 2, 3).
- **The browser way** (`WASM_BROWSER`, off by default): yes, both in time and in memory (5, 6).
- **Files from a server:** no old, swapped or half written file got past a signature check of the core. But a file can freeze the game before its signature is looked at (7), a saved start can come from another module (8), and the second signature format signs the wrong name (13).
- **The demo on Cloudflare:** a visitor can pass `STEPS` by a factor of thousands (4). Nobody found a way to another visitor's data.
- **The workflows:** no way found from a pull request or an input to a secret or a write token.

**Before 0.1.0 I would repair 1, 2, 3 and 7**, and 4 before the demo stays on the paid plan. 5 and 6 can wait if `WASM_BROWSER` is marked as not for strangers' modules.

## How to read it

- Two reviews of five areas each, one by Fable and one by Opus, which did not see each other. Then somebody who had not found it, of the other model wherever only one model had found it, tried to disprove each finding. None was refuted. A good third got a lower severity, and one a higher one (3b). Where it matters, the finding says so.
- **Found by** names the review. **Second look** says what became of it.
- I then ran the proofs of all 15 once more, against a clean clone, and they gave what is quoted here. Left out of that third run: 1 with `wasi2http.wasm` and with 40 components, 4 through Node, 5 in its first step (`Counter.Write`), 11b, and lines 2 and 3 of the table in 15.
- Times are of .NET 10 on x64. Nothing ran on IL2CPP, in Unity, in a real browser or in workerd. Some of it ran on Mono 6.8, where said.
- `proofs/README.md` has a command for each. Repairs marked *tested* were tried in a copy against the proof, not against your whole test suite.

| # | Severity | What | Build | Found by |
|---|---|---|---|---|
| 1 | high | A component ends the process, or freezes it | `WASM_COMPONENTS` | Fable, made larger by Opus |
| 2 | high | Comparing stream types costs no fuel | `WASM_COMPONENTS` | Opus |
| 3 | high | Memory of waiting async calls is not counted | `WASM_COMPONENTS` | Opus |
| 4 | high, demo only | An event's work that `STEPS` does not see | the Worker, `tools/scripts` | both, each another half |
| 5 | high, where on | The counter misses arrays from constants and chains of exceptions | `WASM_BROWSER` | Opus |
| 6 | high, where on | The browser glue writes behind a replaced array | `WASM_BROWSER`, shared store | Fable |
| 7 | medium | A small file freezes the game before its signature is checked | default, Unity | Opus |
| 8 | medium | A saved start of one module is taken for another | default, Full | both |
| 9 | medium | A component takes functions out of the game's shared imports | `WASM_COMPONENTS` | Opus |
| 10 | medium | `wasi:keyvalue` keeps old values that no limit counts | who adds `WasiKeyValue` | Opus |
| 11 | medium | Work on names that nobody pays | `WASM_COMPONENTS`; Mono | Opus |
| 12 | medium | Scripts reach hidden and private members | `[Guest]` classes | Opus |
| 13 | medium | `plugins/signatures` signs a name that the module wrote | `StandardSignature` | both |
| 14 | medium, where on | A joined module's code goes while a continuation stands in it | `WASM_SWITCHING` | both |
| 15 | low to medium | Exceptions that are no `WasmTrap` | several | both |

---

## 1. A component ends the process, or freezes it for hours

- **Severity:** high. **Attacker:** whoever writes a component file. It passes the check.
- **Where:** `src/PocketWasm.Components/Tasks.cs:369` (`Settle`) and `:375-389` (`Helper`).
- **What happens:** a thread that waits for a synchronous callee gets a `Ready` that calls `Helper`, and `Helper` calls `Ready` of every waiting thread of that instance, which includes itself. Nothing counts the depth or the fuel.
- **Smallest input (a), 246 bytes,** with a host that gives `later` as `c => c.Later()`:

```wat
(component
  (import "later" (func $later))
  (core func $l (canon lower (func $later)))
  (core module $i (import "h" "l" (func)) (func (export "f") call 0))
  (core instance $a (instantiate $i (with "h" (instance (export "l" (func $l))))))
  (func $f (canon lift (core func $a "f")))
  (core func $lf (canon lower (func $f)))
  (core instance $b (instantiate $i (with "h" (instance (export "l" (func $lf))))))
  (func (export "run") (canon lift (core func $b "f"))))
```

  `Begin("run").Run(100000)` prints `Stack overflow` in `Tasks.Helper` / `Settle`, exit code 134. No `catch` sees it.
- **A usual host is enough:** something has to wait, and your shipped plugins do that. Shown with `wasi2.wasm` and `Services.Sleep` (671 bytes), and with `wasi2http.wasm` and one allowed host, without any function of the game.
- **(b) The same place without a component that calls itself:** two tasks go down a chain of N components. The work doubles with each one before a step is counted. 1,269 bytes (26 components): single slices `Run(100000)` of 0.8, 1.6, 3.3 and 6.8 s. 1,591 bytes (40 components): a slice of 29 s, still doubling when it was stopped.
- **Gain:** the app or server ends (.NET), or stands still whatever `Fuel` and slices say. On Mono 6.8 form (a) becomes a `WasmTrap` and the process lives; form (b) is as bad there. IL2CPP was not run. Converted components are not hit.
- **Repair, tested:** mark a thread that blocks in `Settle` (set after `Block`, cleared in `Wake`), and let `Helper(.., true)` pass over marked ones; `Pick` asks them anyway. Refusing calls that come back in is not enough: (b) stays.
- **Test:** both files, each in a process of its own; `Run(100000)` has to return in under a second.
- **How sure:** shown by running, three times. **Second look:** upheld and made larger: form (b), the shipped plugins, and the correction for Mono are from there. **Known:** new.

## 2. Comparing stream types costs no fuel

- **Severity:** high (time only). **Attacker:** whoever writes a component file.
- **Where:** `src/PocketWasm.Components/Streams.cs:258` (`End.Is` calls `CType.Same`), reached from `Builtins.cs:822`; the same in `Builtins.cs:644`.
- **Smallest input, 448 bytes** (`02-stream-types/attack.wasm`): a tuple of two tuples of two ..., 18 deep, written twice in the file. `stream.new` names the first, `stream.drop-readable` and `-writable` the second. The types are equal but not one object, so each drop walks some 500,000 nodes for 50 steps.
- **It printed:**

```text
control, one type (tuples)   : 316 bytes, Fuel 10000000: 0.033 s = 3 ns for a step
finder, tuples twice, 18 deep: 448 bytes, Fuel 100000: 3.085 s = 30849 ns for a step
records, names of 2000       : 136604 bytes, Fuel 20000: 8.166 s = 408291 ns for a step
default limits, finder's file: one call.RunFor(2) takes 650 ms
```

- **Gain:** each step costs 10,000 times as much, and more with long field names. With the default fuel that is some 90 hours (calculated). A slice of 2 ms takes 0.6 to 8 s, so a small fuel does not help either.
- **Repair, tested, both halves:** pay `type.Weight` before the walk, and make equal field names one object when the file is read, since a name counts as 1 whatever its length. Better still: make equal types one object.
- **Test:** this file with `Fuel = 100000` has to end in `TrapKind.Limit` within 0.1 s, and the same with names of 2,000 letters.
- **How sure:** shown by running, three times. **Second look:** upheld; the finder had said 800 times, and his repair was only the first half. **Known:** new.

## 3. Memory of waiting async calls is not counted

Two places, one cause: what a waiting or cancelled call holds in C# is not on the bill.

- **Severity:** high (a), medium (b). **Attacker:** whoever writes a component file.
- **(a) Borrowed handles.** `src/PocketWasm.Components/Values.cs:608` makes a `Loan` for each element of a `list<borrow<r>>`, and only the return of the callee frees them. `03-waiting-calls/borrowed`, 645 bytes, no imports: one handle stands 250,000 times in a list, and an `async` call takes the list to a callee that waits for an empty set. Each call holds 8 MB and is counted with 960 bytes:

```text
10 calls that wait, each with 250000 handles: C# holds 81975608 bytes more; Store.BytesUsed grew by 9600
default Limits (Bytes 256 MB): Store.BytesUsed 2 MB, C# holds 1433 MB more   (the heap of the process was capped from outside)
```

- **(b) Cancelled calls.** `src/PocketWasm.Components/Builtins.cs:681-703`, `:789-796`, `:1131-1138`: a cancel gives the bytes of the arguments back at once, but the engine's own waiting thread keeps them. `load(text of 100,000)`, `subtask.cancel`, `subtask.drop`, 4,000 times, with `Limits.Bytes` of 16 MB and a game that keeps nothing: **C# holds 765 MB, `Store.BytesUsed` 135 KB.** Without the cancel the store stops at 82 calls.
- **Gain:** the memory of the whole process, while the store reports 2 MB. On .NET with a capped heap it ended in a `WasmTrap` of the kind `Limit`. That a phone ends the app is likely and was not shown. The memory goes when the store goes.
- **Repair, tested:** (a) charge 40 bytes for each `Loan` and give them back in `Loan.End`. (b) Keep the bytes counted until `Done` comes. The price: a game has to answer cancelled calls too, which `docs/components.md` then has to say. `ConvertedComponent.cs:473` has the same for (b), by reading.
- **Test:** both, with `Limits.Bytes = 16 MB`: they have to end in `TrapKind.Limit`, and `GC.GetTotalMemory(true)` has to stay near the limit.
- **How sure:** shown by running, three times. **Second look:** (a) upheld; (b) raised from low: the finder had thought that only a careless game is open to it. **Known:** new.

## 4. The demo: an event's work that `STEPS` does not see

- **Severity:** high for the public demo on the paid plan, which `server.yml` sets up. On the free plan it costs nothing. In a game only with an event whose module a stranger wrote, which your signature stops. **Attacker:** any visitor, one `POST /`.
- **Where and what,** four ways with one cause:
  1. `tools/scripts/csharp/JzScript.cs:487-492`: `__jz_alloc` runs without `Paid()`, and each call gets the full fuel again. A module whose `__jz_alloc` counts to 49,000, and `visit` called with 1,000 texts `"é"`.
  2. `tools/scripts/check/Player.cs:229-239`: a `wait` pays 1,000 steps for each second and counts its timers only at its end.
  3. `JzScript.cs:438-485` (`Take`): a text that a call gives back is copied three times without a step.
  4. `JzScript.cs:57-75`: the start function of a module, and the types that are made for each import, are not counted and run again for each test.
- **It printed** (the .NET build of the same `Engine.cs`, `STEPS` 500,000):

```text
1. control, short texts: 6 ms, 2308 steps named          attack, 42 KB: 2963 ms, 2308 steps named
   the largest request, 231 to 288 KB: 15.7 to 15.9 s, status 200
2. counting timers, {"wait": 1e9}: some 41 to 78 million steps of 500,000
3. control: 3 ms, 11044 steps    a text of 1,000,000 letters, request of 288 bytes: 3683 ms, 7.6 GB made, 11044 steps
4. a start function at STEPS 20,000,000: 2383 ms, 0 steps named
```

- **Gain:** each request runs until Cloudflare's own CPU limit. With the settings of `server.yml` (1,000 ms) and 1,000 requests a minute that is some 29 dollars a day in each place of Cloudflare, where `docs/publish-server.md` says 1.50 (calculated from the prices on that page). No data, and no other visitor's request.
- **Repair:** `Paid()` around every entry into the module, `where` and the start function included; charge what one `Advance` took before the next begins; count the letters of results. And before each call lower the fuel to what is left of all steps: with `Paid()` alone one call still burned 98 million steps. *Tested in parts.* The step numbers of honest events change, so `check.mjs` needs new expected lines.
- **Test:** twins of `tools/server/test/hides.wat`, one with the loop in `__jz_alloc`, one in the start function, one with a timer that gives back a long text. Each has to say `take too many steps` within 3 s.
- **How sure:** shown by running in .NET and through `worker.mjs` in Node. The real `engine.wasm` could not be built here. **Second look:** all upheld. Way 1 kept high, way 2 and 3 called medium, way 4 low. **Known:** new; your report of 2026-12-31 closed two other ways of the same kind (`the-same-result-on-a-server.md:63`).

## 5. In the browser, the counter misses arrays from constants and chains of exceptions

- **Severity:** high (a), medium (b), only with `WASM_BROWSER` and with objects or exceptions in the build, as `unity/check.sh` builds it. Tiny is not open to it. **Attacker:** whoever writes a module that goes to `Browser.TryUse`.
- **(a)** `src/PocketWasm/Counter.cs:727-738`, `:386`, `:285`. The counter refuses `array.new` in code, and from that it follows that `array.fill`, `array.copy`, `array.init_data` and `array.init_elem` have nothing to work on. But the first value of a global can make an array:

```wat
(module (type $a (array (mut i8)))
  (global $g (ref $a) (array.new_default $a (i32.const 100000000)))
  (func (export "f") (param i32)
    (loop (array.fill $a (global.get $g) (i32.const 0) (i32.const 7) (i32.const 100000000))
          (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))))
```

  The counted module in Node: `64 ms and 11 steps a round; all 20000000 steps would take about 115338 s`. The interpreter stops the same module after some 25 ms.
- **(b)** `Counter.cs:315-318`: a tag with an `exnref` parameter chains exceptions, and a global keeps the last. Each call of 20 million steps left 791 MB in Node with 0 bytes counted. Chrome may take about half (not measured).
- **Gain:** the page hangs for a day, or its memory fills.
- **Repair, tested:** (a) refuse a module whose constants make objects, in globals, tables and element segments alike; as a second lock let the four pay for their length. (b) Take the size of each thrown exception from the counter of bytes.
- **Test:** both modules in `test/Browser/attacks`.
- **How sure:** the output of the real `Counter.Write`, run in Node 22. Not in Unity WebGL. **Second look:** upheld. Fable's own review had looked at objects in constants and called it right. **Known:** new, and it contradicts `docs/research/2026-12-26-browser-engine-attack.md:27`, which calls these instructions unreachable.

## 6. The browser glue keeps the address of a register array that the store replaces

- **Severity:** high where it applies: `WASM_BROWSER` in WebGL, and one store that holds an instance in the browser and another that is interpreted. Your samples give each component its own store, and with that it is far milder. **Attacker:** the author of the interpreted module.
- **Where:** `src/PocketWasm/Browser.cs:258` pins `store.Stack` once; `:337-345` uses that address at each call; `src/PocketWasm/Store.cs:207` replaces the array when more than 1,024 registers are needed.
- **Steps:** instance B goes to the browser. Module A of the same store calls itself 300 times. From then on B gets old arguments and its results are lost. When B is called at that depth, the glue reads and writes behind the old array:

```text
depth 300: pinned 5120 cells, now 12288; top is 6321: 9600 bytes behind its end, in the memory of the game
the real glue, in Node:  before: [ptr] = 1000   after: [ptr] = 1001
```

- **Gain:** a write into the game's memory at a place that the depth chooses. This is the one finding that leaves the arrays of .NET, which `how-it-works.md` rules out also for WebGL.
- **Repair:** pin again at each `Run` and after each `Back` when `store.Stack` is another array (not tested), or make the whole array at once in this build, as `WASM_COMPILED` does (tested, some 1 MB for each store).
- **Test:** in `test/Page`: a call of the browser's instance before, during and after 300 nested calls, compared with the interpreter.
- **How sure:** the condition and the glue's write shown by running, apart from each other, the glue on a memory that stands in for the game's. Not in a browser. **Second look:** upheld; the write was shown there. **Known:** new.

## 7. A small file freezes the game before its signature is looked at

- **Severity:** medium (availability only; the finder said high). **Attacker:** whoever makes the file or can change it on its way. No key is needed, also when the game set one.
- **Where:** `src/PocketWasm/Loader.cs:97`: `r.Name()` runs before `r.End` is set to the end of the section. Called from `unity/Components/WasmBehaviour.cs:452`, one line before the signature check.
- **Input:** the 8 bytes of the header, then again and again `00 03 LL MM HH`: a section of 3 bytes whose name claims to reach to the end of the file. The three bytes are chosen to be good UTF-8, and the last 20 KB are zeros (`Bad` in `07-15-loader-signature-stacks/Program.cs`).
- **It printed:** honest files 1 to 7 ms; bad ones of 64 KB 0.73 s, 128 KB 2.8 s, 256 KB 13.3 s. `new Module` refuses the same file in 2 ms.
- **Gain:** the game stands still at each start that loads the file. Fuel, limits and the timeout do not help. A new Unity project (Tiny) and `samples/live-game` both reach it. The default limit for a download, 64 MB, would allow some 57 hours (calculated).
- **Repair, tested:** two lines in `Loader.VersionOf`: `r.End = end;` before `r.Name()`, and `r.End = file.Length;` after `r.P = end;`. Then every case takes 0 to 2 ms.
- **Test:** the file of 256 KB has to be done in 50 ms.
- **How sure:** shown by running, three times, also through the real `WasmBehaviour` on your Unity stub, and on Mono. **Second look:** upheld. **Known:** new.

## 8. A saved start of one module is taken for another

- **Severity:** medium. It needs two modules under one saved-start path. **Attacker:** the author of a module that the game once ran there.
- **Where:** `src/PocketWasm/Snapshot.cs:67` and `:165`, `src/PocketWasm/Reader.cs:82-88`: the only tie is a sum of 32 bits. In Unity an empty File Name takes the last part of the address (`unity/Components/WasmSavedStart.cs:92-99`), so `.../alice/plugin.wasm` and `.../bob/plugin.wasm` share a file.
- **Input:** module A (72 bytes) pays the number at address 0, which is 1. Module B (63 bytes) has no imports, puts 999999 there and ends with 6 bytes that give it A's sum, found in 0.1 s.

```text
another module that is no twin: WasRestored False, module A paid 1
the twin: WasRestored True, module A paid 999999
```

- **Gain:** B chooses the memory, the globals and the table of A, and A then acts on them with A's imports. The other way round B reads what A saved.
- **Repair, tested:** the first 32 bytes of a SHA-512 in place of the sum, with a new number of the form; some 12 ms for `quickjs.wasm`. In Unity put the whole address into the default name.
- **Test:** this pair; `WasRestored` has to be false.
- **How sure:** shown by running by both reviews. **Second look:** upheld twice. **Known:** in part: `how-it-works.md` says that the sum finds damage and no attack. That a module can use it, against the promise in `SavedStart.cs:8`, is new.

## 9. A component takes functions out of the game's shared `ComponentImports`

- **Severity:** medium. **Attacker:** whoever writes a component that the game starts with the same `ComponentImports` as others, as the examples in `docs/components.md` do.
- **Where:** `src/PocketWasm.Components/ComponentInstance.cs:206-208` writes into the game's own list, whatever stood there.
- **Input, 47 bytes:** `(component (type (instance (export "say" (type (sub resource))))) (import "game:host/log@1.0.0" (instance (type 0))))`
- **It printed:** `before: the honest plugin said 5`, then the stranger starts in a store of its own, and after it `WasmTrap Unlinkable: unknown import: game:host/log@1.0.0#say`.
- **Gain:** every plugin that starts later and needs that function fails until the app starts again. Those that run already are not touched.
- **Repair, tested:** `Find` never writes into the list. A name that the game gave to something else ends in `Unlinkable`, and a resource without a name of the game belongs to the store.
- **Test:** the three lines above.
- **How sure:** shown by running. **Second look:** upheld. **Known:** new.

## 10. `wasi:keyvalue` keeps old values that no limit counts

- **Severity:** medium. **Attacker:** a component that got a bucket from `WasiKeyValue.AddTo`.
- **Where:** `plugins/components/host/WasiKeyValue.cs:214-221` (`cas.new`) and `:228` (a `swap` that fails): the handle holds the whole old value.
- **Input:** 10,000 times `set("k", 60,000 bytes)` and `cas.new`, no handle dropped (649 bytes, `10-keyvalue`).
- **It printed:** `MaxBytes 64000, Limits.Bytes 16 MB, Store.BytesUsed 1743 KB, C# holds 573 MB more`. With `set` alone, or with a drop: 0 MB.
- **Gain:** the memory of the process, until the store goes.
- **Repair:** keep a number that counts the changes of a key in place of the bytes. *Tested* for the memory, not for what `swap` and `current` then answer.
- **Test:** this one, with a look at `GC.GetTotalMemory(true)`.
- **How sure:** shown by running. **Second look:** upheld, the second place added. **Known:** new.

## 11. Work on names that nobody pays

- **Severity:** medium (a), low (b). **Attacker:** whoever writes a component (a) or a script (b).
- **(a)** `src/PocketWasm.Components/ComponentFile.cs:320-331`, paid at `Scope.cs:286` with one step for each import, whatever the length of its name. A module that imports a name of 196,608 letters, and 27,428 instances of 7 bytes each, in a file of 585 KB: **`new ComponentFile` takes 16.9 s.** With a name of one letter 0.04 s. There are no slices and no fuel in a constructor.
- **(b)** `src/PocketWasm.Guests/Packed.cs:439` and `plugins/components/host/ConvertedComponent.cs:615` use a plain `Dictionary` for names that a script chooses. On Mono 6.8 the hash of a text is the same in every process. A script of 1,088 letters made 20,000 names with one hash and took 4.1 s more, 40,000 took 17.4 s more, with the same steps. .NET is not open to it. For Unity it is an assumption.
- **Gain:** the thread stands still beside all limits.
- **Repair, tested:** (a) pay for the letters in `Links`; then the file ends in `Limit` after 0.7 s. Brothers by reading: `Scope.Links`, `CType.All`, `Scope.Make`. (b) `NameHash.Compare` at `Packed.cs:439`, and something like it in the converted class.
- **Test:** the file of 585 KB has to be refused or done in a second.
- **How sure:** (a) shown by running, (b) on Mono. **Second look:** upheld; the finder's own proof for (b) used a hash that Mono 6.8 does not have, and a right one was made there. **Known:** new. You repaired a brother in the core on 2026-12-31 (`plugins-that-ask.md:130`).

## 12. Scripts reach members that a class hides, also private ones

- **Severity:** medium. It needs a game with such a pair of classes. **Attacker:** a script or plugin that holds an object of the lower class.
- **Where:** `src/PocketWasm.Guests/Generator/Members.cs:88-128` and `Writer.cs:631`: the generated code says `this.Hit(v0)`, and C# takes the nearest member, not the one that guests were given.
- **Smallest input:** nothing looks odd in it.

```csharp
[Guest] public partial class Hero        { public string Hit(int a) => "for guests"; }
[Guest] public partial class Mage : Hero { private string Hit(long a) => "private"; }
```

  The script `mage.hit(1)` gives `private`. With `[GuestHidden] public new int Gold` in the lower class, scripts read and **write** the hidden field. The generator's own warning GUEST002 recommends that very mark.
- **Gain:** reads, writes and calls what `docs/guests.md:84` says no guest sees.
- **Repair, tested:** in `Writer.CallOf` always cast to the class that declares the member, for classes. And change the text of GUEST002.
- **Test:** these classes in `test/Guests`, for reading, writing and calling.
- **How sure:** shown by running. **Second look:** upheld; the private overload and the write are from there. **Known:** new.

## 13. `plugins/signatures` signs a name that the module wrote itself

- **Severity:** medium, only for users of `StandardSignature`. The core's format, `tools/sign.mjs` and `WasmBehaviour` are not affected. **Attacker:** the author of a module that your team signs, who can also bring the file to where another name is asked for. It also happens without one.
- **Where:** `plugins/signatures/sign.mjs:12-17` leaves an `about` that is there already; `plugins/signatures/StandardSignature.cs:79-91` takes the first.
- **Input:** any module with the section `00 0c 05 61 62 6f 75 74 04 73 68 6f 70 63` (`about`: shop, 99), signed with `node sign.mjs KEY minigame 3 in.wasm out.wasm`.
- **It printed:** `asked for minigame 3: refused`, `asked for shop 99: TAKEN`, and the `Loader` keeps it. Signing a file a second time keeps the old name and version, without a word.
- **Gain:** a signature for a name and a version that nobody signed for.
- **Repair, tested, both halves:** let `sign.mjs` take old `about` sections out as `tools/sign.mjs` does, and let `StandardSignature` refuse a second one.
- **Test:** sign a module that has an `about`; it has to be good for the new name only.
- **How sure:** shown by running by both reviews. **Second look:** upheld twice. **Known:** new.

## 14. A joined module's code goes while a continuation still stands in it

- **Severity:** medium, only with `WASM_SWITCHING` and a `Joiner`, and only when something in the store is not the attacker's. **Attacker:** a module that may join others.
- **Where:** `src/PocketWasm/Joiner.cs:205-240` (`Store.Runs`) looks at frames, paused calls and stacks, not at the `Suspended` in `Store.outside`.
- **Steps:** join M1, run a function of it until it suspends, `leave`, join M2 with a function of the same type, resume. The old call goes on in the code of M2 with the registers of M1, so a number becomes a reference.

```text
control, no leave: take was not called
with leave:        take got the reference -2147483648, which is: the secret object of the victim
```

- **Gain:** the types of references are gone inside the store: C# gets an object that the module never had.
- **Repair, tested:** let `Runs` also go through each `Suspended`, its `First` and its `Frames`, and pay for it.
- **Test:** the proof; `leave` has to keep the code.
- **How sure:** shown by running (Fable), found by reading (Opus). **Second look:** upheld, lowered from high. **Known:** new; the table in `use-after-free-brothers.md:55` lists the same places as the code and misses this one.

## 15. Exceptions that are no `WasmTrap`

- **Severity:** medium for the first line, low for the others. **Attacker:** whoever makes the file. A game that catches only `WasmTrap`, as `WasmTrap.cs:34` invites it to, does not catch these. `WasmBehaviour` catches all.

| Where | Input | What comes out |
|---|---|---|
| `src/PocketWasm.Components/Tasks.cs:511` | a component says that the game's `log` gives a `u32`; the game gives null (281 bytes) | `ArgumentException` |
| `plugins/components/host/WasiLogging.cs:40`, `WasiConfig.cs:24`, `WasiKeyValue.cs:175-256` | a component imports `log: func(level: u32)` | `InvalidCastException` |
| `plugins/components/host/ConvertedComponent.cs:1398`, `:924`, `:945` | a module that no converter made asks for a stream in its start function (140 bytes) | `NullReferenceException` |
| `src/PocketWasm/Signature.cs:20-25` | 92 bytes: a header, `00 D2 00 11 "signature.ed25519"` and 63 bytes; in the folder also at each `Loader.Find` | `ArgumentException` |
| `src/PocketWasm/Stacks.cs:289-299` | table 0 is `i31ref` and holds -1, then `stacks-1` `new(0, 0)` (91 bytes) | `IndexOutOfRangeException` |

- The last one does more in a store with modules of several owners: with a number of its choice the module runs a function `(i32)->()` of another instance, also one that is not exported. Shown.
- **Repair:** line 1: make a `WasmTrap` of it when the callee is C# (*tested*). Line 2: look at the type before the cast, or let `Add` take the types. Line 3: `throw Lie()` when there is no instance yet (*tested*). Line 4: refuse unless `r.P + 64 == file.Length` (*tested*). Line 5: trap unless the table is one of functions (*tested*).
- **Test:** each input has to end in a `WasmTrap`.
- **How sure:** shown by running, `ConvertedComponent.cs:945` by reading. **Second look:** upheld. The reviews differ on line 1: one calls it low, because `docs/components.md:118` and `test/Components/Host.cs:291-297` want this exception. `SECURITY.md` says the opposite, so one of them has to change. **Known:** the exception of line 1 is documented as the game's mistake; the others are new.

---

## Smaller faults, upheld and left out of the 15

All low. Each has its text in `second-look/` or in the review named.

| What | Where | Text |
|---|---|---|
| A call right behind a `try_table` is caught by the block that is over. A wrong result, no way out. One line repairs it | `Compiler.cs:1251-1270`, `Exceptions.cs:96` | both A1, o3 |
| Without objects and with exceptions, an `exnref` of a paused call can become another exception. Not in Tiny | `Exceptions.cs`, `Collect(Thrown)` | opus A2, f4 |
| `maxBytes` counts the number of types, not their size: 12 MB of file took 1.1 GB. `security-check.md` says 256 MB at most | `Module.cs:288`, `References.cs` | opus A1, f4 |
| The text of a trap translates and reads the file again for each line: 1 to 2 s for 6 MB | `Trace.cs` | fable A2, o3 |
| `GuestShapes` asks for 64 times the file for a moment | `GuestShapes.cs:104` | fable B, o1 |
| The mark that spares the validator is a public constant. Your text states it as an assumption | `Loader.cs:84`, `:142` | fable C, o4 |
| `/claim` says `right: true` when the engine refused the claim and it names no gold | `claim.mjs:6-8` | both D, o2 |
| One visitor with IPv6 avoids `VISITORS` and can use up `EVERYBODY` | `worker.mjs:59-60` | fable D, o2 |
| More work in the demo beside the steps, each with an end: deep `arguments` 0.15 s, Lua prints of line feeds 1 s at 20 million steps | `tools/server/Engine.cs:29`, `:58-65`, `:141-161` | fable D, o2 |
| `random_get` always gives the same bytes, so the hash of texts in `engine.wasm` has no secret. Colliding keys were not made | `tools/server/nothing.c:35` | fable D, o2 |
| The artifact is unpacked over the checkout in the job with the Cloudflare token. It needs a bad build tool. The recipe in `docs/publish-server.md:39-42` has the same on your computer | `server.yml:72-75` | opus E, f5 |
| The release job builds with the write token in its environment | `release.yml:22-27` | both E, f5 |
| "check is green" also counts runs of pull requests. `&event=push` repairs it | `release.yml:34` and three more | opus E, f5 |
| Nothing compares the generator's DLL with its sources. **The DLL in git is clean: built again, it is the same to the byte** | `unity/Analyzers/build.sh:13-15` | fable E, o4 |
| The version `try` would publish a release; `publish.sh` promises more about the token than it does; `zizmor --offline` cannot see a hash of a fork | `release.yml:42`, `publish.sh:8`, `check.yml:107` | both E, o4, f5 |

One thing is open: four processes that kept files at once got, 13 times in about 460,000, an older good version from `Find` straight after `Keep`. The cause was not found. No module can bring it about (opus C).

## Where the two reviews disagree

- **Components.** Fable found the crash (1) and wrote that nothing else holds memory or runs on beyond its limits. Opus read the same files, did not see the crash, and found 2 and 3. The second looks side with the finder each time.
- **The counter for the browser.** Fable called objects in constants right; Opus showed that they are not (5). Fable found 6, which Opus did not.
- **The release check.** Fable looked at "check is green" and dropped it; Opus reported it. The second look sides with Opus, in a narrower case.
- **Severity.** 7 and way 3 of 4 went from high to medium, 14 from high to medium, 3b from low to medium. The first two are about availability only, so you may see them higher.
- **Ed25519.** Both found no fault, with some 11,000 cases against other implementations. Neither is the expert reading that `SECURITY.md` asks for.

## What was read

| Part | Fully | Partly | Not at all |
|---|---|---|---|
| `src/PocketWasm` | all files but the ones to the right, most of them by both | `Compiled.cs` and the end of `Simd.cs` by one review only; what `WASM_ATOMICS` and `WASM_SWITCHING` add to the validator and compiler only once and quickly | `LoopTwice.cs`: `tools/twice.py check` says that it is made from `Interpreter.cs` |
| `src/PocketWasm.Components` | all, by both | | |
| `src/PocketWasm.Guests` | all but the generator by both; of the generator `Members`, `Writer`, `Shapes`, `GuestGenerator` | | `Kotlin.cs`, `Files.cs`, `ScriptTypes.cs`, which write files for editors |
| `plugins` | `components/host`, `signatures`, `files` | | `components/join` and the other C and Rust sources, `extism`, `wasi`, `languages`, the engines |
| `samples`, `tools` | `server/worker`, `live-game`, `repairs`; `tools/server`, `tools/run/Program.cs`, `JzScript`, `Script`, `Player`, `TypeScript.cs`, `tools/sign.mjs`, `tools/release` | `samples/scripts/host`, `tools/page` | `tools/lower`, `tools/to-csharp`, the other samples and tools |
| `unity` | `Components`, `stage.mjs`, `Analyzers/build.sh` | `Editor`, `Browser/WasmBrowser.jslib` | the rest |
| `.github`, `mise.*` | all | | the code of the actions, and the settings on GitHub |
| `proof` | `Loader.tla`, `Disk.tla`, `Saving.tla` | | the rest |

The settings of GitHub matter for the last part: the environments `cloudflare`, `unity` and `github-pages` must allow only `main` and hold the secrets themselves.

`docs/security-check.md`, `test/Attack/known.txt`, the other `known.txt` and `docs/research` were kept from the reviewers and read at the end. `docs/research` was searched by the words of each finding, not read whole.

## What ran

- .NET SDK 10.0.116 on Linux x64, Node 22.24 as the measure for the standard, Mono 6.8, wasm-tools 1.264.0, wrangler 4.177.0 (only `deploy --dry-run`, offline).
- Random modules against V8: some 21,000 from Fable and some 350,000 from Opus; damaged ones some 38,000 and 98,000. 80,000 damaged components.
- The proofs of the 15, the controls beside them, and the repairs marked *tested*.
- Your own tests: the offline parts of `test/Components` and `test/AttackTasks` with the repair of 1, `tools/twice.py check`, `tools/forms.py -check`, `.github/parts.sh -test`, and the harness of `test/Browser` with the repair of 5. Not `test/check.sh` as a whole.
- **Not run:** IL2CPP, Unity, WebGL, a real browser, Windows, workerd, `engine.wasm` (a package source that it needs is closed from here), and `zizmor`.
- No request went to the demo or another live service, and nothing was pushed or opened. Downloads were only tools and packages.
- The first downloads took 14 NuGet packages that your project lists before you had agreed to them. They were taken out at once, and you allowed them later.
- All reviewers were started as Fable or Opus with high effort. No call was refused and none was reported as moved to another model. Two said that a safety filter had cut one of their answers short; they went on, and nothing of the area was dropped but the end of `Compiled.cs` in Fable's review.
