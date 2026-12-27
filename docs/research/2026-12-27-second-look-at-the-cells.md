# A second look at the cells

A review of the fast form at a5e78c37 (its own report, `2026-12-26-cells-in-the-core.md`, comes with it) by somebody who knows the core and did not write this part. The question was whether the main loop can read behind the code of a function, now that it takes each cell without a check in a program of IL2CPP.

**At a5e78c37 it cannot. Both rules hold at each place that I found. The commit after it, a746fc2d, breaks the second one,** see below. The look found two other things: a hole in the joiner, which is older than the cells and is repaired, and a function that stays broken when .NET runs out of memory at one moment.

## The two rules

*Each function ends in a cell that does not go on, and whoever moves the place by anything but 1 looks whether it is in the array.*

| Where the place comes from | What looks |
|---|---|
| a jump, a table of jumps, a comparison with a jump, `AddBr` | `Taken`. A sum that is too large for an `int` becomes negative, and the comparison without a sign finds that too |
| a constant of two cells, each operation of `Rare`, and those of it that jump | `Taken`, with a way of 0 |
| back from a function, from C#, from a stack, from a handler of an exception, and each call that was paused | `Go`, through `Resume` |
| the start of a function | `Go`, through `Enter` or `Store.Begin` |
| the second cell of an indirect call, the entry in a table of jumps, both cells of `Rare` | they are read as `c[pc]`, with the check of C# |

**The code always comes from three places.** `Compiler.Compile` adds the last cell itself. The two functions of `Stacks` are written by hand: they end in `Return`, and the places 4, 6 and 9, at which they go on, are in their array. The function that lets others go on has the one cell `GoOn`, which goes to `Resume`.

**Code that is missing or was replaced.** Only `Function.Set`, `Store.Drop` and `Compile` write it. `c` and `pc` are variables of `Run`, so the loop goes on in the array that it looked at, whatever happens to the function. `Go` reads the length of `c`, so it finds an array that is not there. `Drop` runs in two cases: `Instance.Link`, which refuses while anything runs or waits, and the joiner, see below.

**A state that comes back** has no place in it: `Store.Idle` refuses to save or load while a call is paused or a stack stands. `Lowered.cs` moves no place either.

**The registers.** The window is made with `new Span(s, fp, 4096)`, and .NET looks there whether it fits. So a wrong `fp` ends in a trap, whatever `Enter` compared before. [Registers that begin small](2026-12-27-registers-that-grow.md) keep that: the array always has 4,096 more than a function may use, also after it grew.

`tools/checks.py` looks for an operation that moves the place and goes on without `Taken`. That is the right guard for the next one who writes an operation.

## Found in a746fc2d, the commit after this look: a jump far ahead ends the process

**Do not join a746fc2d without this repair.** That commit lets a jump forward go on without steps, and asks with a sign:

```csharp
if (Fuel < pc || (uint)pc >= (uint)c.Length)
{
    if (go >= 0 && pc < c.Length)      // wrong
    if (go >= 0 && (uint)pc < (uint)c.Length)      // right
        break;
```

With a length near 2^31 the sum is negative. That is less than the length of the array, so the loop takes a cell from in front of it. In a program of IL2CPP nothing checks that: `test/il2cpp.sh safety` ends with a segmentation fault in `edges`, where `Damaged` gives cells such lengths. On .NET all tests are right, for .NET checks. No module can get there while the compiler is right, but the second rule is there for the day when it is not. `tools/checks.py`, line 74, has the wrong line as the right one, and two entries of `test/Faults/faults.txt` name it: they change with it.

`test/check.sh` does not run the IL2CPP tests, so nobody saw it. **Whoever changes `Store.Run` has to run `test/il2cpp.sh safety`.**

## Found: a joined module could go while it ran

**A module that may join others could call C# functions that only another plugin of the same store was given.** This is in the core of today too, and it is repaired there (`Joiner.cs`).

1. A joined module A lets go of itself. Its code stays, because one of its functions waits.
2. A calls the joiner directly. `Settle` looked at the frames of functions that wait. The one that runs is in none, so the code of A went.
3. The first module joins B. A function of B gets the number of the one of A that still runs.
4. A calls something and comes back. The main loop looks up the number, and goes on in the code of B, at the place where A was.

That place can be the middle of a constant of 64 bits. The constant is then a cell, and B chose it: a call of any function of the store. In the trial it called a function of C# that another instance had. No check of arrays sees that, and both rules hold all the time.

A second way led there: a joined module whose start function makes a stack and then fails. Its code went at once, and the stack stayed.

Now the instance that calls the joiner counts as one that runs, and a module that failed goes by the same rule as one that was let go. Both ways are tests in `test/Safety`, with a planted fault each. All 16 faults of the joiner are noticed on the core with cells too. **A game was open to this only with a `Joiner` for a module that it does not trust, and another instance in the same store.**

## Found: a function that stays broken

`Compile` sets `f.Frame` before `f.Code`. `Enter` used to ask whether there is code, and now it only looks at `Frame`. When .NET has no memory for an array between the two, the function has a size and no code. Each later call ends in "a fault of the core", where the core of today compiles it again. Nothing is read outside of an array.

The repair is to set `Frame` last. The patch for the registers has it. I tried the state with reflection, and not a device without memory.

## Found: a few steps too many

When a stack of a plugin begins and its slice has no steps left, `Store.Turn` gives the place of `resume` back as steps, at most 9 each time. The slices get a little longer, and no limit moves. The patch for the registers changes this line anyway.

## What I did not look at

The compiler: whether the steps that it joins do the same as before. The random modules and the official tests are for that. Builds with `WASM_SWITCHING` I only read, and Unity's own C++ of `Store.Run` I did not read.
