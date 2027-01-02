# How it works

For somebody who knows C# and not WebAssembly, and wants to review or audit the core. Read this page before the code. It describes the state of 2026-12-26 and names methods, not lines. `python3 tools/how-it-works.py` counts the files for the table at the end, and fails when a method that this page names is gone.

## What a module is

A module is a file with functions, compiled for a machine that does not exist. The machine has:

- **Numbers of four types**: `i32`, `i64`, `f32`, `f64`. An `i32` has no sign; the operation decides. Vectors (`v128`) and references come on top.
- **A stack of operands.** `i32.add` takes two and leaves one. How many operands of which types are there at each place is fixed, so it can be checked before anything runs.
- **Variables** of each function: its parameters first, then its own, which start at 0.
- **Blocks instead of jumps to addresses.** `br 0` leaves the innermost block, `br 1` the one around it. In a `loop` it goes back to its start.
- **Memory**, one array of bytes that can grow. An address is a plain number. What lies outside ends in a trap.
- **Tables** of references, which `call_indirect` calls by their place, and **globals**.
- **Imports and exports.** A module can do nothing but calculate. Whatever else it does is a call of a function that the game gave it.

The file is a list of sections: types, imports, functions, tables, memories, globals, exports, elements (what is in tables at the start), code, data (what is in memory at the start).

## From bytes to a running function

The example adds `n` numbers from an address on:

```wat
(func (export "sum") (param $at i32) (param $n i32) (result i32) (local $s i32)
  (loop $next
    (local.set $s (i32.add (local.get $s) (i32.load (local.get $at))))
    (local.set $at (i32.add (local.get $at) (i32.const 4)))
    (br_if $next (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
  (local.get $s))
```

**1. `Module.Read` with `Reader`: bytes to lists.** It reads the sections and notes where each function begins and ends (`Module.Bodies`). It does not look into the code. No read goes beyond `Reader.End`. `Reader.Count` refuses a count that is larger than the rest of the file, and lists count against `maxBytes`.

```text
20 02      local.get 2        6a      i32.add
20 00      local.get 0        21 02   local.set 2
28 02 00   i32.load           ...     35 bytes with the variables
```

**2. `Validator.Check`: does each operation find what it needs?** `Validator.Body` goes through the code once with a stack of types and a stack of blocks (`Control`), as the appendix of the standard describes it. It makes nothing; it returns or throws.

```text
local.get $s    [i32]              i32.load        [i32 i32]
local.get $at   [i32 i32]          i32.add         [i32]           local.set $s   []
```

**3. `new Instance`: a module gets a place.** Everything of an instance lives in a `Store`, and has a number there: functions, globals, tables, types. The constructor finds the imports (`Imports.Find`), makes what is the module's own (`Instance.Make`), fills tables and memory from the segments and runs the start function. Instances of one store can use each other's things and share the limits.

**4. `Compiler.Compile`: stack code to register code, at the first call.** Parameters, variables and operands become registers in one row. An operand that only copies a variable, or is a constant, gets no instruction. A comparison goes into the jump behind it. The 18 operations of the example become 6 cells:

```text
      Op        D  A  C
0     i32.load  4  0  0     r4 = memory[r0 + 0]
1     i32.add   2  2  4     r2 = r2 + r4
2     AddConst  0  0  4     r0 = r0 + 4
3     AddConst  1  1 -1     r1 = r1 - 1
4     BrIf         1 -5     when r1 is not 0, go back 5 cells from the next one
5     Return       2        r0 = r2, back to the caller
```

r0 is `$at`, r1 `$n`, r2 `$s`. A function with a constant in a loop has 8 registers behind its variables for such constants (`Compiler.Kept`); this one uses none. r3 and up are operands (`Function.Locals`, `Function.Frame`). `Compile` goes through a function once, and begins again when it finds out on its way that there is a loop, that a jump is longer than 16 bits, or that there are more than some 4,080 registers (`again`).

