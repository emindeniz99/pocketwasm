# One thread for all stores

**Plugins that ask each other through the game now share the stack and the steps of one call.** Before, each `Store` counted for itself: a ring of five plugins ended the app, and one plugin that asked an endless one 100 times took 100 times its steps ([five partners in one game](2026-12-27-many-plugins.md)). The code waits for the fast form and is a patch until then.

## The rules

1. **Depth.** A call from C# goes on counting from the store that calls, and the smallest `Limits.Nesting` of all of them holds.
2. **Steps.** The plugin that is asked gets what the one that asks has left, less a 64th, or its own `Limits.Fuel` when that is smaller. The one that asks pays for what was used.
3. **Once.** When A asks B and B asks A again, A pays when B's answer comes, and not twice.
4. **A frame** of a call in slices may take as long as one whole call, as before. Asking others does not make it longer.
5. **Another thread** has a stack of its own and steps of its own.

The 64th is the rule of [Ethereum](https://eips.ethereum.org/EIPS/eip-150). Without it, one endless partner would end each plugin that asks it, because nothing would be left to handle the error with.

## How

`Visit.cs` has one `[ThreadStatic]` field, `Store.here`: the store whose call runs on this thread. `Store.Call` and `Store.Go` look at it, and put it back in their `finally`. It is the only static field of the core that changes. The components had a count of their own for the same purpose (`Tasks.deep`), and use this one now.

## What it costs

| | before | with it |
|---|---:|---:|
| a call from C# into a module, IL2CPP, x64 | 28 ns | 45 ns |
| the same with a C# function in it | 58 ns | 80 ns |
| the main loop | | nothing |
| *Tiny*, zipped, `-Os`, High | 113.2 KB | 113.4 KB |
| the core with all parts | 171.0 KB | 172.3 KB |

A third of the 17 ns is IL2CPP that looks up the thread, and the rest mostly two references that the collector of Unity has to hear of. The first version looked the thread up three times and took 32 ns. A thread that remembers its last store would save two thirds, and would keep that store in memory for ever.

A game with 1,000 calls into plugins in each frame pays 17 µs on a PC. No phone was measured.

## What it repaired

- `test/AttackGuests2`, part `partners`: both faults of five stores.
- `test/AttackAround/stack.sh`: two stores in turns take 130 KB of the stack, as much as one. It was twice as much.

One line is new in the list of known faults, for five partners in **one** store: when one of them takes all memory, Lua finds no room to compile a function. It is the old fault of that kind. The registers count against `Limits.Bytes` now, so a little less is over.

## What went wrong on the way

The main loop hands a C# function to `Store.Further` when more than four calls stand on the thread, so that it is not on the stack itself. That way did not know that a function can wait there: nothing could wait so deep, because each store counted for itself. With one count it can, and then the function that had called was lost. The long run of `test/AttackTasks` found it, in 159 of 300 mixed games. The quick tests had all been right.

## Tests

- **On a746fc2d with its jump repaired and the core at a520211f:** `test/check.sh`; `test/il2cpp.sh safety stacks use tasks`; the 128 planted faults of `Visit`, `Interpreter`, `Pause` and `Store`. All right but two of the faults, which nobody noticed.
- **Those two are repaired in the first patch.** One aimed at a line that only builds with modules as C# still have. The other was a gap since the cells: no test gave a module all steps that there are and let it jump far.
- **On 306c8c56 with the core at 78f59725, as the patches stand here:** `test/Safety`, `Stacks` and `Use`, and `test/il2cpp.sh safety`.

## To take it in

Two patches in [after-the-fast-form](scripts/after-the-fast-form), one after the other with `git apply --3way`, on the fast form at 306c8c56 joined with the core at 78f59725:

| | |
|---|---|
| `1-registers.patch` | [registers that begin small](2026-12-27-registers-that-grow.md) |
| `2-thread.patch` | this page, with its texts in `use.md`, `decisions.md`, `how-it-works.md`, `security-check.md` and the changelog |
