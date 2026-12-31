# Which lines went, and what they decided in other builds

2026-12-28, on 5e412195a. [The coverage of Tiny](../../proof/coverage.md) named branches that no test takes and faults that no test notices. Some 40 lines went for that, each with the reason that it decides nothing. The reason was looked for in Tiny and in the build with all parts. **Five lines decided something after all.** This page goes through every line again, for each build.

A line may go only when it decides nothing in every build: `WASM_COMPONENTS`, `WASM_GUESTS`, `WASM_COMPILED`, `WASM_ATOMICS`, `WASM_PROPOSALS`, `WASM_SWITCHING`, `WASM_BROWSER`, all parts of WebAssembly 3.0, no validator, several stores on a thread, C# that calls back, slices without steps.

## Back again

| Line | What it decided | How it showed |
|---|---|---|
| `Execution.Runs`, five places | Components set `nesting` to 0 while a call runs, and go on with another one. The running call was moved away | `test/AttackTasks`: 286 of 300 games wrong |
| `was.Level > 0 ? was.Fuel : was.Fuel - used` in `Visit.Pays` | A component's function that is C# costs steps although no call stands around it | review by hand, with the line above |
| `far &&` before `X += 4` in the compiler | The attempt that finds out about many registers has lists that end earlier. **In every build** a function whose first instruction read variable 4,088 or a later one ended with "a fault of the core" | the new test in `test/Branches`: 88 of 300 functions |
| `f.Host == null` in `Store.Prepare` | A function that runs as C# or in a browser needs no cells. `Prepare` made them, for memory that counts | the new test in `tools/to-csharp/test/Limits`: 31 functions |
| the `break` behind 50,000 variables, and `V128` in `Bits.Clean` | Only the message for a module that nobody checked, and a global of a type that the build has not | two new tests in `test/Branches` |

The third one was in Tiny and in the core for two hours. The random programs of `test/Random` have few variables, the official tests too, and `test/Branches` read variable 0 first. `test/Branches/Shifted.cs` runs 1,000 programs now as they are and behind 4,080 to 4,090 other variables. On the core with the fault, a quarter of them goes wrong.

## Gone, and right

"Tried" means that a build with the old condition beside the new one said when the two differed. It ran `test/check.sh` with the parts core, spec, components, guests, lower, safety and compiled, and 740,000 functions at random, most of them dead code, with and without the validator, in seven builds. The two never differed, but for one test that calls `TwoPlaces.Write` by itself.

None of the seven builds was without tail calls and with exceptions, so the trial said nothing about `Row`. The same evening the lines of the first clean-up, 5870abe6, were tried again in the 11 builds of `test/pairs.sh`, which have each two parts together, one without the other, and neither. 20 comparisons of old and new were reached, and none differed. The rest of that commit is what the compiler of C# decides, or stands in a row below that says "read".