**5. `Store.Run`: one loop, one `switch`.** On phones the `switch` stands once more behind the eight most common cells, in a file that a script makes. `Store.Call` puts the arguments into registers and calls it. A call from one function to the next does not recurse in C#: `Run` notes where to go on in `Store.frames` and goes on with the other function, whose registers begin where the arguments stand. Operations that few programs use are behind `Store.Rare`: `Store.Range`, `Store.Objects`, `Store.Simd`.

**6. `Heap.cs`: objects.** Modules with garbage collection make structures and arrays. They live in one `int[]` of the store (`Store.Allocate`), and `Store.Collect` finds out which are still needed.

## How things are laid out

**A cell** is a `long`, and the code of a function is a list of them (`Cells.cs`). From the lowest bit: the operation (8 bits), `D`, the register of the result (12), `A`, a register that is read (12), and `C` (32): a second register, a constant, an offset, a function, or how far a jump goes, counted from the next cell. Most instructions are one cell. The rare ones are two and have the four whole numbers of the struct `Ins` (`Compiler.Emit`, `Cell.Read`); some have two more cells with numbers behind them (`Compiler.More`), which never run by themselves.

**A register** is a `long` in `Store.Stack`; the one that the code calls r2 is `Stack[fp + 2]`. The main loop sees them as a `Span` of always 4,096, so a number of 12 bits needs no check. A function with more registers copies the others in and out (`Compiler.In`, `Compiler.To`), and the stack is 4,096 longer than `Limits.Registers` says. An `i32` or `f32` uses the lower half, and **the upper half can hold anything**: each reader casts to `int`, and `Bits.Clean` does so where a value goes to C#. Floating point is kept as its bits. The upper 64 bits of a vector stand at the same place of a second array, `Store.High`.

**A reference is a number**, so a table is an `int[]` and null is 0, the same as a fresh register:

| Refers to | Number |
|---|---|
| a function | its place in `Store.Functions` |
| an object of the module | its place in `Store.heap`, above 0 and even |
| an `i31`, a small number that needs no object | the number times 2, plus 1, so odd |
| an object of C#, or an exception | below 0 and even: a place in `Store.outside` |

An object begins with the number of its type, an array has its length next, then come the fields.

**Memory** is a list of pieces, `int[][]`, 64 KB each, and a piece exists after somebody wrote to it (`Memory.At`, `Memory.To`, `Memory.Make`). For memory 0 with pages of 64 KB **the bounds check of .NET is the check of the standard**: the list is exactly as long as the memory. `IndexOutOfRangeException` becomes a trap in `Store.Converted`. Any other exception of .NET there gets the kind `Engine`, and so does each one while the core reads or translates a module: a checked module causes none, in all tests. Values that are not aligned go through `Memory.Get` and `Memory.Set`, ranges through `Store.Within` and then `Memory.Copy`. More: [memory.md](memory.md), [objects.md](objects.md).

## What nobody checks again

This is the list to audit. Each line is something that one part relies on and does not look at. "If not" says what goes wrong when the promise is broken. The core is safe C#, so it is never a write outside of an array of .NET, also as WebGL ([from il2cpp to everybody](#what-nobody-checks-again) below): at worst a module gets a wrong result, changes registers or objects of other modules in the same store, calls their functions, or hands C# an object that it never got.

**From the validator to everybody behind it** (all of it falls away with `check: false` and `WASM_NO_VALIDATOR`)

| Promise | Made in | Relied on in | If not |
|---|---|---|---|
| Operands have the right types | `Validator.Pop`, `Validator.Fits` | `Compiler.Compile` counts operands (`Compiler.Want`) and never looks at types | a number is taken for a reference |
| A typed reference is of its type | `Validator.Objects`, `Validator.References` | `Store.Objects`, `Store.Rare`: a field is read after `Store.NotNull`, an element after `Store.Array_`; nobody compares the type of the object. `Store.Referred`: a `call_ref` only looks for null | reads behind the end of an object; a call with other arguments |
| What stands on the stack at a label is the same on each way there | `Validator.Finish`, `Validator.LabelAt` | `Compiler.Reset` | registers of another meaning |
| Elements and segments have the type of the table | `Validator.Check`, `Validator.One` | `Store.Range`, `Instance.Segment` copy numbers | as above, for references |
| A constant gives the type of its global, table or offset | `Validator.Constant` | `Module.Constant` | as above |
| A field that cannot be changed is not changed, a variable that is never null was written before it is read | `Validator.Objects`, `Validator.Read` | nobody looks. Null is still noticed, because each access tests for it | a wrong result |

