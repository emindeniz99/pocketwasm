# What is proven of the numbers and the code of Tiny

2026-12-28. Tests show faults. This folder shows that a named part of the core has none, for all inputs, and says where that ends. [README.md](README.md) has the other proofs, about saving, calls that wait and the loader.

The part is **Tiny**, the smallest build, with the parts that `unity/parts.py tiny` names, because it stays in an app for years: its compiler, its main loop, its numbers and its memory. Nothing here is a model that somebody wrote by hand after the C#. Unity's compiler builds `PocketWasm.dll`, `dump/` writes its IL down, and `il.py` runs that IL with unknown numbers. [Z3](https://github.com/Z3Prover/z3) then says whether one number exists for which the result is another than `standard.py` and `cells.py` have, which were written from the text of the standard. Unity's il2cpp gets the same IL.

## Proven

| What | How much | Tiny | Tiny with the main loop of phones |
|---|---|---|---|
| **Each numeric instruction** gives what the standard says, traps and their reasons included: division, remainder, shifts, rotations, clz, ctz, popcnt, truncations, conversions, min, max, nearest, comparisons, -0, NaN | 136 instructions, all inputs, `instructions.py` | 135 | 135 |
| **`f32.sqrt`**, to which Z3 gives no answer in ten minutes, and 23 more with one operand of 32 bits | all 2^32 operands of each, `all.sh`, against V8 | .NET, il2cpp | il2cpp |
| **Each cell for memory** does what its instruction does, for any address, offset, value and memory, with pieces of 64 KB that are there or not; a store that traps has written nothing | 23 loads and stores, 7 loads that make their address, `memory.py` | 30 | 30 |
| **Short functions** come out of compiler and main loop as the standard has them: results, traps and their order, calls to C#, globals, memory | 44,435 functions, `cells.py` | all, on 248,509 ways through them | all, on as many ways |
| **The validator**: a module for each rule of each instruction that breaks this rule and nothing else, and is refused for that reason; and the same without the fault, which is taken | 7,494 modules, `rules.py` | all; V8 agrees | the same code |

The 44,435 functions are the answer to "is a cell for two instructions the same as the two one after the other". Constants, offsets, arguments, globals and memory are unknown in them, so each stands for all its numbers. They pair each instruction that can give an operand with each that can take it: straight on, with a jump that lands between them, in a loop, with registers behind the window, and as if a jump were longer than 16 bits. Each of the joined cells ran in them. A loop is followed once, and at its end each variable, operand and kept constant has to be in its register again, so the next round begins as the first did.

il2cpp leaves out two checks in the main loop: whether an array is there, and whether a place is in it. Each such access is a duty in the proofs, 8 million of them: the place is inside, for all inputs. Shifts by more than a number has bits, and conversions of a float that does not fit, are duties too, for C and C# need not agree on them.

## Looked at, and not proven

| What | How | Result |
|---|---|---|
| A jump lands where an instruction begins, and what stands before such a place stays as it was | [`test/Attack/landings.sh`](../test/Attack/landings.sh): a copy of the core that watches its compiler | 175,775 jumps of 20,097 functions, among them QuickJS, Lua and .NET's own runtime, and 48,400 in Tiny: right |
| The core does what a **proven interpreter** does | [`test/Attack/proven.sh`](../test/Attack/proven.sh): Isabelle checks Conrad Watt's proof of an interpreter of WebAssembly 1.0 and writes it as OCaml | 5,793 random modules, 49,384 results: the same in it, in V8 and in the core |
| The core does what the **standard's own interpreter** does, version 2.0 | [`test/Attack/standard.sh`](../test/Attack/standard.sh) | 860 random modules, 5,980 results: the same in it, in V8 and in the core |
| Random functions of up to 16 instructions, with the method of `cells.py` | `cells.py --random` | 6,000: right. Of 12,000 others, on the core of a day before, Z3 gave no answer to one |
| `il.py` runs IL as .NET does | `trust.py`: the same DLL on .NET, with known numbers | 5,264 functions: the same cells and the same results |

