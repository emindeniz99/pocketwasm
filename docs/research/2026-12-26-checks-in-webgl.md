# Checks of arrays in WebGL: repaired, and shown without a browser

Measured on 2026-12-26 with il2cpp, UnityLinker and emscripten of Unity 6000.0.85f1 on Linux, stripping High, `-O3`, and Chromium 159 without a window. The hole is described in [webgl-and-a-verifier.md](2026-12-26-webgl-and-a-verifier.md).

**Unity leaves out the checks of arrays and of null in a WebGL build, unless a game changes a setting. Two lines on the assembly of the core bring them back. On other platforms they change no code.**

## Where the attribute has to stand

I gave a program of 15 functions to the il2cpp of four editors, without its switches `--emit-null-checks` and `--enable-array-bounds-check`, and counted functions without a check.

| Unity | no attribute | on each outer class | on the assembly |
|---|---:|---:|---:|
| 2021.3.9 | 15 | 9 | **0** |
| 2022.3.9 | 15 | 9 | **0** |
| 6000.0.85 | 15 | 9 | **0** |
| 6000.6.9 | 15 | 9 | **0** |

On a class it misses the classes and structs inside of it, lambdas, iterators and async functions, because the C# compiler makes a class of its own for each. Nobody can write an attribute on those. So "on every class" would have looked complete and was not. The name has to be `Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute`: in another namespace il2cpp does not see it.

## What the setting takes away, and what it does not

| | Without the switches | The core |
|---|---|---|
| Bounds of an array, also of two dimensions, and `ref` to an element | no check | asks for it |
| Null | no check. In WebAssembly address 0 can be read and written | asks for it. A damaged module that nobody validated runs into null in `Compiler.Objects` |
| Division by 0, and the smallest number by -1 | never checked, on no platform. WebAssembly stops the page | `Numerics` and `Compiled` look themselves |
| `Span`: an index, and making one | checked always, in all four versions | relies on it |
| `string`, `List`, an object of another type in an array, casts | checked in code of .NET, or by a call that is always there | relies on it |
| The end of the stack | a `RangeError` that C# cannot catch | [limits for a browser](2026-12-26-stack-in-webgl.md) |
| No more memory | the page ends | `Limits.Bytes` |

## The tests in such a build

`CHECKS=off test/il2cpp.sh` builds for Linux without the two switches. `test/il2cpp.sh web` builds the official tests with Unity's emscripten and runs them in Chromium.

| | before | now |
|---|---:|---:|
| Official tests 3.0, wrong of 64,201 | 270 | **0** |
| the same in slices | 270 | **0** |
| Official tests 2.0, wrong | 130 | **0** |
| the same 3.0 in Chromium, wrong / writes that went through | 274 / 97 | **4 / 0** |
| `safety` | ends the process | 495 tests and 20,000 damaged modules, **0** wrong |
| `random`, compared with V8 | ends the process, and other results | 12,001 modules, **0** differ |
| Modules as C#: the official tests and the limits | not tried | **0** wrong |
| `use`, `wasi`, `components`, `programs`, `http`, `more`, the attacks | not tried | **0** wrong |

97 is the number that the Mac found with Unity 6000.6.7. The 4 are the signalling NaN that phones have too; since the core makes them quiet by itself, all 64,201 pass in Chromium.

`bench/unchecked.py` reads the C++ of each such build and fails when a function of ours reaches into an array without a check. Known are `N.In` of `Compiled.cs`, whose place is always inside of a piece, and `List.Add` of .NET. In the code from before it finds 374.

## What it costs

**Where the checks were there anyway: nothing.** The C++ of the core is the same, byte for byte, but for the attribute's own constructor: 46 bytes of machine code and 500 bytes of metadata on x64 with `-Os`.

In a browser, against a core that checks nothing:

| | `.wasm` of the speed program | with Brotli | time, mean of 20 programs |
|---|---:|---:|---:|
| no checks | 2,857,810 | 628,880 | 1 |
| arrays | +2,612 | +14,399 | 0.96 |
| **arrays and null, as it is now** | +10,610 | +15,916 | **1.03** |
| the whole program, as *Full Without Stacktrace* | +77,747 | +30,386 | 1.21 |

Best of three rounds, in changing order. A difference of 5% is noise here, as the second line shows. Brotli grows by more than the file does; I did not look for the reason.

## The denser register code

[The cells](2026-12-26-is-our-fast-form-right.md) read registers through `new Span<long>(stack, frame, 4096)`. **That is safe in such a build.** il2cpp writes the comparison of a `Span` in any case, and the constructor compares in code of .NET. Clang takes the comparison away only because an index of 12 bits is always below 4,096. The array of cells itself is an array of the core, so it needs the two lines like all others.

I built `trial.sh` on top of this repair and ran the same: `spec` 0 wrong of 64,201, `random` 0 differ, `safety` 0 wrong, 616 to 1,138 functions and none without a check, and in Chromium the same 4 signalling NaN.

What would break it: reading registers through `MemoryMarshal.GetReference` or `Unsafe.Add`, which nobody checks.

## Files that a game copies

They land in an assembly of the game, where the lines of the core say nothing. So each has the two lines, and does not compile without `Checks.cs` beside it. That turns the checks on for the whole assembly of the game, which is what its own functions need too: `prices[c.Int(0)]` is a read at a place that the module chose.

The attribute is not public. Some packages have a public one of the same name, and two would break the code of a game that uses it.

**Still to do when `[Guest]` joins:** the C# of its runtime is in the assembly of the core and is covered. What its generator writes is in an assembly of the game. The generator can write the same two lines, and the class of the attribute when `compilation.Assembly.GetTypeByMetadataName("Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute")` is null.

## What this does not show

The programs have no engine of Unity around them, and their collector is off for the one run. Flags of emscripten come from the names in Unity's build program, not from a log of the editor. A build of the editor with this repair is still to be tried: [unity/MAC.md](../../unity/MAC.md).
