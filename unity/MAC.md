# To try on a Mac

Six things: an app that tries the engine on a phone by itself, a short list for an eye, [the files for scripts, and old apps](#the-files-for-scripts-and-old-apps), [the games made of scripts](#the-games-made-of-scripts), [windows from a server](#windows-from-a-server), and [the build for the demo page](#the-build-for-the-demo-page) with the event demo, which no real Unity has shown yet. Never commit or upload Unity's files or a build.

## The app that tries everything

[Trial](Trial) has 26 parts: the official tests in three ways, WASI 0.1, 0.2 and 0.3, HTTP over `UnityWebRequest`, answers that come in pieces, sockets with a server in the app itself, files while the app dies, saved starts, the five events, frame times, speed, the engines for scripts, what a start consists of, how deep the stack goes, and [the faults of others](#the-faults-of-others). It needs no hand.

### One command

```sh
unity/Trial/phones.py look       # which Unity, which phones and simulator are here, what is missing and how to get it
unity/Trial/phones.py            # all of them: the newest Unity of each line, on each device
unity/Trial/phones.py known android 6000.3 6000.7.1f1       # a small app that looks for the faults of others alone, on these
```

It makes the project, builds, runs and ends with one table: the version and the device, what was right and wrong, and the faults of others that are there, gone or new. It asks nothing while it runs, builds only what changed, and goes on when one of them fails. The simulator is one of its own, *wasm-trial*. `phones.py -help` has all words, and `dry` prints what it would do. **No Mac has run it yet:** [its test](Trial/phones_test.py) has programs that stand for adb, Xcode and Unity.

Below is the same by hand.

### By hand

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

**2. Start.** With the latest version of each line: Unity 2021.3, 2022.3, 6000.0 and later. The first time it also builds the app.

```sh
export UNITY=/Applications/Unity/Hub/Editor/6000.3.27f2/Unity.app/Contents/MacOS/Unity
SERIAL=... unity/Trial/run.sh android ~/wasm-trial/project ~/wasm-trial/moto
DEVICE=... TEAM=... unity/Trial/run.sh ios ~/wasm-trial/project ~/wasm-trial/ipad
```

- Leave the device on and the app in front.
- The app ends itself three times in the part `files`, and up to four times in the parts `stack`. `run.sh` starts it again. Without `run.sh` you do: the app goes on where it was.
- After the last part the same build begins again from the front at its next start.
- iOS 27 with a project of Unity 2021.3 or 2022.3 needs a scene in `Info.plist` and a scene delegate, which they do not write: [what Apple asks for](README.md#ios-27-and-older-lines-of-unity). Projects of Unity 6000.3 ran there without a change.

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

### The faults of others

Some things that Unity, Android and iOS do wrong we can only work around. [known.txt](Trial/known.txt) has them: where each was seen, and what we do about it. **The part `known-faults` looks for each, and is wrong in both directions:** when one is gone that the file expects on this system and version, and when one is there where the file has none. So a new version of Unity says by itself what it repaired and what it broke. Nothing of PocketWasm is in these checks.

1. **A new fault:** write a small check in [Faults.cs](Trial/Faults.cs). When nothing small can look, the line says *by hand*.
2. Give it a line in `known.txt`, with what was measured and not what you expect, and what we do about it.
3. `unity/Trial/test.sh` tries the file on .NET in a minute, and `test.sh il2cpp` with Unity's class library in three. Then `phones.py known`.
4. **One is gone:** end its line there with `to`. What we do about it stays for as long as we support a version that has it.
5. **Was it ours?** Then it needs a test that fails when it comes back. [phone.c](../test/Sockets/phone.c) does on Linux what the sockets of phones do.

## What an eye has to judge

**The pictures of the events** in the folder of the report: is a text cut off, does a button lie outside, is a picture missing? They are in portrait; turn one event to landscape by hand with the test game of [idea-to-phone.md](../tools/scripts/docs/idea-to-phone.md).

**The package in the editor.** `node unity/stage.mjs PROJECT/Packages/com.emindeniz99.pocketwasm` into an empty project.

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

## The files for scripts, and old apps

Ten minutes in an editor, with an empty project. On 2027-01-01 a script played all ten steps in 6000.6 and 2022.3 without a window, and each came out as it stands here. **Nobody has looked at the windows yet:** the sign and the Inspector in step 3, the page of settings in 4, the click in 6, and the two questions for a folder.

```sh
"$UNITY" -batchmode -quit -createProject ~/old-apps
node unity/stage.mjs ~/old-apps/Packages/com.emindeniz99.pocketwasm
mkdir -p ~/old-apps/Assets/Scripts && cat > ~/old-apps/Assets/Game.cs <<'CS'
using PocketWasm;

/// <summary>What scripts can do.</summary>
[Guest("game")]
public sealed partial class Game
{
    public int Gold { get; private set; } = 100;
}
CS
```

1. Tick *One class for all guests*, *Apply*. *Tools > WebAssembly > Write Files For Guests*, and choose `Assets/Scripts`. **Look:** `game.d.ts`, `game.d.lua`, `game.pyi`, `tsconfig.json`, `apps.json` and `apps/0.1` (or the number of the project) are there without a click into Unity, and no `.kt`. The Console has two lines and no warning.
2. Add `public void Gift(int count) => Gold += count;` and go back to Unity. **Look:** one line in the Console names the four files that changed. Compile once more without a change: no line.
3. Write `Assets/Scripts/shop.ts`: `const n: number = 5` and below it `game.gift(n)`. **Look:** the file has the sign of a text, the Inspector shows JavaScript, and a field for a `TextAsset` takes it. With `enum Kind { sword }` in it the Console has an error with the line, and the import does not hang. When another package imports `.ts`, that one goes on, and the Inspector offers *WasmTypeScript* beside it.
4. *Project Settings > WebAssembly.* **Look:** the line *No app of this project is out yet. App 0.1 is still being made*, the button *App 0.1 is out* and two lists. Press the button: the Console says so, and `apps.json` has `"open": null`.
5. Add `public void Fly() { }`. **Look:** a warning asks for a new number. Write `0.2` into *Project Settings > Player > Version*, and change a line of `Game.cs`, for Unity looks only after a compile. **Look:** `apps/0.2` is there, and `game.d.ts` has `fly?()` with *Not every app has it*.
6. Write `Assets/Scripts/up.js.txt` with `game.fly()`. **Look:** a warning with the line, *app 0.1 does not have game.fly*. A click on it shows the file.
7. Open the folder in VS Code. **Look:** `game.fly()` in a `.ts` file has a red line, and `if (game.fly) game.fly()` has none.
8. *Tools > WebAssembly > Write Scripts For Upload* into a new folder outside. **Look:** `0.1/shop.js`, `0.2/shop.js`, and `up.js` only in `0.2`.
9. Close Unity, and as a build server does it: `"$UNITY" -batchmode -quit -projectPath ~/old-apps -executeMethod PocketWasm.Editor.WasmApps.ThisVersionIsOut -logFile -`. **Look:** it ends with 0, and the log has *app 0.2 is out*.
10. Build for Android once with the folder as it is. **Look:** no error of Gradle, and the `.apk` has no `scripts.txt` and no `game.wit`: `unzip -l`, and `strings` over `assets/bin/Data/*`, for *Files for apps of different ages*.

## The games made of scripts

The sample [Script games](script-games.md) ran on the stand-in for Unity only, and was compiled with the compiler and the DLLs of 6000.0. These steps are its first time in a real editor.

**1. The project,** with Unity 6000.3 and once with 2022.3:

```sh
"$UNITY" -batchmode -quit -createProject ~/script-games
node unity/stage.mjs ~/script-games/Packages/com.emindeniz99.pocketwasm
mkdir -p ~/script-games/Assets/WebGLTemplates
cp -R ~/script-games/Packages/com.emindeniz99.pocketwasm/Samples~/ScriptGames/WebPage~ ~/script-games/Assets/WebGLTemplates/ScriptGames
```

Open it. *Project Settings*:

| Page | What |
|---|---|
| WebAssembly | *Tiny*, *One class for all guests*, *The browser's engine*. *Apply* |
| Player > Other Settings | *Allow downloads over HTTP*: *Allowed In Development Builds* |
| Player > Resolution and Presentation, for WebGL | the template *ScriptGames* |

Import the sample *Script games*. In a new scene put *Script Games* and *Live Link* on one empty object, and save the scene as `Assets/Games.unity`.

**2. In the editor.** `node tools/live/live.mjs serve unity/Samples/ScriptGames/Resources/arena.js.txt` in one terminal, Play, and in another one:

1. The arena is there: a yellow hero, green slimes, texts above. Pull the mouse: a ring shows, and the hero runs. The arrow keys move him too. **Nothing pink, no text cut off or upside down, each text in the middle of its button.**
2. `live.mjs look a.svg`: the picture and the game look the same. When they differ, `StageView.cs` is wrong and `draw.mjs` right.
3. Change `MONSTER_SPEED` in the file, save: the next slime is fast, the gold stays. Change a letter in the picture `slime`: all slimes change.
4. Write `while (true) {}` into `frame`: a red box says so, and the arena plays on. How long did it stand still?
5. `live.mjs send unity/Samples/ScriptGames/Resources/board.lua.txt`: pull two equal plants together. `towers.js.txt`: tap the green places.
6. Is it fun? Is a sound too loud, too long? Does a slime flash white when it is hit?
7. With *Allow downloads over HTTP* at *Not Allowed*: does the editor refuse `http://127.0.0.1` too? The page of the sample says it does.

**3. For the browser.** *File > Build Profiles > Web*, the scene, no *Development Build*, *Publishing Settings > Compression Format: Gzip* with *Decompression Fallback*, *Build* into `~/script-games/web`. Then `npx serve ~/script-games/web`, or `python3 -m http.server -d ~/script-games/web 8000`, and in Chrome, Firefox and Safari:

1. The build has no error about `ScriptGamesTell` or `WebGLInput`.
2. Seven tabs, and one more for `arena.ts` on the page with the editor, and the arena on the right. Writing into the text works, and the hero does not run from it.
3. A changed number shows in the game after half a second.
4. *Write an endless loop*: red words below, and the game plays on. *Change back*, and it is green.
5. The time below, with and without the box *the browser runs the scripts*. Write both down for each game and browser: no real build has said it yet.
6. The loop once more with the box on. Then change the script 150 times by hand or with `for (let i = 0; i < 150; i++) { document.getElementById("again").click() }` in the console: nothing says that there is no room for an engine.
7. The line in the corner: does it say 120 on a screen of 120, in each browser? *Screen, 60, 30* below the game: does the line follow?
8. `node site/build.mjs -o out/site/pocketwasm --game ~/script-games/web`, and `out/site` on a server: *Games* opens the page, and the way back works.
9. Sounds come after the first click. The size of `Build` with and without the sample.

**4. On a phone.** A *Development Build* with the address and the code that `serve --lan` prints, on an Android phone and an iPhone. An iPhone asks whether the app may see the local network: say yes. Save a file and look. `live.mjs look` says how long scripts take in a frame: write it down for each game, from the tenth wave of the arena too: `live.mjs run "state.wave = 9; nextWave()"`. What does the line in the corner say: 60, 90, 120? On an iPhone with 120 once with *Enable ProMotion Support* and once without. How long does the phone stand still for an endless loop? *Million Steps* should become what holds a Moto for 0.1 s.

**5. Topple and Sand,** which came after the others. A script [played them in the editors of 2021.3 and 2022.3](../docs/research/2027-01-01-topple-and-sand-in-unity.md), without a window and with the Built-in Render Pipeline. No hand has, and no phone and no browser yet. In the editor, in a browser and on a phone:

1. `topple.js`: a round table with a tower in blue and cream light. **Nothing pink, no white tower, shadows on the table and none outside of it, none darker where two lie on each other.** Once in a project with the Built-in and once with the Universal Render Pipeline. With Managed Stripping *High* too.
2. The red barrel has two dark bands, wood has fibres along its length, and one sees through glass. Things behind glass are not in front of it. The texts, stars and balls stand in front of the tower, and nothing of them is cut off by it.
3. Pull to the right: the tower turns with the finger. Tap a block: the ball flies there, and not beside it, also near the edge of a wide window.
4. Play all eight levels. **The physics of the test is another one than PhysX:** does each tower stand by itself for ten seconds, can each be won with five balls, is one too easy? A tower that trembles or falls by itself: `solverIterations` in `SolidView.cs`.
5. The first hit: does the game stop for a blink, does it feel heavy? Is a sound too loud, or is it one long noise when much falls?
6. `live.mjs run "world.still()"` some seconds after all lie still: `true`. With `false` the bodies never sleep, and a phone gets warm.
7. Change `BALL` to 3 while a ball flies. Write an endless loop into `frame`: the tower stands as it was a second before.
8. `sand.lua`: the sand has fine grains and no squares, the jar is round and not flat, no thin lines between the parts of one jar. Pour: the sand runs out at the lip, falls into the other jar and makes a heap. Level 13 or so, `live.mjs run "begin(13)"`, on a phone: does a finger find each jar?
9. What the line in the corner says for both, on the cheapest phone there is: `live.mjs look` while a tower falls, and while sand runs. Frames a second too, for nobody has measured what Unity needs to draw them.
10. The four files in `web/Build` beside those of before: that is what physics and the two games add.

**6. A release** of the same scene: `serve --lan` hears nothing of it, and `strings` of the app finds no `X-Live-Sum`.

## Windows from a server

The sample [Windows](windows.md) ran on the stand-in for Unity only, and was compiled with the compiler and the DLLs of 6000.0. The question is what a stripped app does with a file that was made after it.

**1. The project,** with Unity 6000.3 and once with 2022.3:

```sh
"$UNITY" -batchmode -quit -createProject ~/windows
node unity/stage.mjs ~/windows/Packages/com.emindeniz99.pocketwasm
```

Install the package *Unity UI*, and in 2022.3 *TextMeshPro*. *Project Settings > WebAssembly*: *Tiny* and *One class for all guests*. Import the sample *Windows*, put *Windows Sample* on an empty object in a new scene, and save it.

**2. In the editor.** Press Play:

1. The offer flies in from below over a dark layer, and its chest jumps. Nothing is pink, no text is cut off.
2. *Get it*: the chest flies to the title and gets small, the window fades, and the shop comes with three rows. *A chest* costs too much, and its button is grey.
3. Escape closes the shop. The Console has no red line.
4. *Tools > WebAssembly > Example Windows As Prefabs*: two prefabs are in `Assets`. Open one, take a part off the list, and choose *Fill From Children* in the menu ⋮: it is back. Give two parts one name: a yellow line. Undo works.

**3. The app first.** Write `https://` and the name of a server of yours into *Address*. Put the text of step 5 into *Script*. Build for Android, iOS and the web, each with *Managed Stripping Level* **Minimal** and again with **High**, and install all six. **Do not build them again.**

**4. Then a new window,** which the apps have never seen. A copy of `offer-1.prefab` with the name `late-1`, and in it:

- a *Scroll View* with twenty rows, `list`, with a *Vertical Layout Group* and a *Content Size Fitter*;
- a *Toggle*, a *Slider* and an *Input Field*;
- one text with TextMeshPro and a font that the app does not have;
- a picture of your own, and one with the material *UI/Default* and a *Mask*;
- an *Animator* with a clip `Win`, on a part `chest`.

Make a second one, `late-2`, with a *Particle System* and a script that you write now. Choose both, then *Assets > Build Windows For A Server*. **Keep what the Console says:** what the windows want, and how large the files are. Put the four folders on the server.

**5. The script** that the apps have:

```js
for (const name of ['late-1', 'late-2', 'late-3']) {
  const start = Date.now()
  try {
    await windows.load(name)
    const w = windows.open(name, true)      // over the one before
    console.log(`${name}: ${Date.now() - start} ms`)
    windows.rows(w, 'list', ['name'], [...Array(20).keys()].map(i => 'row ' + i))
    console.log('clip ' + await windows.clip(w, 'chest', 'Win'))
    await windows.play(w, [{ y: 200, seconds: 0.5 }, { y: 0, seconds: 0.5, ease: 'bounce' }])
  } catch (e) { console.log(`${name}: ${e.message}`) }
}
function onWindow(window, part, number) { console.log(`${window} ${part} ${number}`) }
```

**6. Look, for each of the six apps:**

| | Wanted |
|---|---|
| `late-1` | all of it is there and nothing pink: the list scrolls, the switch, slider and field answer, the mask cuts, the text has its font, the clip plays |
| `late-2` | the app does not crash. What is missing, and what does the log say? This is the line for the page |
| `late-3`, which is not on the server | an error with 404 and the address |
| flight mode, second start | Android and iOS show `late-1` from the device. The web says that it did not come |
| the app of the first build with files from a **newer** version of Unity | does it load? Nobody has tried it here |
| `link.xml` taken out, *High*, a new build | what is missing then? It says whether the file is worth its size |
| back key of an Android phone | closes the upper window |
| leave the scene in the middle of a download, and in the frame after it | no error, no crash |

**7. The first window.** With the Profiler on a cheap Android phone: how long is the frame in which `offer` opens for the first time, and how long the second time? Then once behind a loading screen, as [the page](windows.md#what-it-costs) says: is the first one that the player sees fast then?

## The build for the demo page

One build has the games made of scripts and the sample *Event demo*, for two pages: `game/` and `events/`. [What came out the first time](../docs/research/2027-01-01-the-event-demo-in-unity.md), with pictures.

**GitHub builds it too,** [without a Mac](../docs/publish-page.md#the-games-made-of-scripts). Build it here when you want to look at it in the editor or try another version of Unity.

**1. Build,** with the version of Unity that made the last one. In 2022.3 write `UGUI=1.0.0` in front of the first line.

```sh
tools/page/unity/make.sh ~/demo-page
"$UNITY" -batchmode -quit -buildTarget WebGL -projectPath ~/demo-page -executeMethod DemoBuild.Prepare
"$UNITY" -batchmode -quit -buildTarget WebGL -projectPath ~/demo-page -executeMethod DemoBuild.Build
node site/build.mjs -o out/site/pocketwasm --aot --game ~/demo-page/web
node tools/page/test-events.mjs out/site/pocketwasm
node tools/page/test.mjs out/site/pocketwasm
```

[`DemoBuild.cs`](../tools/page/unity/Editor/DemoBuild.cs) has all settings. It ran in 6000.6; for another version write `UNITY_VERSION=` in front of `make.sh` too. `test-events.mjs` plays the build too: its lines with *Unity* have to be right.

**2. In the editor.** Open the project, make a new scene, put *Event Demo* on an empty object and press Play. Beside it the pictures of the report:

| Look at | Wanted |
|---|---|
| the garden | sky, hills, two trees, seven beds. The buttons of the events at the upper corners, each with its text and a red point |
| the offer, after two seconds | flies in from below, the light behind the tulip turns slowly, the clock counts down. **No text is cut off, none stands in two lines, all are thick** |
| *120* | the tulip grows and goes, three tulips fly to their bed, the coins count down to 380 |
| *Day 1* | four cards and three below them, the first with a green edge. *Take day 1*: a tick on it, coins fly to the purse, and the button is dark |
| *Wheel* | six pieces without a gap between them, each as large as its percent, with a picture that fits into it. *Spin*: it runs out softly, the pointer is on what the Console names, and its field below jumps twice |
| the window *Game* at 390 x 340 and at 1080 x 2400 | all of each window is there, and its cross can be pressed |
| Escape | closes the window |

**3. In the browser,** `python3 -m http.server 8080 --directory out/page`, in Chrome, Safari and Firefox. Then on an iPhone and an Android phone from an `https` address, for [Safari is slow without it](../docs/research/2026-12-31-the-games-in-a-real-unity.md#a-page-over-plain-http-is-slow-in-safari):

1. `events/`: how many seconds until the offer is there, the first time and again? `game/` still opens the games.
2. From one page to the other: Unity's files come from the browser's own store, and not over the network.
3. **Pull the price.** Does the window follow the finger? Write down what stands behind *on the screen after*.
4. Write a title: the letters go into the field and not into the game. On both phones the game stays above the keyboard and gets smaller. Is the title in the window large enough to read?
5. A finger that pulls the price does not pull the page, and one beside the form does.
6. *How it is made*, *Write an endless loop*: how long does the game stand still, on a phone too? Five times, for [the first one is slow in Safari](../docs/research/2026-12-31-the-games-in-a-real-unity.md#in-the-browser-point-by-point).
7. Leave the page open for ten minutes on a phone. Does it get warm? Then the game should draw less often while nothing moves.

**4. The size.** The four files in `web/Build`, beside the 6.51 MB of the games alone. The build is made with *Managed Stripping Level* High. When something does not work, try `STRIPPING=Minimal` in front of both lines of Unity, in a new project.

**5. Real pictures** of the four windows for the report, then [upload it](../docs/publish-page.md#the-games-made-of-scripts).