Numbers of functions, globals, tables, memories, types and labels are not in this list: a wrong one is outside of an array, and .NET says so. `Compiler.Compile` looks at the numbers of variables itself, because a wrong one would be a register of somebody else. `Instance` looks at the type of the start function again.

**From linking.** `Imports.Find` compares each import with what the module says of it (`Extern.Fits`, for functions `TypeList.Is`), and so does `Instance.Link`. Nobody looks again: a function of another type would get the wrong arguments.

**From the compiler to the interpreter**

| Promise | Made in | Relied on in | If not |
|---|---|---|---|
| No instruction names a register from `Frame` on | `Compiler.Push` keeps the maximum | `Store.Run` compares `fp + Frame` with `Limits.Registers` once, at `Enter` | registers of nobody. Never the end of the array: the window of 4,096 fits behind each place that `Enter` lets through |
| Each jump lands on the first cell of an instruction | `Compiler.Aim`, `Compiler.Patch` | `Store.Run` | it runs other cells, or numbers that are no code. Each of them still can only do what an instruction may, and none is outside of the array: `Store.Run` looks at the place at each jump, call and longer instruction |
| The last cell of a function does not go on | `Compiler.Compile` adds it | `Cell.At`, **which has no check in a program of IL2CPP** | it reads what is behind the array, and the process can end |
| Operands that a call, a range or a jump takes stand in a row, in their own registers | `Compiler.Flush`, `Compiler.Take`, `Compiler.Ready` | `Store.Run`, `Store.Range` | wrong arguments |
| An operand that stands for a variable gets its old value before the variable changes | `Compiler.Set` with `copies` and `next` | everywhere | a wrong value |
| Two operations become one only when no jump comes between them, and no end of a block that catches | `Compiler.Close` for those blocks, `Compiler.Condition`, `Compiler.Set`, and the case `RefCast` in `Compiler.Objects`: they ask `last` and `target`, which `Compiler.Patch` and `Compiler.Put` keep, `row`, how many cells before `last` are whole operations, and `constantAt`, `copyAt`, `sumAt`, `movedAt`, `leaped`, the places of the cells that can still be joined | `Store.Run` | a wrong comparison. **A cast that is left out wrongly breaks the promise about references. The worst fault so far was here**, in a module that the validator rightly took |
| Memory 0 is in use, whenever nothing else was said | `Compiler.Reach` and `Compiler.Reached` around each access to another one | `Store.Run` keeps the list of pieces in a variable | reads and writes another memory of the module |
| An address of 64 bits, or a memory with pages of 1 byte, gets its check before the access | `Compiler.Reach`: `Narrow`, `CheckPlace` | the loads and stores | another place, still in a piece of this memory |
| A function with a vector is marked | `wide` in `Compiler.Compile` | copies of registers take the upper halves only then | half a vector |
| The code belongs to this store and these imports | `Compiler.Compile` writes numbers of the store into it | `Instance.Link` throws old code away with `Store.Drop`. `Instance.Restore` refuses a state with another number for a global that never changes, for code has it as a constant | calls the old function |

**From il2cpp to everybody.** Whatever stands in an array is safe only as long as il2cpp writes the check of it. For WebGL it does not, unless a game changes *Enable Exceptions*, and then a module wrote outside of its memory. So `Checks.cs` asks for the checks of arrays and of null for the whole assembly, in each build.

