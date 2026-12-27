# Flags for the whole game, on a phone

2026-12-27. The two flags of [what Tiny weighs](2026-12-26-what-tiny-weighs.md#flags-for-the-whole-game), in APKs of Unity 2022.3.62f3 and 6000.3.27f2, on a Moto G Play 2024 (Android 14), and what of them there is for iOS (Xcode 27.2).

**On Android take both, for games that begin with Android 6 or later. They make a small game's APK 150 to 195 KB smaller and [the trial's](../../unity/Trial) 387 KB, and nothing else changes: not the start, not the speed, not what an exception or a crash says. Leave `-Oz` alone: the interpreter takes 2.4 times as long. On iOS both are there already or mean nothing.**

## Android: do they arrive, and what do they bring?

A small game: the package, one module, Minimal stripping. KB.

| 6000.3 | APK | `libil2cpp.so` | zipped | `.eh_frame` | `.rela.dyn` | it begins with |
|---|---:|---:|---:|---:|---:|---|
| as Unity builds it | 12,482 | 9,057 | 2,777 | 1,015 | 1,293 | |
| `-fno-asynchronous-unwind-tables` | 12,437 | 8,846 | 2,735 | 804 | 1,293 | |
| `--pack-dyn-relocs=android` | 12,332 | 7,882 | 2,623 | 1,015 | 117 | APS2 |
| **both** | **12,287** | **7,671** | **2,579** | 804 | 117 | APS2 |
| both, with `android+relr` | 12,335 | 7,577 | 2,626 | 804 | 15 | APS2 |
| both and `-Oz` | 12,204 | 7,264 | 2,495 | 885 | 116 | APS2 |

| 2022.3 | APK | `libil2cpp.so` | zipped | `.eh_frame` | `.rela.dyn` |
|---|---:|---:|---:|---:|---:|
| as Unity builds it | 8,306 | 9,346 | 2,988 | 795 | 1,242 |
| `-fno-asynchronous-unwind-tables` | 8,306 | 9,346 | 2,988 | 795 | 1,242 |
| `--pack-dyn-relocs=android`, **and both** | **8,158** | **8,216** | **2,837** | 795 | 112 |
| both and `-Oz` | 8,088 | 7,825 | 2,772 | 902 | 112 |

| [unity/Trial](../../unity/Trial), 6000.3, High | APK | `libil2cpp.so` | zipped |
|---|---:|---:|---:|
| as Unity builds it | 79,785 | 16,367 | 4,650 |
| **both** | **79,398** | **13,631** | **4,255** |

- **In 2022.3 the first flag does nothing.** Its clang writes no such tables for ARM64: the library is the same to the last byte. It does no harm.
- The comma in `-Wl,--pack-dyn-relocs=android` is no trouble, though il2cpp's help says that commas separate values.
- `relr` packs better and zips worse, and wants a newer Android.

## Does the game notice?

| | as it is | both | both and `-Oz` |
|---|---|---|---|
| Starts on the Moto, 2022.3 and 6000.3 | yes | yes | yes |
| From the process to the first scene, ms, median of 10 | 3,164 and 3,177 | 3,136 and 3,144 | not comparable |
| `am start -W`, ms | 240 and 252 | 216 and 248 | |
| Whole trial, with the official tests and Stacks | 23 of 23 parts | 23 of 23 | 23 of 23, with the faster loop |
| An exception that is caught, with an inner one and a `finally` | | the same text | a function is missing in the trace |
| `NullReferenceException`, `new StackTrace()` | | the same | the same |
| An exception that nobody catches, in Unity's log | | the same | |
| A wrong address, `ForceCrash(AccessViolation)`: frames in the log | 30, 31 (2022.3); 19, 20 (6000.3) | the same number, through the same libraries | |
| `ForceCrash(Abort)` | 32; none in 6000.3 | the same | |

Reading the packed addresses costs nothing that can be seen among 3 seconds. The lead's page says that a report from the middle of a function can have fewer lines. That did not happen in these three crashes, whose frames all stand at calls; a profiler that stops anywhere was not tried.

### The 22 loads

Three rounds by turns, geometric mean, 6000.3:

| | without the tick "Faster main loop" | with it |
|---|---:|---:|
| as Unity builds it | | **-25 %** |
| both flags | +5 % | **-25 %** |
| both and `-Oz` | **+143 %** | **+100 %** |

The 5 % are where the functions stand and not the flags: the machine code differs by 168 of 7.2 million bytes, and with the tick nothing is left of them.

**`-Oz` is no choice for a game with this engine,** and hardly for another one: it asks clang to call small functions rather than to copy them, and what is slow here is all the C# of the game. The small loop took 165 ms and not 62 in 6000.3, and 230 in 2022.3.

## iOS

From the builds alone. The framework without its symbols, KB:

| | 6000.3 | zipped | 2022.3 | zipped |
|---|---:|---:|---:|---:|
| as Unity builds it, iOS 15 | 14,182 | 5,649 | 13,721 | 5,419 |
| `-fno-asynchronous-unwind-tables` | 14,182 | 5,649 | 13,721 | 5,419 |
| `-no_fixup_chains`, as before iOS 13.4 | 14,213 | 5,654 | | |
| `-Oz` | 12,940 | 5,262 | 12,656 | 5,128 |

- **There are no such tables.** Apple's compiler writes `__unwind_info`, 184 KB, and 1 KB of `__eh_frame`.
- **The addresses are packed already:** "chained fixups" come with the deployment target.
- `-Oz` would bring 290 to 390 KB, and the interpreter takes 3.2 times as long on the large cores of an M2 and 2.1 times on the small ones.
- Android's linker flag in the settings does not break an iOS build: `SetAdditionalIl2CppArgs` is for all platforms, and il2cpp makes a library there and links nothing. WebGL and the desktop were not tried.

## Recommendation

A tick "Smaller machine code on Android", off at first:

- `--compiler-flags=-fno-asynchronous-unwind-tables --linker-flags=-Wl,--pack-dyn-relocs=android`
- Only while an Android build runs, and taken back after it, as the faster loop does with its argument. Both together were tried: a build with the tick and the flags has the loop, and all 22 loads are right.
- **Only with `minSdkVersion` 23 or more.** An older Android cannot read the packed form, and the game would not start. A new project of 2022.3 has 22, so the page has to say why the tick does nothing there. In 6000.3 it is 25.
- `-Oz` not at all.

## Again

[Builds.cs](scripts/faster-loop/Builds.cs) with `X...` as an option takes the flags from a variable `FL_X_...`; [Tell.cs](scripts/game-flags/Tell.cs) throws and crashes; [sections.py](scripts/game-flags/sections.py) reads the library.

Not tried: a phone with Android 6 or 7, Play's own crash reports, and a large game.
