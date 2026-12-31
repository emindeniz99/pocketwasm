# To try on a Mac

Two things: an app that tries the engine on a phone by itself, and a short list for an eye. Never commit or upload Unity's files or a build.

## The app that tries everything

[Trial](Trial) has 23 parts: the official tests in three ways, WASI 0.1, 0.2 and 0.3, HTTP over `UnityWebRequest`, files while the app dies, saved starts, the five events, frame times, speed, the engines for scripts, what a start consists of, and how deep the stack goes. It needs no hand.

**1. Build.** You need [what the tests need](../CONTRIBUTING.md#a-change), and ninja and `llvm-size`, which `brew install ninja llvm` brings. `make.sh` says what is missing.

```sh
unity/Trial/make.sh ~/wasm-trial/project        # a Unity project, 60 MB of tests in it
```

`ONLY="speed ready-code" unity/Trial/make.sh ...` makes an app that tries only these parts, in a few minutes. The report on [the form of the register code](../docs/research/2026-12-26-is-our-fast-form-right.md#on-the-phone) asks for it twice: once with the core as it is and once with the trial of that report.

**Python on a phone** [starts in 0.2 s on the Moto and in 0.03 on an iPad](../docs/research/2026-12-27-on-an-ipad.md). This app measured it: QuickJS, Lua and Python with one class of the game, their starts, nine small games and a call into C#. **QuickJS is new since then** and wants the same run once more, on both: [it takes half the time on a PC](../docs/research/2026-12-27-quickjs-in-half-the-time.md), and the Moto had 370 ms on the mean of the games and 799 for "events".

```sh
ONLY=engines WITH_PYTHON=1 unity/Trial/make.sh ~/wasm-trial/engines        # on Linux x64
SERIAL=... unity/Trial/run.sh android ~/wasm-trial/engines ~/wasm-trial/moto-engines        # on the Mac, step 2
```

`WITH_PYTHON=1` builds Python once, some minutes and 500 MB, on Linux x64; on a Mac make the project in a container. Without it the part tries the other two.

Without those tools, make the project on another computer and copy the folder. Nothing of Unity is in it.

**2. Start.** With Unity 2022.3 or 6000.0 and later. The first time it also builds the app.

```sh
export UNITY=/Applications/Unity/Hub/Editor/6000.3.27f2/Unity.app/Contents/MacOS/Unity
SERIAL=... unity/Trial/run.sh android ~/wasm-trial/project ~/wasm-trial/moto
DEVICE=... TEAM=... unity/Trial/run.sh ios ~/wasm-trial/project ~/wasm-trial/ipad
```

- Leave the device on and the app in front.
- The app ends itself three times in the part `files`, and up to four times in the parts `stack`. `run.sh` starts it again. Without `run.sh` you do: the app goes on where it was.
- After the last part the same build begins again from the front at its next start.
- iOS 27 with a project of Unity 2022.3 needs a scene in `Info.plist`, which it does not write. Projects of Unity 6000.3 ran there without a change.

**3. Read.** `run.sh` prints the report and ends with 0 when each part is right. The folder has `report.txt`, the pictures of the events, and the log. A line with `WRONG` says what came and what should have come. The report is also in the log of the device, each line with `TRIAL` in front, and in `trial/report.txt` of the app's own folder.

These lines are new knowledge, whatever they say. Write them into `docs/research`:

| Line | Question |
|---|---|
| a redirect with redirectLimit 0 | what Unity gives on this platform; its documentation does not say |
| a header without a value, a parenthesis that does not close, the bytes of a letter with dots, the cookie | what Unity does with them |
| went on from the file | does a saved start help on this device: compare `first-start` with `second-start` |
| with an event, without | what an event costs in a frame |
| loop of 1,000,000 to JS 20,000 objects | compare with a first measurement of 2026-12-26: a Moto G Play 2024 51.5, 4.5, 168 and 1,008 ms, iPad 7.2, 0.62, 17 and 97 ms. This build has more in it, compiled modules and proposals, so some percent are no news |
| the three lines of engines | how long a player waits for a script in Python: on a PC the module took 41 ms and the start 14, and a game 41 ms where QuickJS takes 35 and Lua 22. Memory: it wrote to 9 MB |
| the table of ready-code | what a start costs on this device, and whether a file with translated code would help: compare `known` with `with ready code` |
| the app ended between ... calls into C# and back | `Limits.Nesting` is 250. On Linux with 1 MB it goes to 1,500 |
| the app ended between ... bytes for compiled functions | `Limits.NativeStack` is 512 KB. On Linux with 1 MB it goes to 4.5 million, because the engine counts more than clang takes |

A thread that asks for 512 KB gets that on iOS only: IL2CPP passes the size on there and nowhere else.

`unity/Trial/check.sh` runs the same app on Linux without Unity, with a stand-in for the engine. All parts are right there. So look first at the phone when one is wrong.

## What an eye has to judge

**The pictures of the events** in the folder of the report: is a text cut off, does a button lie outside, is a picture missing? They are in portrait; turn one event to landscape by hand with the test game of [idea-to-phone.md](../tools/scripts/docs/idea-to-phone.md).

**The package in the editor.** `node unity/stage.mjs PROJECT/Packages/com.emindeniz99.csharp-wasm-core` into an empty project.

1. No error and no warning in the Console, also after *Package Manager > WebAssembly > Samples*: import all. A project from the command line has no Unity UI, and the Console says that the sample Event needs it.
2. The Inspector of `orbit` shows its size, four exports and two imports. *Scripts > WebAssembly* on an object has tooltips, and fields in an order that makes sense.
3. *OrbitSample*, Play: an **orange** cube flies along a flower. In a build from an empty scene too, with the Built-in and the Universal Render Pipeline: pink is wrong.
4. *EventSample* with *Forget*, Play: a blue window with a time that runs down. Buy it: the window goes, the player has 600 coins, and no error follows. Turn the phone: title, items, time, price and player stay readable. Touch the buttons also in a project with only the new Input System.
5. *Project Settings > WebAssembly*: is the page clear? A new project has *Tiny*, and no file of the package or of its samples is a red line. Choose Full, Apply: one compile, and none is red either. With *Tiny* a module with SIMD is an import error that names its tick, and with the tick it goes.
6. A component without its functions: one red line that names the missing one, and a click on it selects the object.

**In a browser.** WebGL: the cube flies. Leave *Enable Exceptions* as it is, for the official tests of the trial have to be right with it: 0 wrong. If not, the core got no checks of arrays ([why](../docs/research/2026-12-26-checks-in-webgl.md)).

**The browser's own engine**, which ran only without the editor so far ([what it is](../docs/browser.md)). Take the tick *The browser's engine*, Apply, and give a component the `Make` of [settings.md](settings.md#webgl). Build for WebGL, once as it is and once with *WebAssembly 2023*:

1. The build has no error about `WasmBrowserTake` or another name of `WasmBrowser.jslib`. If it has, the settings of that file in `Runtime/Browser` do not name WebGL.
2. The cube flies, and the Console has no line that begins with "interpreted:". `Browser.Runs(behaviour.Instance)` is true.
3. A module with an endless loop ends in "out of fuel", and the page goes on. Do this in Chrome, in Firefox, in Safari on the Mac and on an iPhone.
4. Load a scene with the component 200 times, with `Dispose` and without. With it nothing changes. Without it the log may say that there is no room, and the page goes on.

**From a server.** A signed module over https, then without the network, then with a changed byte: it runs, it runs, "the signature is wrong". `tools/sign.mjs` makes the key and signs.

**A new version, and the life of an app.** Only a stand-in for Unity has seen these. On an iPhone and an Android phone, with an address that you can change:

1. Version 1 runs. Put a module on the server that ends in its first frame, with *Lowest Version* above it. Version 1 runs, the Console has one red line and one yellow, and so it is without a network.
2. Send a version that takes all memory until the phone ends the game. The next start has the version before, and the one after that tries again.
3. Start without a network, put the app into the background, switch the network on and come back: the module starts by itself.
4. Leave the scene in the middle of a slow download: the server sees the connection end. The same with an object that is switched off and a file without an end, which stops at *Max Download Megabytes*.
5. Swipe the app away in its first second, ten times. No version is left out at the next start.