- The lines stand on the assembly, because an attribute on a class does not reach a class in it, a lambda or an iterator. The il2cpp of Unity 2021.3 to 6000.6 takes them there.
- `Compiled.cs` takes them away in two places, with the reason: null for `N`, and the place inside of a piece in `N.In`.
- The rest does not depend on that setting. A division looks for 0 by itself, for no build of Unity checks that. A `Span`, a `string` and a `List` look at the index in code of .NET, and so do casts and arrays of objects.
- **With `WASM_BROWSER` the glue writes to addresses,** and no check of il2cpp stands there: it is WebAssembly that reads and writes the registers in the game's memory. `Guest` in `Browser.cs` gives it only places in an array that is pinned, and the store may take a larger array at each call. So `Guest.Register` looks at each call, and behind each function of C#, whether it is another one, and keeps the one before pinned until the instance goes. Whoever gives an address to the glue takes it from there.
- **A game's own functions are not covered.** `prices[c.Int(0)]` in a WebGL build reads what a module chose. So files of `plugins` have the same lines, and [unity/README.md](../unity/settings.md#webgl) says what a game does.
- *Enable Exceptions: None* cannot work: a trap would end the page.

`tools/checks.py` looks for the lines, and `CHECKS=off test/il2cpp.sh` runs the tests in such a build and looks through the C++.

**From the interpreter to itself**

- `Store.Run` reads `Main.Words` again after everything that can make the memory grow: a call of C#, `memory.grow`, a return. A growing memory gets a new list, and writes to the old one would be lost.
- `Store.Collect` takes each number in a register for a reference. That can keep an object too long, never free one too early, **as long as all live registers lie below `used`**: `Store.Objects` gives the end of the frame, `Store.CallHost` the end of the arguments. `-1` means that references stand somewhere else, so nothing may be collected.
- The pieces of a memory are never null where `Memory.In` reads, and each has 16,384 words. il2cpp makes no check there.
- `Fuel` is what is left **plus `pc`** while `Store.Run` works. Whoever leaves `Run`, or calls something that looks at the fuel, takes `pc` off before and adds it after.

**From the game to the core**

- The array of a module does not change after `new Module`. The compiler reads the code in it at the first call of each function, long after the validator.
- `Loader` skips the validator for a file that carries its mark. The mark is a number that stands in this repository, so whoever can write into the folder can give it to a file. A secret would have to lie in the same folder, and the signature is looked at each time, marked or not. No download brings a mark: only `Keep` writes one. The sum in `KeptFile` finds damage, not an attack: only the check that the game gives to the `Loader` tells who made a file. The same is true for a state in `Instance.Restore`; it cannot leave the limits or give the module something of others, but it is the memory of the module.
- A state knows its module by a number that the module's file gives with a key, `Instance.Tie`. The key is random, and it lies in the state beside the number. So no module can be made to be taken for another one, **as long as its author does not see the states**: whoever reads a state can make such a module for it, and whoever can write one needs none.
- A store belongs to one thread at a time.

## Where the limits are counted

| Limit | Counted in | |
|---|---|---|
| Steps, `Limits.Fuel` | `Store.Run`: `pc++` pays for an instruction, and a jump changes `Fuel` by its length, so what it skips costs nothing. Each jump that is made and `Enter` look whether some are left; a loop costs nothing by itself | Work whose size a module chooses pays with `Store.Spend` before it begins: ranges, compiling, collecting, growing, catching. C# functions pay with `Call.Spend` |
| Memory, `Limits.Bytes` | `Store.Charge`, and `Store.Has` before something that can still fail | memories, tables, objects, code (8 bytes a cell), functions, globals, types, segments, exceptions, joined modules. `Store.Part` gives back what a joined module had: what is counted while an instance is made has to be told to `Store.Making` too. `Memory.Grow` counts what a module asked for, not what it touched |
| Not in it | | copies for a C# function, which only have to fit beside the rest (`Store.Fits`), the file, the lists of `Module` (`maxBytes`), the stack of the store, and what reading and compiling take for a moment |
| Garbage, in WebGL only | `Store.Drops` in `Garbage.cs`: before each function of C#, and where the main loop drops something | what C# uses more than at the start of the call, or of this part of a paused one, may be 256 MB beside what the store counts. Unity collects between two frames only |
| Registers and depth, `Limits.Registers`, `Limits.Depth` | `Store.Run` at `Enter` and `Call` | the stack of the thread does not grow with them |
| C# and module by turns, `Limits.Nesting` | `Store.Call` | here the stack of the thread does grow. From the fifth turn on the main loop hands the call to `Store.Turns` and is not on the stack while C# runs: in a build with -O0 it takes 19 KB there. All stores on a thread count together: `Store.here`, the one static field of the core that changes (`Visit.cs`) |
| Work of the validator | `Validator.Work` | in proportion to the file, with a fixed amount on top |
| Fixed sizes | `Module.ReadType`, `Validator.Body`, `Module.ReadGroup`, `Memory.Grow`, `Table.Grow`, `Store.NewArray` | 1,000 parameters, 50,000 variables, 10,000 fields, 4 GB, 2^28 elements, 1 GB for an array |

