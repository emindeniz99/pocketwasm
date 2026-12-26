# The repairs on a phone, and a debug build

Measured on 2026-12-26 on a Moto G Play 2024 (Android 14) with the core at f9af4062a, [unity/Trial](../../unity/Trial), Unity 6000.3.27f2, stripping High. The iPad was locked and waits.

**All that was wrong on the Moto is right now. A debug build is found, and its 50 turns fit five times into the stack of the main thread.**

## Release: 6 of 6 parts right

| Part | Before | Now |
|---|---|---|
| spec, spec-slices, spec-compiled | 4 wrong of 64,450 | **0 wrong,** 1,315 modules ran as C# |
| network | the header with `ü` | **right,** 20 of 20 lines in 0.2 and in 0.3 |
| converter, new | | right: 87 tests of the side of C#, 62 programs, 0 wrong |

**Cookies.** The server gave one with each answer:

| Request | Cookie |
|---|---|
| of a program, after an answer to a program | not sent |
| of the game, after an answer to a program | not sent |
| of a program, after an answer to the game | not sent |
| of a program, with `KeepsCookies` | sent, `from=server` |

A header without a value and one with a parenthesis that does not close: the first is not sent, the second gives `ProtocolError`, with a line in Unity's log. **The converter** needs 113 ms for the first start of `shop-component` (71 KB) on the Moto, in 93 slices of 1 ms, and 1.3 ms when the result is kept.

## Debug: development build, C++ configuration Debug

[Turns.cs](scripts/turns/Turns.cs), one more part, asks `Frame` and measures the stack from the outside.

| | Release | Debug | Expected in Debug |
|---|---:|---:|---:|
| `Frame.Size`, bytes | 48 | **480** | 464 |
| `Frame.IsLarge`, `Limits.Nesting` | no, 250 | **yes, 50** | yes, 50 |
| Modules as C# | run | interpreted | interpreted |
| Each of the first four turns, bytes | 688 | 24,080 | 22,400 or so |
| Each one after them, bytes | 576 | **3,456** | 3,000 |
| All turns that the limit allows, small functions | 144 KB (250) | **255 KB** (50) | 260 KB |
| Turns until the app ends, main thread | 1,663 in the round before | between 259 and 284 | |
| the same on a thread that asks for 512 KB | 1,512 in the round before | between 259 and 284 | |

KB are 1,000 bytes here. So the limit of 50 leaves room for five times as many. 259 turns are some 980 KB: both threads have about 1 MB on Android, whatever a thread asks for. The numbers of clang on Linux hold.

A module that is not compiled in this build is wrong for the trial as it is (`Attached.Last`); my copy says "not compiled to C# in this build" there instead.

**A crash of Unity in this build, not of the engine:** when the trial starts a second time, the app dies while Unity draws the text of the trial, in `FontAsset_CreateFontAssetOSFallbackList`, at the same address 14 times out of 14. No function of the engine is in that call. Without the text on the screen everything above ran. The release build does not do it.

## What waits

The iPad: the same two apps, whose Xcode projects are made, the cells, and the parts in the browser.