| Line that went | Why it decides nothing in any build | |
|---|---|---|
| **Compiler.cs, Cells.cs** | | |
| `op == Op.TryTable` where code is skipped | without exceptions the reader refuses it, checked or not | tried |
| `op >= Op.FirstLoad` before `op <= Op.LastStore`, also in the validator | each smaller operation that the reader lets through has a case above | tried |
| `op == Op.MemoryDiscard`, also in `Store.Range` and the reader | without several memories the reader refuses it | tried |
| `op > Op.I32Eqz` for `compares` | `Binary` gets operations of two operands, and the smallest is `i32.eq` | tried |
| the order of the questions in `Invoke` and `CopyRange` | the same cells for each of the six calls and three copies | tried, `cells.txt` |
| `op == Op.Call` in `Row` | without tail calls no other one comes there. **Wrong, and back again the same day:** `throw` does. In a build without tail calls and with exceptions a `throw` became a call. `test/pairs.sh` found it: no build here had just these two | tried |
| `op > 255` in `Leap`, `leaped` | only casts have such a jump, and they need objects | tried |
| `far` in `In`, `To` and `Fixed` | a register behind the edge comes from a push that begins the function again, and nothing of the first attempt stays | `cells.txt`, `Shifted.cs` |
| `room = 0` when there are many registers | `Kept` returns before it looks at `room`, and `L` does not use it | read; `cells.txt` |
| `r >= L` in `Set` | `gives` has one assignment, in `Give`, and that is `L + n` | tried |
| `last > 0` before `constantAt == last - 1` | `constantAt` is -3 or the number of a cell, and `last - 1` is -2 or -1 then | tried |
| **Validator.cs** | | |
| `one.Max != long.MaxValue` | no smallest size is above it | tried |
| `want != Any` in `Pop`, without function references | who calls it wants a type from the module | tried |
| `x != Any` in `select` | an `Any` comes from an empty stack of dead code or stands at its bottom, so what is below is one too. `br_on_null` puts a reference on top there, which is not an `Any` | tried |
| `y` is a reference, in `select` | then `x` is one, or has another type | tried |
| `t != Any` in `ref.is_null` | `Any` is 0, and `IsReference(0)` is true in all three forms of it | tried |
| the way to the last label of `br_table` | all labels need the same number of values, so the first one will do. With two mistakes in one `br_table` the message can be about the other one | read |
| results of tags, without exceptions | the reader refuses a tag | read |
| `to == from` in `Copies`, without several memories | both have 32 bits | read |
| **Store.cs, Visit.cs, Pause.cs, Interpreter.cs** | | |
| `Fuel > 0` before `Keep` | with 0 or fewer steps left `Keep` gives them back as they are, and `reserve` is 0 since the call began | tried, also in slices and over two stores |
| `pc == 0` in `Same`, `Further` and `Parked` | only a tail call has no place | tried |
| the second cell in `Rare` | only vectors and objects read it, and it was read without an effect | the compiler of C# |
| **Stacks.cs** | | |
| `g == Resume` in `Parked` | of the functions of `Stacks` only two have cells, and nothing is called above `suspend` | tried |
| `Owner` without garbage collection | nobody reads it | the compiler of C# |
| **Memory.cs** | | |
| `k == 0` in `Get` | a shift by 0 changes nothing, and with 8 bytes `bits` is 64 | tried |
| `at < end` before the rest of `Fill` | `Fill` of no bytes returns at once | read |
| `part.Length > 0` in `Read` | `Part` gives as many bytes as the line computes | tried |
| **Instance.cs, TwoPlaces.cs** | | |
| `begin`, without states | only `Restore` and `Continue` begin without it | tried |
| `keepsOlder`, without saved starts | the loader is the only other caller, and passes true | tried |
| **Trace.cs, WasmTrap.cs, on the same day: looked at, and put back before they joined,** for a few bytes are not worth the doubt | | |
| the search for the last function in `Outermost` | a border to C# is written only when a function follows, so the last entry is one | read, each of the four places that write |
| `places[k] >= 0`, but for `WASM_COMPILED` | only a function that runs as C# has the place -1 | read |
| `number >= 0`, but for `WASM_PROPOSALS` | only `func.new` makes a function without a number | read |
| `pc == 0` in `Called`, without tail calls | the other calls stand behind an instruction, so their `pc` is 1 or more | read |
| **unity/Components** | | |
| `IsLoading`, and `WasSaved` that is set | without a server there is no download, without saved starts no state | `unity/check.sh` |

## What to do next time

- Ask who sets each number of a comparison, in all of `src`. `nesting` has one meaning in `src/PocketWasm`, and another one below `src/PocketWasm.Components`.
- An attempt that fails also has to end. `far` was right about the code that stays, and wrong about the lists on the way.
- All of `test/check.sh` runs before the commit, not only the part that the change is about.
- A build with both conditions costs half an hour to make, and says more than reading.