A count that is taken first and a check that throws after it was the most common fault in the attacks: the bytes stayed counted. So: ask with `Room` or `Has`, do the work, then `Charge`.

## What stays behind

- **A trap** or an end at a limit is a `WasmTrap`. `Store.Call` puts `top`, `depth` and `nesting` back, so the store works on. The memory, globals and tables of the module stay as they were in the middle of its work. Go on with a saved state when that matters.
- **Where a trap was** is known because the main loop calls `Store.At` before it does something that can trap, and `Store.Trap` where it finds one itself. `Store.Call`, `Store.Go` and `Store.Enter` give the calls to the trap in the filter of a `catch` (`Store.Note`). .NET runs all filters before the first `finally`, IL2CPP one after the other, so the filter puts `depth` back itself.
- **An exception of the module** (`throw`) goes through waiting functions in `Store.Unwind`, and through C# functions between them as a `WasmTrap` with the exception in it (`Store.Called`). When nobody catches it, it reaches the game with the kind `Exception`.
- **An exception of a C# function** passes the module unchanged. No module can catch it. Only an `OutOfMemoryException` becomes a `WasmTrap`, as everywhere else: the module chose how much C# had to make.
- **When the device has no memory for an array,** the call ends in a `WasmTrap` of the kind `Limit`, and the store is as good as before. So a list grows first and is counted then, and two lists that belong together change when both are there. `test/NoMemory` lets the n-th array fail, for each n.
- **Registers that grow** (`Store.Need`, and `Store.Reach` for the places of calls). The main loop keeps the array in a variable and never looks at the field again: a second assignment there cost all programs 13 percent as IL2CPP code. So it ends when a new array came (`Store.again`), and `Store.Further` begins it anew at the function that stands at `depth`. Whoever writes behind the registers of the last function calls `Need` first.
- **A pause** leaves everything where it is: registers in `Store.Stack`, places in `Store.frames`. `Store.Pause` adds the last place, and `Store.Go` begins there. Other calls work above it. When another paused call begins or goes on, `Store.MakeRoom` moves the registers and frames of the first one to arrays (`Execution.Registers`, `Frames`) and brings them back later, at another place too: then it adds the difference to each `fp`. So at most one paused call lies on the stack, and `Store.apart` has the others, where the collector, `Joiner` and `Store.Notify` have to look as well. `Store.IsTurnOf` says who may go on, by the pile that begins at `Store.standing`. Until the call ends or `Execution.Stop` gives it up, `Instance.Save`, `Instance.Restore` and `Instance.Link` refuse (`Store.Idle`).
- **A saved state** has memory, globals, tables and which segments are gone. It has no objects, no C# objects, no functions of others and nothing that another module has too: `Instance.Save` refuses then. `Extern.Holder` says whose a thing is. `Restore` makes a `State` beside the instance, and `Swap` changes the two; `Instance.Leave` gives back what a start took that then begins from the front. `SavedStart` keeps one in a file. What C# functions did at the first start does not happen again, and random numbers that the module drew stay the same.
- **A joined module that left** leaves functions that trap at its numbers (`Store.Part`), and the next one of the same caller and type gets the number. The places of its tables and variables go to the next joined module (`Store.Again`) and to no other one, because the numbers of an ordinary module follow each other and compiled C# counts on it. So `Store.Runs` has to know each place where one of its functions can still go on: waiting frames, paused calls, stacks, and the function that calls the joiner right now, which is in no frame.
- **The same rule holds all over the core:** where a number is taken away or used again, or code or an array is replaced, the check for "nobody stands there" has to count the call that runs, and not only those that wait. [A table](research/2026-12-27-use-after-free-brothers.md) says who holds each number, who may give it anew, and what shows that nobody stands there.

