# A start without a stutter, on a phone and an iPad

2026-12-29, the core at 9cfcca8ef, on a Moto G Play 2024 with Android 14 and an iPad Pro 11" with an M5 and iPadOS 27.2.1. Unity 6000.3.27f2, IL2CPP, ARM64, Release, stripping level Minimal. The app asks for 60 frames a second, so no frame is shorter than 16.7 ms.

**The jerk is gone on both.** On the Moto the first start of QuickJS in an app held one frame for 86 ms. Over many frames the longest one is 18 ms, and the player sees nothing. Lua goes from 46 to 18 ms. The engine is ready later for it: QuickJS after 0.38 s in place of 0.10.

**On the iPad** the first start of QuickJS from a file lost one frame, 33 ms. Now it loses none: 16.7 ms, ready after 0.17 s in place of 0.05.

**The whole trial is right on both with this core: 23 of 23 parts, and 52 of 52 later plugins.**

## The longest frame on the Moto

In ms, the median. *The first start* is the only one that the app makes: what a player meets. *Twenty starts* is the table of [the page about the design](2026-12-28-design-no-stutter.md#measure-it-on-a-phone-or-an-ipad), the first of its two runs; the second differs by 3 ms at most. That table leaves the first start of the app out.

| | first start, one frame | **first start, many frames** | twenty starts, one frame | twenty starts, many frames |
|---|---:|---:|---:|---:|
| QuickJS, a file on the device | 86.3 | **17.9** | 68.5 | 18.5 |
| QuickJS, a file of the project | 58.0 | **17.6** | 44.3 | 18.6 |
| QuickJS, writes its kept start | 81.1 | **25.5** | | |
| QuickJS, from its kept start | 38.2 | **17.3** | 20.4 | 17.5 |
| Lua, a file on the device | 45.5 | **17.7** | 38.6 | 18.3 |
| Lua, a file of the project | 40.6 | **17.4** | 29.2 | 17.6 |
| Lua, writes its kept start | 48.7 | **17.6** | | |
| Lua, from its kept start | 30.7 | **17.0** | 17.4 | 17.5 |

- **One frame is still lost** when QuickJS writes its kept start, once for each version of a script: 19.5 to 29.1 ms in six starts. The design expected that.
- **The time until the engine is ready,** first start, from a file: QuickJS 377 ms in place of 100, Lua 214 in place of 50. From a kept start 67 and 82 ms, in place of 47 and 34.
- **86 ms and not the 100 to 134 of [the night](2026-12-28-a-night-on-a-phone.md#what-else-the-night-shows):** that was another app with another script. So the two numbers are not before and after; the columns here are.
- The first starts are six for each row, four or five for *from its kept start*, by turns, two seconds after the app began. [first.patch](2026-12-29-a-start-without-a-stutter-on-a-phone/first.patch) is what they need in `Frames.cs`; the Moto had an earlier form of it.

## The longest frame on the iPad

Its screen can show 120 frames a second. An app gets 60 unless it asks for more, so the first starts were measured at 60, and the twenty starts at both. At 120 no frame is shorter than 8.3 ms. In ms, the median.

| | first start, one frame | **first start, many frames** | twenty starts, 60 a second: one frame | many | twenty starts, 120 a second: one frame | many |
|---|---:|---:|---:|---:|---:|---:|
| QuickJS, a file on the device | 33.3 | **16.7** | 22.6 | 16.7 | 24.1 | 8.4 |
| QuickJS, a file of the project | 20.5 | **16.8** | 16.7 | 16.7 | 14.4 | 8.5 |
| QuickJS, writes its kept start | 33.3 | **16.8** | | | | |
| QuickJS, from its kept start | 16.7 | **16.7** | 16.7 | 16.7 | 8.4 | 8.4 |
| Lua, a file on the device | 17.9 | **16.7** | 16.7 | 16.7 | 12.7 | 8.5 |
| Lua, a file of the project | 16.7 | **16.7** | 16.7 | 16.7 | 9.0 | 8.4 |
| Lua, writes its kept start | 20.1 | **16.7** | | | | |
| Lua, from its kept start | 16.7 | **16.7** | 16.7 | 16.7 | 8.4 | 8.4 |

- **At 120 frames a second it helps more:** in one frame QuickJS from a file takes the time of three, and over many frames none is lost. The worst of all starts over many frames was 8.8 ms.
- **At 60 the iPad needs it for QuickJS from a file, and hardly for the rest.** Writing the kept start loses no frame here.
- The first starts are three or four for each row.

## The whole trial

| | Moto | iPad |
|---|---|---|
| the whole trial | 23 of 23 parts right, in 16 minutes | 23 of 23 parts right, in 6 minutes |
| the app with the ticks of *Tiny*, and what a server brings later | 52 of 52 right, 11 s | 52 of 52 right, 1.3 s |
| a game in QuickJS, in Lua, in Python, ms, one start | 174.1, 105.7, 181.4 | 20.1, 13.0, 20.8 |

The Moto's battery stayed at 26 to 28 °C and it reported no heat; the iPad does not say.

The games are within 2 % of [yesterday's](2026-12-28-the-last-run-on-two-devices.md) on both.

## What a stranger would stumble over

All three are repaired with this page:

1. **The steps for measuring the start ended at the first one:** `Scripts have compiler errors`. `Frames.cs` needs the tick that `FramesEditor.Prepare` sets, and Unity runs no `Prepare` while a file does not compile. Now the file is empty without the tick.
2. **`TINY=1 unity/Trial/make.sh` made a project that Unity does not build:** `script class layout is incompatible between the editor and the player`, for `PocketWasm.Item`. The project told the package to leave the ticks alone, so the editor had all parts and the app those of *Tiny*. Now that project gets the ticks of a new project in both.
3. **[live-game.md](../live-game.md) said that no phone has run the kit.** A Moto and an iPad have.

The second could meet a game too, if it gives ticks of the package to a build alone, with `extraScriptingDefines`. Ticks from the page *Project Settings > WebAssembly* are the same in both. This was not tried in a game.

## What was not run

- An iPhone: nothing of this page ran there.
- The first starts at 120 frames a second.
- The start inside a real game, where a frame has other work too, and a start from a server.
- The engines as C#: neither the trial nor `Frames.cs` has them in this core.
- An Android phone with 90 or 120 frames a second, and Unity 2022.3 for the start.
