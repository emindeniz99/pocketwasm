# A second switch in the main loop, written by a script

**Copies of the `switch` behind the eight most common cells save 26 to 61 % of the jumps that are taken in an Android build (`-Os`). With `-O3` it lies between 30 % fewer and 8 % more.** The loop stays written once in C#, and a script makes the copies. Whether that is time, only a phone can say: the project for that is ready.

| | today | with 8 copies |
|---|---:|---:|
| Jumps that are taken, ARM64 `-Os`, QuickJS | 100 | **73** |
| the same with `-O3` | 100 | **92** |
| Instructions, ARM64 `-Os` / `-O3`, QuickJS | 100 | 105 / 109 |
| Time on x64, 25 programs | 100 | **106** |
| Time in .NET 10 / Mono, the editor | 100 | 102 / 99 |
| Bytes in a game, zipped | | +0.3 to +1.1 KB |

**Recommendation:** run it on the Moto, the M2 and the iPad. Take it for iOS and Android only, and only when it saves 5 % of the time there. On x64 it costs 6 %, so a PC, .NET and the editor keep the loop of today. Until the devices have spoken nothing goes into the core.

---

## Why a second switch

On ARM64 clang writes one indirect jump for the whole loop. Each cell ends with a jump to that place, and from there goes the next one. The [report from the devices](2026-12-26-combined-form-on-devices.md) found that Apple's large cores wait there for more than half of the time. It put the `switch` once more behind 8 cells, in the C++ that il2cpp writes: 18 and not 9 % less time on the M2, 35 and not 31 % on the Moto. The package may not touch that C++, so this does it in C#.

[twice.py](2026-12-27-a-second-switch-from-csharp/twice.py) reads `Store.Run` and writes the next step again behind the cells that it is told. The eight are `AddConst`, `i32.load`, `i32.add`, `Copy`, `i32.xor`, `BrIfNot`, `Const` and `i32.load8_u`: 52 % of all cells that run in the loads. They are the same as on the devices.

## The shapes

- **full:** the whole `switch` behind each of the 8 cells. All cases are labels in the large one.
- **sixteen:** the same behind 16, one of them the place where all jumps end.
- **few:** behind each of the 8 a `switch` that knows only these, and goes to the large one with all others.
- **front:** a small loop in front of the large one. C# has no jump into a `switch` from outside, so it has bodies of its own, and only for the 7 cells that do not jump.

| Against the loop of today | `-Os`: instructions, full | jumps, full | jumps, sixteen | `-O3`: instructions, full | jumps, full | jumps, sixteen |
|---|---:|---:|---:|---:|---:|---:|
| C loop 6000 | 0.95 | **0.39** | 0.37 | 1.05 | **0.70** | 0.62 |
| C fib 14 | 1.05 | **0.74** | 0.72 | 1.15 | **0.97** | 0.99 |
| C sort 150 | 1.02 | **0.70** | 0.63 | 1.06 | **0.89** | 0.86 |
| C planets 50 | 1.01 | **0.72** | 0.74 | 1.06 | **1.08** | 1.09 |
| QuickJS small-script | 1.05 | **0.73** | 0.68 | 1.09 | **0.92** | 0.89 |
| Lua small-script | 1.05 | **0.73** | 0.67 | 1.10 | **0.92** | 0.88 |
| Event offer | 0.99 | **0.73** | 0.74 | 1.05 | **0.96** | 1.01 |
| Event hunt | 0.99 | **0.72** | 0.73 | 1.06 | **0.97** | 1.01 |

Counted by [jumps.sh](2026-12-27-a-second-switch-from-csharp/jumps.sh) with qemu. 1.00 is the loop of today, at 539e6c45.

**few and front are out.** `front` runs more instructions everywhere and takes more jumps in seven of eight. `few` saves jumps at `-Os`, but fewer than `full`, for more instructions, and at `-O3` it takes more of them in seven of eight. Here at `-Os`:

