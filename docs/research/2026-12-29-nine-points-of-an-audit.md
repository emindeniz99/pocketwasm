# Nine more points of an audit, tried on the code

2026-12-29. The assistant who sent [sixteen points](2026-12-29-sixteen-points-of-an-audit.md) in the morning read the repairs, and the code that came in the two days before. **Seven of its eight findings are faults and are repaired. One of them could give a game the plugin of before instead of the new one.** The eighth stays as it is. No fault let a module leave its memory, and none was in a release.

| The point | What we saw | Now |
|---|---|---|
| 1. The step for a stack that waits stood under the wrong tick | true, and worse: a build without pausing did not compile. `test/without.sh` had found it before the message came | each one counts under its own tick |
| 2. `func.new` counted its code before the function had its place (only with `WASM_PROPOSALS`) | with 1,120 to 1,200 bytes of room, 1,054 stayed counted and no function was there | all of it counts, or nothing |
| 3. `SavedStart.Continue` did not look whether what is ready is of its module and imports | **true.** In Unity: another module is loaded, all in one frame, after the thread has read the state of the first one and before the next frame. The component then ran the first one | it is for the same module and the same `Imports`, and goes otherwise |
| 4. `Imports.Gives` said yes for a memory, a table or a global of that name | true, and a test of ours said that this is right | no |
| 5. `Imports.Each` changed a function in all copies of the imports | true. A change that added a function in the middle was an error too, and null went in | an entry never changes, `Each` puts a new one in its place |
| 6. A thread of a load that is over still reads the `Imports` of the component, which the next load changes | true by reading: a `Dictionary` that one thread reads and another one changes may do anything. We never saw it | the thread gets a copy. `Imports` has a constructor for one |
| 7. The last slice of a start can take more steps than `MillionSteps` | true: up to 20,000 more in `ScriptHost`, and up to the time of one frame in the component | **stays,** see below |
| 8. The lists of a store for functions, globals and tables grew before the limit said yes | true: a list can be there twice as large, and not counted | the limit first |

**The ninth** asks to keep the core simple. The repairs took no new class: two fields became `readonly`, and some lines changed their order.

**Why the last slice stays.** `MillionSteps` ends a start that never ends. One that has ended has no more to stop, and to throw its work away because it took 0.1 % more would help nobody. What a plugin may take in one frame is another limit, and that one holds.

**What `Gives` means with a fallback.** `publish.mjs` writes all functions that a file wants into its line, also those that the plugin can do without. So `Gives` answers whether the module would start, and with `AddUnknown` or `MissingFunctionsTrap` it would. The summary of the method says so now.

**What threads share now:** the module, which does not change after its check but for the code that it keeps, with `Volatile`; the files, behind a lock; and the numbers of `Limits`. A thread of a load that is over can read a limit while the component writes it. Its instance goes to nobody.

**Two more came out of reading the rest of the new code for the same kind of fault.** `ScriptHost.First`, called for another engine in the middle of a start, went on with the first one and said that the start was done. Behind a start it had always refused another engine, and now it does so in the middle too. `LastCalls` counted in an `int`: behind 2,147,483,647 calls, which are days of a game that nobody closes, each function of the game would have thrown.

**The first repair of `Each` cost 11 KB, and the full check was green.** To go through the entries while `change` adds some, it made a `List` of the pairs. il2cpp compiles such a list anew for each struct in it, with all its methods: Tiny grew from 178.9 to 189.7 KB. `Keys.CopyTo` was worse, 192.2. A `List<string>`, filled in a loop, uses what is in the app already: 179.1. `test/grows.sh` sees the DLL only, where the three are the same, so `tools/sizes.py` ends with an error now when a package grows by more than 2,000 bytes.

Each repair has tests that fail on the code of the morning, and planted faults. The one for the wrong plugin took four tries until the old code failed it: only the comparison with the old code showed that the first three tested nothing.