No fault of the core came out of any of this.

## What you have to believe

- `il.py` knows what each instruction of IL means. `trust.py` compares it with .NET.
- Z3 is right when it says that no number exists. `standard.py`, `cells.py` and `rules.py` say what the standard says.
- il2cpp and clang make the right machine code of the IL. For 24 instructions `all.sh` tries every operand; for the others only the tests of `test/` speak.
- The quotient of two natural numbers is a function of which only the division by 1 is known, on both sides: that C# divides them as the standard does is believed, and the signs are proven. In the proofs of cells an addition of floats, a product of 64 bits and an access to memory are functions of which nothing is known but that they are the same on both sides. `instructions.py` and `memory.py` prove what they are.
- A piece of memory in the list has 16,384 words: `Memory.Make` is the only one that puts one there, and was read, not proven.
- The numbers in the file that are unknown come from outside the code that reads them: LEB128 is not proven.

## Not covered

- Functions longer than those of the list. What joins cells looks back at the last two or three, and that is why the list has all pairs; it is no proof about any length.
- Instructions for tables and whole ranges of memory, `memory.grow`, and the checks inside `call_indirect`. The functions call them, and take any result.
- Calls from one function of a module to another, pausing, fuel, limits, and the reader of the module.
- Every part that is not in Tiny: vectors, exceptions, tail calls, garbage collection, several memories, WASI.
- A jump that really is longer than 16 bits: `landings.sh` compiles one of 40,000 instructions, and the proofs only use the form that such a function gets.
- What of the proven interpreter is not proven, `test/Attack/proven/judge.ml` says: its numbers and its memory are those of the standard's interpreter, and it has WebAssembly 1.0 only. [WasmRef](https://doi.org/10.1145/3591224), which wasmtime uses, is newer and faster. It lies in a repository on GitHub that the session of 2026-12-27 was not allowed to read, so nobody tried it here.

## Can the proofs fail?

`plant.py` puts 22 faults into a copy of the core, each by itself: a sum of an address with 33 bits, a store that writes before it knows its last byte, a jump behind which two copies become one, a zero that loses its sign. The proofs find all of them. The first run missed three. For those the list of functions got what it lacked: an old value below a new one, and a constant of 64 bits between two instructions.

`rules.py --plant` takes each of the 95 checks out of the validator, one after the other. For each there is a module that notices. `landings.sh` finds each of its eight faults.

## Run it

You need the SDK of .NET 10, Node, Python with `pip install z3-solver`, and what [bench/README.md](../bench/README.md) says of Unity's compiler. Times are for 4 cores.

```sh
proof/build.sh out/proof                          # 20 seconds: the DLLs and their IL
python3 proof/instructions.py out/proof           # 4 minutes and ten for f32.sqrt; --phone, here and below: the main loop of phones
python3 proof/memory.py out/proof                 # 1 minute
python3 proof/cells.py out/proof                  # 12 minutes; --random 12000 --seed 7
python3 proof/rules.py out/proof --plant          # 3 minutes
python3 proof/trust.py out/proof                  # 3 minutes
python3 proof/plant.py                            # 5 minutes
proof/all.sh                                      # 30 minutes: .NET, il2cpp, il2cpp with the main loop of phones
test/Attack/landings.sh 3000 1 FILE.wasm          # 2 minutes
test/Attack/proven.sh                             # 10 minutes the first time, and 8 GB
```

The tools had a fault of their own that looked like a proof. A way through the core runs again from its recorded decisions, and one number in them came from Z3, which could name another one the second time: then one way was left out without a word. Now the number is recorded, each question is compared with that of the first time, and everything ran again after that.

Run them after each change of `Compiler.cs`, `Cells.cs`, `Interpreter.cs`, `Numerics.cs`, `Memory.cs` or `Validator.cs`. "open" means that Z3 gave no answer in time: run that one alone with `--only` before you believe anything.