| | instructions, few | jumps, few | instructions, front | jumps, front |
|---|---:|---:|---:|---:|
| C loop 6000 | 1.09 | 0.53 | 1.26 | 0.97 |
| C fib 14 | 1.15 | 1.01 | 1.20 | 1.04 |
| C sort 150 | 1.09 | 0.85 | 1.26 | 1.06 |
| C planets 50 | 1.06 | 0.83 | 1.44 | 1.33 |
| QuickJS small-script | 1.15 | 0.96 | 1.29 | 1.15 |
| Lua small-script | 1.15 | 0.96 | 1.27 | 1.13 |
| Event offer | 1.06 | 0.84 | 1.33 | 1.18 |
| Event hunt | 1.06 | 0.83 | 1.33 | 1.18 |

| | full | few | front | sixteen |
|---|---:|---:|---:|---:|
| Time on x64, `bench/layouts.sh` | 1.06 | 1.17 | 1.29 | 1.11 |
| .NET 10, [editor.sh](2026-12-27-a-second-switch-from-csharp/editor.sh) | 1.02 | 1.12 | 1.14 | 1.07 |
| Mono, the same | 0.99 | 1.00 | 1.05 | 0.99 |
| Bytes, High, `-O3` / `-Os` | +626 / +1,114 | +249 / +972 | -82 / +78 | +325 / +1,702 |
| Bytes, Minimal, `-O3` / `-Os` | +705 / +320 | +588 / +409 | +166 / -108 | +326 / +1,559 |
| `Store.Run` in IL, 9,553 bytes today | 26,059 | 10,738 | 10,137 | 42,405 |
| clang for `WasmCore.cpp`, 1.3 s today | 1.6 s | 1.2 s | 1.2 s | 1.9 s |

- **x64 loses** because clang already writes the jump behind each cell there. A copy only adds code.
- **.NET 10** has a limit from which on it no longer optimizes a method, 60,000 bytes of IL if nobody changed it; that number was not checked here. The times show that sixteen copies are below.
- **The time of il2cpp itself** was not measured alone.

## How sure this is

- **A single count of jumps depends on luck.** Between two states of the core today the loop with `-O3` went from 4.16 to 3.57 million jumps in QuickJS, with the same one indirect jump: clang had laid out the cases in another order. So 8 % at `-O3` says little, and 27 % at `-Os` more.
- **The clang here is not that of the NDK or of Xcode.**
- **qemu counts and does not time.** The copies add instructions, and only a processor says what a jump is worth.
- `full` and `sixteen` pass the official tests of 3.0, those of `test/Spec/own`, 2,250 random modules and `test/Safety`, on .NET.

## For the devices

[players.sh](2026-12-27-a-second-switch-from-csharp/players.sh)` OUT` makes one Unity project with the core five times, each in a namespace of its own, so one app compares them. Its first lines have the commands to build, start and read it. It compiles here with Unity's assemblies; no Unity has built it and no device has run it. `one` and `full` are enough for the decision, by turns, three starts each.

## How it would stay honest in the source

1. `Store.Run` moves into a file of its own, `Loop.cs`, and stays the only loop that anybody edits.
2. `twice.py` writes `LoopTwice.cs` from it. `#if UNITY_IOS || UNITY_ANDROID` takes that one, everything else takes `Loop.cs`.
3. `tools/checks.py` makes the copy again and fails when the file is another one. Its rule about the place of the next cell reads `Loop.cs`. A copy only takes the next cell with `Cell.At`, which moves the place by 1, as at the head of the loop.
4. **The price:** .NET would not run the loop of the phones any more, and most tests run there. So `test/check.sh` needs a part that builds with the copy, for the official tests, the random modules and `test/Safety`.

## What was not done

- No device, no Xcode and no NDK.
- Another choice of cells than by how often they run. The pairs in `bench/profile.py` could choose better.
