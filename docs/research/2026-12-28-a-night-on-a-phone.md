# A night on a phone

2026-12-28, the core at 23353a1f8, on a Moto G Play 2024 with Android 14. Unity 6000.3.27f2, IL2CPP, ARM64, Release, stripping level Minimal. An app that lives like a game ran for seven hours: 1,435,954 frames, 417 minutes with a line each.

**It stays whole.** No wrong result, no crash, no save lost, no line in the log that was not planned. One thing is open: for ten minutes the app ran at 30 frames a second instead of 60, and why is not known.

| The question | The answer |
|---|---|
| Does memory grow after the first ten minutes? | Not that it could be seen. In four hours without an end the process had 210, 186, 183 and 191 MB (median of each hour). What C# holds after a whole collection stayed at 7.2 to 7.3 MB |
| Does the folder grow? | No. What the app and its plugins keep stayed at 544 KB. The folder grew by 37 KB an hour, which is the log of this test |
| Does a frame get slower while the phone stays as warm? | Not slowly: median 16.71 ms and 99 % 16.73 ms in each hour, the scripts of a frame 1.5 ms. But see "Ten minutes at 30 frames a second" |
| Did a save get lost? | No. The app was ended by force four times in the middle of its work. Each time the last save that it had confirmed was there and whole, the last one being number 8,130 |
| Did anything appear in the log that was not planned? | No. 1,290 warnings and errors were planned: the bad plugins, and sounds that this app does not have |

![Seven hours: the memory of the process and what C# holds stay level, the time of a frame is 16.7 ms except for ten minutes](2026-12-28-a-night-on-a-phone/night.svg)

The battery had 27 to 28 °C all night, on the charger, and Android reported no heat. The process falls from about 215 to 185 MB in each run because Android moves some 65 MB of it into compressed memory. These 65 MB are counted in the numbers above.

## Ten minutes at 30 frames a second

The app was put away and brought back 42 times. After one of these returns, at minute 385, it ran at 30 frames a second, each frame 33.41 ms. That lasted until it was put away and brought back the next time, ten minutes later.

- **The scripts took no longer:** 1.51 to 1.57 ms a frame, as always. The phone was not warmer, its processor not slower, and the log has nothing about it.
- **It did not come back in 330 more returns.** The same app without one line of WebAssembly returned 164 times, the whole app of the night 166 times, all at 60. There the app was in front for 6 seconds between two returns, in the night for ten minutes.
- **What might be behind it, not shown:** the screen does not always report the same rate at a return: 90 Hz mostly, 60 Hz in 32 of 330, 30 Hz twice. Unity's "Optimized Frame Pacing", which is on in a new project, picks how many pictures of the screen a frame lasts.

So this page can say neither that the plugins cause it nor that they do not.

## The one thing that grows: 47 KB an hour

Unity's own memory (`Profiler.GetTotalAllocatedMemoryLong`) grew by 46 to 48 KB an hour in each of the four runs, about 780 bytes a minute. That is 1.1 MB in a whole day, of 60 MB.

**It comes with the events, not with the engine.** A minute of the night was played in about two seconds, 60 times, and then again with one part left out each time:

| Left out | Unity's memory, bytes a minute | the C library's, bytes a minute |
|---|---:|---:|
| the event | **274** | **0** |
| the component with a plugin | 674 | 859 |
| QuickJS | 614 | 3,070 |
| the Orbit sample | 871 | 1,698 |
| the bad plugins | 1,162 | 1,228 |
| the saves | 1,306 | 2,494 |
| Lua | 1,392 | 5,216 |
| the plugin and Lua of each frame | 3,032 | 6,669 |
| the update of a plugin | 3,504 | 9,928 |
| nothing, at the end | 497 | 2,361 |

These numbers jump a lot, and only the row without the event stands apart. The first round, also with nothing left out, still fell and is not in the table. Alone, 20 to 200 times each, neither QuickJS nor Lua, a plugin, an update, a bad plugin or a save left anything in Unity's memory that came again in a second round. The app without WebAssembly, standing still, settles at 100 bytes a minute or less.

What in an event it is was not looked for: the event draws windows, loads pictures and asks for sounds. The sample destroys the pictures that it makes.

## What else the night shows

| | median | longest |
|---|---:|---:|
| all scripts of a frame | 1.52 ms | |
| QuickJS starts and runs a script | 111 ms | 121 ms |
| QuickJS from its kept start | 105 ms | 137 ms |
| Lua starts and runs a script | 55 ms | 66 ms |
| a plugin is loaded, updated and loaded again | 12 ms | 53 ms |
| a save of up to 60 KB | 9.6 ms | 102 ms |

- **The longest frame of a minute is nearly always the start of QuickJS on the main thread:** 100 to 134 ms, in 381 of 417 minutes. A game starts it behind a loading screen.
- **The first event after a start holds the app for one second,** 1.0 to 1.1 s in one frame in all four starts. Every later one begins within 73 ms. What takes this second was not looked for.
- **A save on the main thread can take 50 to 100 ms.** That happened in 14 of 417 minutes.

---

## What a minute did

[Night.cs](2026-12-28-a-night-on-a-phone/Night.cs) is the app. In each frame it calls a small plugin, a script in Lua, the plugin of the scene and the Orbit sample. Each minute it goes to another scene and then:

- plays one of the five events to its end, and checks what the player owns afterwards
- starts QuickJS and Lua with a script and throws them away, QuickJS by turns fresh and from its kept start
- loads a plugin, gets a new version of it, checks which one answers, and lets both go
- every second minute runs a bad plugin: one that traps in four ways, one that never ends, one that wants all memory. Once C# calls it, once the component
- reads the save, and compares the state of the plugins of all frames with the same sum in C#
- every ten minutes collects everything, and counts which modules, stores and instances are still alive. It was seven each time: those that the app uses

A save came every three seconds, in all 8,130.

[night.sh](2026-12-28-a-night-on-a-phone/night.sh) ran on the phone itself, so no cable and no computer could end the night. Each minute it wrote the memory, the battery, the clocks and the folder. It put the app away for 15 seconds every ten minutes. **It ended the app by force only at the end of the first three hours,** and then once at the very end: something that grows slowly shows only in a long life. No setting of the phone was changed; the app dims its own window alone.

[table.py](2026-12-28-a-night-on-a-phone/table.py) makes the numbers and the picture. [Bare.cs](2026-12-28-a-night-on-a-phone/Bare.cs) and [bare.sh](2026-12-28-a-night-on-a-phone/bare.sh) are the test of the returns, [Parts.cs](2026-12-28-a-night-on-a-phone/Parts.cs) the one that leaves parts out. A file `mode` in the app's folder picks them, and the night has none. [make.sh](2026-12-28-a-night-on-a-phone/make.sh) writes the project.

## What this does not say

- One phone, one night, on the charger. A phone with less memory, or one that gets warm, may do other things.
- Nothing about iOS, and nothing about a night away from the charger.
- Nothing about downloads: the new versions of the plugin came from the app itself.
