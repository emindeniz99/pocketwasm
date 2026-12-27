# Two build flags for the whole game: not taken

**Not taken.** The owner decided on 2026-12-27 that we tell nobody to change the build flags of their game: Unity's defaults with the stripping level Minimal are what counts. This note keeps what was measured until then, for [what Tiny weighs](2026-12-26-what-tiny-weighs.md#flags-for-the-whole-game).

`--compiler-flags=-fno-asynchronous-unwind-tables --linker-flags=-Wl,--pack-dyn-relocs=android` by `PlayerSettings.SetAdditionalIl2CppArgs`, on a Moto G Play 2024 with Android 14.

| KB | APK before, after | `libil2cpp.so` | `.rela.dyn` |
|---|---:|---:|---:|
| a small game, 6000.3 | 12,482, 12,287 | 9,057, 7,671 | 1,293, 117 |
| a small game, 2022.3 | 8,306, 8,158 | 9,346, 8,216 | 1,242, 112 |
| [unity/Trial](../../unity/Trial), 6000.3 | 79,785, 79,398 | 16,367, 13,631 | 2,520, 213 |

- Both flags arrive. In 2022.3 the first one changes nothing: its clang writes no such tables for ARM64.
- The start takes as long as before, 3.1 to 3.2 s to the first scene in both, and the whole trial is right, 23 of 23 parts.
- Exceptions, their traces and three kinds of crash say the same as before, with the same frames.
- The 22 loads are as fast, 25 % faster with the tick for the main loop and as fast with the flags beside it.
- Android before 6 (API 23) cannot read the packed form. A new project of 2022.3 begins with API 22.

[Tell.cs](scripts/game-flags/Tell.cs) throws and crashes, [sections.py](scripts/game-flags/sections.py) reads the library.
