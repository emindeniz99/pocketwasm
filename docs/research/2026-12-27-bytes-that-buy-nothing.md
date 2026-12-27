# Bytes that buy nothing: 6.6 KB less in Tiny

2026-12-27, on 4bf83133. The question: which bytes of Tiny are not the work itself? Measured as a game for ARM64 with Android's `-Os`, zipped, with Unity's il2cpp 6000.0.

**Tiny went from 131.4 to 124.8 KB at Minimal, and from 129.3 to 126.8 at High.** Nothing got slower: the 25 programs take 1.002 of the time, and the main loop runs the same ARM64 instructions to the last one. No part and no function of the API went.

On the same day the files of WASI left Tiny. With both, at dd76cc30, it is 114.0 KB at Minimal and 117.1 at High; without this work it was 120.2 and 119.5.

| What | Minimal | High |
|---|---:|---:|
| The texts of `[Tooltip]` stay in the editor | -770 | 0 |
| `Ints.Min` and `Max` in the place of .NET's `Math` | -510 | -400 |
| `Frame` finds out about a debug build without `Span.Overlaps` | -560 | -370 |
| The component: its start outside of a `try`, cheaper messages | -960 | -930 |
| The core: exceptions in one place, properties without a hidden setter, methods with an empty body, one `delegate` less | -2,130 | -1,520 |
| The constructor of `Instance` and `Store.Go`: the body outside of the `try` | -1,160 | -1,210 |

The lines are estimates of `gauge.py`, which looks at our code before the linker puts addresses into it, so they repeat. The totals above are real zipped sizes, which jump by up to 3 KB when only addresses move. So one line alone cannot be measured that way: the first try gave 3.3 KB for `Frame`.

## What costs bytes in il2cpp, and what does not

- **A method costs some 60 bytes beside its code:** 45 for its rows in the tables of il2cpp and for unwinding, 16 of metadata. Tiny had 683 of them, so that is a third of it. An automatic property with a private setter is two methods and three attributes.
- **A `try` around a long body.** clang gives each check of null and of an array in it a jump and a table entry of its own; outside it shares one for the whole method. The constructor of `Instance` had 82 of them. Its body in a method of its own: 1,080 bytes less.
- **A generic method of .NET that nothing else in the game uses.** It comes with a second, shared copy and with rows in many tables. `!=` between two `Span` was 5 KB of code, `==` was there already.
- **`Math.Min` and `Max`:** `Math` has static fields, so each call asks first whether they are there.
- **A text of five or more pieces** joined with `+`: C# makes an array, 150 bytes of code. Four pieces are one call, and `+=` for the rest another one.
- **A `delegate` type of our own** brings `BeginInvoke`, `EndInvoke` and a wrapper for native code. A `Func` does without: 550 bytes less.
- **`[MethodImpl(AggressiveInlining)]` on a longer method:** with `-Os` clang does not inline it, and it is there twice. A call from C# takes 34 ns with `-O3` either way.
- **Attributes with texts** stay in the game. `[Conditional("UNITY_EDITOR")]` on the attribute's class keeps them out.
- **Not worth it, measured:** the three dictionaries as one type (0), a list as an array (-76), the attribute for il2cpp's checks only in one of the two assemblies (-90).

A warning from the tests: a `partial void` without a body takes its arguments with it. `At(f, pc++)` then no longer counts.

## Pausing and stacks

They are two things. Without pausing Tiny is 11.7 KB smaller, without stacks 7.9, and without both 18.4: they share 1.2 KB. Pausing is mostly `Store.Go`, the moving of registers, `Execution`, `Pending`, and in the component the calls over many frames.

Both move the registers and frames of a call away and back, each with code of its own (`MakeRoom`, and `Cut` with `GoOn`). One mover for both would save some 200 bytes. Not done: it is the most delicate code of both.

## What is left, and why it stays

| Item | Bytes, about | Why |
|---|---:|---|
| The names and values of the 101 constants in `Op` | 1,300 | C# keeps each `const` of a class. Only bare numbers in the source would save them |
| The component `WasmSavedStart` in a build without saved starts, as Tiny is | 850 | A scene that has it would lose it. It then starts the module each time |
| `Call` as a struct: each of its 12 methods has a second one in front | 550 | Extension methods would do without, and code that names `WasmCore.Call` in full would break |
| `Frame` | 500 | Without it a debug build of a phone can run out of stack |
| The class `NameHash` | 600 | Names of a stranger's module could all fall into one place of a dictionary |
| The messages | 2,700 | Whoever gets a trap from a phone needs them |

The files of WASI left Tiny on the same day, in a change of their own: `FileStream.SetLength`, `Flush` and `File.Delete` had brought 3 KB of .NET's code, not zipped.

So 10 KB are not there without taking something away. What remains is the main loop, the translation to register code, the validator, reading a file and linking.

## Do it again

```sh
cd docs/research/scripts/tiny
./build.sh none; ./build.sh before "" OTHER_CHECKOUT; ./build.sh now   # a minute and a half each
python3 gauge.py before now       # what changed, without the jumps of the zipped size
python3 diff.py before now        # which functions
dotnet run unused.cs -- ~/.cache/csharp-wasm-core-bench/tiny/now/engine/WasmCore.dll   # what nothing uses
```

The programs hold Unity's code: never publish them.
