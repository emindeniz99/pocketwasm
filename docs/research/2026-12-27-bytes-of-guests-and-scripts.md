# Guests, scripts and the new cells: 2 KB less, and what they cost

2026-12-27, on bd0e92a9. [The report on Tiny](2026-12-27-bytes-that-buy-nothing.md) found which kinds of code cost bytes and buy nothing. Here the same eyes look at what came after it, and at the parts that Tiny does not have. A game for ARM64 with `-Os`, zipped, il2cpp 6000.0, by `gauge.py`, which repeats to the byte.

**A game with `[Guest]` and signatures is 2.3 KB smaller at Minimal and 1.9 at High. Full without them is 0.4 and 0.2 KB smaller, Tiny stays.** A call between a script and C# takes 0.98 of the time, the mean of 18 kinds by turns in `bench/calls.sh`.

## The cells and the second switch

| | Minimal | High | Their report says |
|---|---:|---:|---:|
| 24 new cells | +1,020 | +1,570 | +1,630, High |
| `LoopTwice.cs` | +680 | +420 | +320 and +1,110 |

At Minimal the zipped metadata got 600 bytes smaller by luck, so 1.6 KB is the fair number there too. Nothing in them is of the kinds below: no `try`, no generic method, no text. Of the new machine code two thirds are the main loop, and the rest chooses a jump (424 bytes, not zipped) or a load (296).

## What went out

| What | Minimal | High |
|---|---:|---:|
| `ScriptHost` and `Packed`: the bodies of `Ask` and of an answer that comes later outside of the `try`, plain loops over a `List`, exceptions made in one place | -1,220 | -1,190 |
| `GuestMemory`, `GuestCalls`, `GuestEnum`: the same | -180 | -160 |
| The generator writes no lambda for a type that uses no other one. This is for each such type of a game; here there are two | -330 | -340 |
| Three members of `Packed` that nobody used | -160 | 0 |
| The component: the answer of a server outside of its `using`. The trace of a function that runs as C# only in builds with such functions | -360 | -240 |

## What was tried and is not worth it

- **A `Func` in the place of the delegate `GuestEnd`:** 75 bytes more at Minimal, 300 more at High. It pays only when the game has the same form of `Func` already.
- **A method for a body of a few lines inside of a `try`,** in `Called` and in the component's calls over many frames: 0 at Minimal, 100 more at High. The method costs what the `try` did.
- **Events with `add` and `remove` of their own:** 8 bytes for each.
- **`Fail.Trap(text)` in the place of `throw Trap(text)`:** up to 70 bytes more for each method. clang does not know that the call never returns, so it keeps what comes behind it ready.
- **`[EditorBrowsable]` on generated members:** 60 bytes in all, and it keeps the lists of an editor short.

## What the game itself pays

An array of a struct, such as `Offer[]`, brings ten methods of il2cpp for its interfaces: 1.9 KB of machine code for each struct, not zipped. The core has no such array. A game that gives scripts a list of many structs pays it once for each type.

## Looked at, and clean

`Loader`, `SavedStart`, `Signature` with `Ed25519`, `GuestShapes`. What is left there is the work, and messages.

## Do it again

```sh
cd docs/research/scripts/tiny
FULL=1 ./build.sh before "WASM_GUESTS;WASM_SIGNATURES" OTHER_CHECKOUT; FULL=1 ./build.sh now "WASM_GUESTS;WASM_SIGNATURES"
python3 gauge.py before now; python3 diff.py before now
```
