# One thread for all stores

**Plugins that ask each other through the game now share the stack and the steps of one call.** Before, each `Store` counted for itself: a ring of five plugins ended the app, and one plugin that asked an endless one 100 times took 100 times its steps ([five partners in one game](2026-12-27-many-plugins.md)).

## The rules

1. **Depth.** A call from C# goes on counting from the store that calls, and the smallest `Limits.Nesting` of all of them holds.
2. **Steps.** The plugin that is asked gets what the one that asks has left, less a 64th, or its own `Limits.Fuel` when that is smaller. The one that asks pays for what was used.
3. **Once.** When A asks B and B asks A again, A pays when B's answer comes, and not twice.
4. **A frame** of a call in slices may take as long as one whole call, as before. Asking others does not make it longer.
5. **Another thread** has a stack of its own and steps of its own.

The 64th is the rule of [Ethereum](https://eips.ethereum.org/EIPS/eip-150). Without it, one endless partner would end each plugin that asks it, because nothing would be left to handle the error with.

## How

`Visit.cs` has one `[ThreadStatic]` field, `Store.here`: how many calls from C# stand on this thread, the smallest `Limits.Nesting` of their stores, and the store whose call was the newest. `Store.Call` and `Store.Go` look at it, and put it back in their `finally`. It is the only static field of the core that changes. The components had a count of their own for the same purpose (`Tasks.deep`), and use this one now.

## What it costs

A call from C# as IL2CPP code, x64, the median of 14 rounds in turn:

| | without | the first form | now |
|---|---:|---:|---:|
| into a module | 24.1 ns | 39.1 | **34.4** |
| into a module that calls a C# function | 52.0 | 69.2 | 60.2 |
| which calls the same store again | 70.8 | 100.5 | 93.7 |
| or another store | 71.6 | 119.2 | 124.4 |

- **What is left** is mostly the look-up of the thread, some 5 ns, and plain writes. The very first version looked the thread up three times and took 32 ns more.
- **A reference that is written** costs as much as a look-up, because the collector of Unity has to hear of it. So a call that begins alone only writes numbers. The thread remembers its last store behind a `WeakReference`, and writes that only when another one ran before. It keeps no store alive by that.
- **A call of another store** pays for it, 5 ns: it has to find the store that asks.
- **The main loop** pays nothing.
- **Size:** 0.2 KB of *Tiny*, zipped, and 1.2 of the core with all parts, measured with the first form.

A game with 1,000 calls into plugins in each frame pays 10 µs on a PC. No phone was measured.

## What it repaired

- `test/AttackGuests2`, part `partners`: both faults of five stores.
- `test/AttackAround/stack.sh`: two stores in turns take 130 KB of the stack, as much as one. It was twice as much.

One line is new in the list of known faults, for five partners in **one** store: when one of them takes all memory, Lua finds no room to compile a function. It is the old fault of that kind. The registers count against `Limits.Bytes` now, so a little less is over.

## What went wrong on the way

The main loop hands a C# function to `Store.Further` when more than four calls stand on the thread, so that it is not on the stack itself. That way did not know that a function can wait there: nothing could wait so deep, because each store counted for itself. With one count it can, and then the function that had called was lost. The long run of `test/AttackTasks` found it, in 159 of 300 mixed games. The quick tests had all been right.

## Tests

On d51e4032, together with [the small registers](2026-12-27-registers-that-grow.md): `test/check.sh core safety guests compiled` and `test/il2cpp.sh safety stacks use`, all right. Against that state without both:

| | before | with both |
|---|---:|---:|
| 25 programs as IL2CPP code, x64, mean of four layouts | 1.000 | 0.988 |
| instructions of the main loop on ARM64: loop, calls, sorting | 1.000 | 0.948, 0.994, 0.999 |

126 of 128 planted faults were noticed on an earlier state. The two others are repaired. One aimed at a line that only builds with modules as C# still have. The other was a gap since the cells: no test gave a module all steps that there are and let it jump far.