## Modules that were compiled to C#

`tools/to-csharp` writes functions of a known module as C# (`Writer`), and `Compiled.cs` is their place in the core, with `WASM_COMPILED`. The example becomes `L0: if ((s.Fuel -= 6) < 0) ...; j1 = N.L(m, a0, 0u); a2 = (a2 + j1); ... if (a1 != 0) goto L0;`. What is different:

- **The promises are the writer's.** It reads a module that the validator took, and nobody checks its C#. They take as given which memory, tables, variables and types the module has. So `Compiled.Use` compares the length and half of a SHA-512 of the file.
- **Variables are variables of C#**, on the stack of the thread. Each function takes an estimate of its bytes off `o`, against `Limits.NativeStack`. The estimate covers all 2,234 functions of QuickJS and Lua on x64 and ARM64; `bench/stack.py` compares. In a build with -O0 it would not hold, so there `Compiled.Use` leaves them interpreted (`Frame`).
- **Fuel is paid for whole pieces of code** at their start, small ones at the start of their loop. So a compiled function costs other numbers of steps than an interpreted one, and very short ones cost nothing.
- **It cannot pause**, and a call through it cannot either (`Store.CanStop`).
- **The collector does not see its variables.** So the writer leaves each function interpreted that touches references to objects, vectors, exceptions, tail calls or a second memory. Both kinds call each other through `Store.Enter` and `Store.Out`.
- It keeps the list of memory pieces in a variable and reads it again only behind calls that can make memory grow, which the writer works out for the whole module.

## The border to C#

- **Numbers from a module are never trusted.** `Call.Int` gives what the module passed. `Call.Bytes`, `Call.Text`, `Memory.Read` and `Memory.Write` check a place and its length (`Memory.Check`). Whatever else the function does with a number is up to the game, also how long it takes: `Call.Spend`.
- **References from C# are checked** in `Store.Admit` against the type that the module wants: arguments, results, late results, globals, states. A function that was added without a signature may give only null or what `Store.Reference` made (`Store.Strict`).
- **A `Call` is valid until the function returns.** A `ReadOnlySpan` from `Call.Bytes` shows the memory itself, so it changes when somebody writes.
- **Limits hold through C#**: what a module calls through C# shares its fuel (`Store.Refuel`) and its nesting. A C# function that catches the trap about fuel does not get further: `Store.CallHost` looks again.

## What each define takes out

[features.md](features.md) has the sizes. For a reviewer, these change more than their own file:

