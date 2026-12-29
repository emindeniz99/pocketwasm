# A start without a stutter

2026-12-28. On a Moto the start of QuickJS with a first script held one frame for [100 to 134 ms](2026-12-28-a-night-on-a-phone.md#what-else-the-night-shows). It is decided: **the start goes over many frames, and scripts do not.** This is what it takes, and what the rest would add.

**Where the time goes,** QuickJS as IL2CPP code on a PC, which is some five times as fast as that Moto:

| | ms | share | now |
|---|---:|---:|---|
| read the file | 0.4 | 2 % | another thread |
| check it, only for a file or a server | 8.5 | 42 % | another thread |
| the instance and its memory | 0.8 | 4 % | a frame of its own |
| the engine's own start | 4.6 | 23 % | steps of 2 ms |
| a small first script, 5 of it for making code of functions that run for the first time | 5.6 | 28 % | steps of 2 ms, as the library of the start |

**The longest frame,** the median of 20 starts with a small library, by `make.sh pc`:

| | at once | over many frames |
|---|---:|---:|
| QuickJS, a file of the project | 18.1 ms | 3.0 ms |
| QuickJS, a file on the device | 29.1 ms | 3.1 ms |
| QuickJS, from its kept start | 9.0 ms | 3.9 ms |
| Lua, a file of the project | 10.5 ms | 2.6 ms |

A thread behind a loading screen would bring the first two rows of the first table alone. Without its library the start would leave the longest part to the first `Run`.

**What it costs,** zipped, ARM64, Minimal:

| | the component, in each app | with scripts, in all | lines in `src` and `unity` |
|---|---:|---:|---:|
| the start alone, which is in | 3.4 KB | 4.6 KB | 440 |
| the start and scripts over many frames | 2.5 KB | 6.2 KB | 710 |

The start alone has more in the component, because that drives the engine there. The speed of `Run` and `Call` is as before: the main loop has no new line.

**What a script in the middle would bring for that 1.6 KB:** `Begin` and `BeginCall` for scripts that stop anywhere. Nothing else may enter the engine then. So others wait in a row, `Run` ends the row first, answers wait, and a stop takes all of it back. It works in three languages, with a model and a random walk, in commit `32d5c3f94`. **My advice: leave it.** A script that works long can write `await game.nextFrame()`, which the page about scripts shows, and then its author sees where others come in. Take it when scripts come from people who will not write that, such as players.

**What is left:** the first start of all writes the kept state in one frame, 2.6 ms on a PC and the disk. In WebGL a file from a server is read and checked in one frame. **On a phone** the longest frame of the first start went [from 86 to 18 ms, and on an iPad from 33 to 17](2026-12-29-a-start-without-a-stutter-on-a-phone.md).

## Measure it on a phone or an iPad

**One app has before and after:** the rows `one frame` start the engine as every version until now, and the rows `many frames` in the new way. No older commit is needed. Take any commit from `09955ca20` on.

```sh
M=docs/research/2026-12-28-design-no-stutter/make.sh; export FRAMES_TICKS="$($M ticks)"
$M ~/frames    # writes the project; needs node and python3
unity() { "/Applications/Unity/Hub/Editor/VERSION/Unity.app/Contents/MacOS/Unity" -batchmode -quit -projectPath ~/frames "$@"; }
unity -buildTarget Android -executeMethod FramesEditor.Prepare
FRAMES_ID=org.wasmtest.frames FRAMES_OUT=/tmp/frames.apk unity -buildTarget Android -executeMethod FramesEditor.Build
adb install -r /tmp/frames.apk && adb shell monkey -p org.wasmtest.frames 1
adb logcat -s Unity | grep -A 13 FRAMES    # Ctrl+C when the table is there
```

For the iPad write `-buildTarget iOS` in both lines, add `FRAMES_TEAM`, and give a folder as `FRAMES_OUT`. Open that in Xcode and press Run: the table is in its log.

- **It takes about three minutes** once the app runs, and the screen has to stay on. The table is on the screen too, and in `frames.tsv` in the app's folder.
- **The number is in the column `longest frame, median`,** in ms. `quickjs file one frame` is the one that was 100 to 134 on the Moto. `quickjs file many frames` stands beside it, and `asset` is the case of the first page.
- **At 60 frames a second no frame is shorter than 16.7.** So 17 is as good as it gets, 33 is one frame lost, and all above is a jerk that a player can see.