| Define | What is different |
|---|---|
| `WASM_NO_VALIDATOR` | the first table above is empty: only for modules that you checked yourself |
| `WASM_NO_FUNCTION_REFERENCES` | a type is a `byte`, not an `int`, in all files (`ValType`). `References.cs` goes, and `Store.Admit` with it |
| `WASM_NO_GC` | `Heap.cs` and `Objects.cs` go. Exceptions stand in a list of their own, and a reference of C# is any number |
| `WASM_NO_PIECES` | memory is one `int[]` that grows by copying |
| `WASM_NO_MEMORIES` | one memory, 32 bits, pages of 64 KB: `Memories.cs` goes |
| `WASM_NO_PAUSE`, `WASM_NO_JOIN`, `WASM_NO_SERVICES`, `WASM_NO_FILES`, `WASM_NO_HTTP`, `WASM_NO_WASI`, `WASM_NO_LOADER`, `WASM_NO_SNAPSHOTS`, `WASM_NO_SAVED_START`, `WASM_NO_STACKS`, `WASM_NO_TRACES`, `WASM_NO_LOWERED` | their files, and a few lines in `Store.cs` and `Interpreter.cs` |
| `WASM_NO_SIMD`, `WASM_NO_EXCEPTIONS`, `WASM_NO_TAIL_CALLS`, `WASM_NO_RELAXED_SIMD` | their operations |
| `WASM_BROWSER` | in a browser modules can run in its own engine: `Browser.cs`, `Counter.cs`, `Glue.cs`, and a few lines in `Memory.cs`. [How](browser.md) |
| `WASM_NO_SECOND_SWITCH`, `WASM_SECOND_SWITCH` | which of two main loops is in the build. Phones have `LoopTwice.cs`, all others the one in `Interpreter.cs`: on x64 the one of phones takes [9 % longer](research/2026-12-27-speed.md#the-second-switch-stays-with-the-phones). The first is made from the second by `tools/twice.py`, and `tools/checks.py` fails when it is an old one: read only the second |
| `WASM_PROPOSALS`, `WASM_ATOMICS`, `WASM_SWITCHING`, `WASM_COMPILED`, `WASM_SIGNATURES`, `WASM_SOCKETS`, `WASM_PROFILE` | add something: `NewCode.cs` and more, `Atomics.cs`, `Switching.cs`, `Compiled.cs`, `Signature.cs`, `Sockets.cs`, `Profile.cs` |

## Read in this order

The hours are an estimate: 400 lines an hour, which is slow reading with this page beside it. The lines are long.

<!-- made by tools/how-it-works.py -->
| | Files | Lines | Hours | Look for |
|---:|---|---:|---:|---|
| 1 | `Limits`, `WasmTrap`, `Operations`, `Externs`, `Imports`, `Checks`, `Frame` | 1,161 | 1.7 | the words that all others use: `Ins`, `Function`, `Call` |
| 2 | `Reader`, `Module` | 1,354 | 2.0 | nothing is read beyond the end, no list is longer than the file |
| 3 | `Validator`, `References`, `Objects` | 2,192 | 3.2 | against the standard, rule by rule. Each has a part of the validator, of the compiler and of the types |
| 4 | `Compiler`, `Cells` | 1,613 | 2.4 | the second table above. Take your time with `last`, `target`, `copies` and `clean`, and with who writes which bits of a cell |
| 5 | `Interpreter`, `Store`, `Visit`, `Numerics`, `Trace` | 2,923 | 4.3 | `Fuel` with `pc`, `Words` after a call, what `finally` puts back, and that nothing can trap without `Store.At` before it |
| 6 | `Memory`, `Memories` | 744 | 1.1 | sizes near 2^31 and 2^32, values across two pieces |
| 7 | `Instance` | 390 | 0.6 | the order of what is made, and what a failure in the middle leaves |
| 8 | `Heap`, `Exceptions`, `Lowered`, `LoweredHeap`, `Garbage` | 1,676 | 2.5 | what the collector sees, and when |
| 9 | `Pause`, `Stacks`, `Switching`, `Atomics`, `Joiner`, `NewCode` | 2,391 | 3.5 | what waits while something else runs or goes |
| 10 | `Snapshot`, `SavedStart`, `TwoPlaces`, `KeptFile`, `Loader`, `Signature` | 1,275 | 1.9 | files that somebody changed. The curve in `Signature` needs an expert |
| 11 | `Services`, `ServicesFiles`, `Wasi` | 969 | 1.4 | names and sizes that a program chooses. Then plugins/files/files.c, where the file system is |
| 12 | `Browser`, `Glue`, `Counter` | 1,756 | 2.6 | only with `WASM_BROWSER`. What the browser's engine may do that this core does not, and that each step is counted |
| 13 | `Simd` | 993 | 1.5 | much, and simple: one operation after the other |
| 14 | `Compiled`, `Profile`, `Writer` | 2,087 | 3.1 | only when the game brings compiled modules |
| | all | 21,524 | 32 | |
<!-- end -->

Then `test/Attack/known.txt` for what is still open, [the repairs after the attack](research/2026-12-26-repairs-after-the-attack.md) for where it broke, and `test/Faults/faults.txt`, which has a planted fault for most promises above.
