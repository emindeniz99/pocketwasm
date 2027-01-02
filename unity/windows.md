# Windows from a server

You design a new window in Unity after the release, put it on your server as a file, and a script fills it: texts, pictures, buttons, lists. The script also says once "fly there in half a second, then grow", and C# moves it.

**The C# for this has to be in the app from its first day.** No server can bring C#. It is the sample *Windows*: a component for the prefab, and one class for scripts.

## The first window

1. *Edit > Project Settings > WebAssembly*, tick *One class for all guests*, *Apply*. The project needs the package *Unity UI*, which most have. With TextMeshPro its texts work too.
2. *Window > Package Manager > WebAssembly > Samples*, import *Windows*.
3. Put the component *Windows Sample* on an empty object and press Play. An offer flies in. Press its green button: the chest flies to the title, and a shop with a list comes.

Then change `windows.js` in the sample's `Resources`. The same in Lua is `windows.lua`: put it into *Script* and `lua.wasm` of the package into *Engine*. *Tools > WebAssembly > Example Windows As Prefabs* writes both windows into your project, to look at.

## Make a window

1. Build it as any other with Unity UI, and save it as a prefab. For the sample's canvas, 1080 × 1920 is the whole screen.
2. Give each object that a script shall fill or hear a name that **begins with a small letter:** `title`, `buy`, `picture`. Unity's own names, such as `Text (TMP)`, begin with a large one and stay out.
3. Put the component *Window Parts* on the top object, and choose *Fill From Children* in its menu ⋮. You can pull objects into the list by hand too. The Console warns of a name that is there twice.

A script knows a part by its name on this list, not by its place in the prefab. So a designer can move `buy` anywhere, and the script stays.

- **A button's text** is written by the name of the button.
- **A part named `close`** closes the window when it is a button. So does the back key, unless you take the tick *Goes Back* away.
- **A list** is a part with a row in it. The row is an object with *Window Parts* of its own, and the script copies it. With a layout group on the list the rows lie one below the other.
- **Do not move a part that lies in a layout group.** Unity puts it back. Put a child into it and move that.

## Write the script

```ts
await windows.load('offer-2')                 // from the app, or from your server
const offer = windows.open('offer-2')         // waits for its turn when another window is open
windows.fill(offer, ['title', 'buy', 'picture'], ['Two days only', 'Get it', 'chest'])

windows.move(offer, [
  { y: -1500 },                               // no time: it is there at once
  { y: 0, seconds: 0.4, ease: 'over' },       // measured from where the designer put it
])

async function onWindow(window: number, part: string, value: number) {   // all that a player does
  if (window === offer && part === 'buy') {
    await windows.play(offer, [
      { part: 'picture', to: 'title', size: 0.2, seconds: 0.5 },
      { alpha: 0, seconds: 0.2, together: true, wait: 0.3 },
    ])
    windows.close(offer)
  }
}
```

In Lua it is the same without `await`: `windows.load` and `windows.play` wait by themselves.

| | |
|---|---|
| `load(name)`, `forget(name)` | gets a window ready, and lets go of its file |
| `open(name, now)`, `close(window)`, `isOpen(window)` | with `now` it comes over the others |
| `text`, `picture`, `color`, `show`, `enable`, `number` | one part. `number` is for a switch, a slider or a bar |
| `fill(window, parts, values)` | many parts in one call |
| `rows(window, list, parts, values)` | a whole list in one call: the values of the first row, then those of the second |
| `typed(window, part)` | what the player wrote into a field |
| `move(window, steps, times)` | moves, and the script goes on. `times` 0: until the window closes |
| `play(window, steps)` | moves, and waits. `false` when the window was closed before |
| `clip(window, part, name)` | plays a clip of an *Animator* or *Animation* on that part, and waits. When your game stops its time, set the *Update Mode* of the *Animator* to *Unscaled Time* |

- **A step** has `part`, or the whole window without it, and what changes: `x`, `y`, `to` another part, `size`, `turn`, `alpha`. Then `seconds`, `ease` (`smooth`, `straight`, `over`, `bounce`), `wait`, and `together` for one that begins with the step before.
- **A part in a row** is `offers/2/price`. Rows count from 0.
- **To wait,** play a step without a movement: `await windows.play(offer, [{ seconds: 1 }])`. There is no `setTimeout`.
- **`onWindow` hears** `buy` and 0 for a button, `offers/buy` and 2 for the button in the third row, `sound` and 1 for a switch, and `opened` and `closed` for the window. In Lua write it above the first line that waits.
- **Pictures** come from the window's file, then from `Resources`. For an atlas of your game set `Windows.Pictures`.
- **A colour** is written as on a web page, `#ff8800`, or `#ff880080` to let half of what lies behind through. `#ffffff` shows a picture as it was drawn. On a button it is the button: its words need a name of their own.
- **The app can end in any `await`,** and then nothing behind it runs. So take the price and keep what the player gets for it in one step, before the animation, and give it behind: `owe` and `give` in [`events.js`](#a-small-game-that-does-it). What was not given comes with the next start.
- **Prices, goods and gold belong into a class of your game,** beside `windows`: `new ScriptHost().Add(Windows).Add(shop)`. A player can change what a script keeps.

A wrong name is an error in the script that lists the right ones, and the game goes on. When the script ends, breaks at a limit or is replaced, all its windows go.

## What to put into the app now

- [ ] **The sample,** and one component as `WindowsSample.cs` in your first scene. Make it your own: `Play(text)` begins a script, and the text can come from your server.
- [ ] **Address:** the folder on your server, such as `https://example.com/windows`. It is in the app for good.
- [ ] **`link.xml` of the sample,** somewhere below `Assets`. Unity takes out of an app what no scene uses, and a scroll view that only a later window has is then missing. The file keeps the usual parts of Unity UI, 0.11 to 0.19 MB in the app. Add your own components, such as a label that knows the language. Unity 2022.3, 6000.3 and 6000.6 kept all of Unity UI without the file too, and nobody found out why; the line for `TextMeshProUGUI` was needed in all three.
- [ ] **The base files of TextMeshPro,** when a window may ever have such a text: *Window > TextMeshPro > Import TMP Essential Resources*, 0.6 MB in the app. Without them the text stays empty on a phone, even when the window brings its own font. The Console warns you when you press Play in the editor.
- [ ] **Other modules of Unity** that such windows may have, such as particles. `link.xml` cannot hold a whole module: one object in a scene that uses it can.
- [ ] **Never rename** `WindowParts`, its fields, its namespace or the assembly of the sample after the release. Windows on your server find the class by these names. That is also true for each component of yours in a window.
- [ ] **A window that needs nothing new,** sent once from a test server to the release build, on each system. Do this before the release: afterwards nobody can repair it.

## Send a window later

Give a changed window a **new name,** such as `offer-3`. The device keeps the old file under its name. Name the prefab so before you build: a file that only gets another name on the server is refused while the old one is open.

1. Open the project with the version of Unity that made the app.
2. Choose the prefabs in the Project window, then *Assets > Build Windows For A Server*. It makes a file for Android, iOS, the web and this computer, for each whose module the editor has.
3. **Read the Console.** It says what each window wants of the app, and how large each file is. The app in the store must have each of these classes.
4. Put the folders on your server: the app asks for `Address/android/offer-3`, and for `ios`, `web` or `other`. The editor takes `other`. Only the files without an ending are asked for: leave out the `.manifest` ones, and the one named like its folder.
5. Send the script that opens it.

In a build script it is one line for all systems:

```csharp
PocketWasm.Samples.BuildWindows.Build("out/windows", new[] { "Assets/Events/offer-3.prefab" });
```

Without the sample's menu it is Unity's own call, once for each system:

```csharp
var file = new AssetBundleBuild { assetBundleName = "offer-3", assetNames = new[] { "Assets/Events/offer-3.prefab" } };
BuildPipeline.BuildAssetBundles("out/windows/android", new[] { file }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.Android);
BuildPipeline.BuildAssetBundles("out/windows/ios", new[] { file }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.iOS);
BuildPipeline.BuildAssetBundles("out/windows/web", new[] { file }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.WebGL);
```

**When your game moves to a newer Unity,** old windows can stay on the server, and players with the old app need files of the old Unity. So give the new app another *Address*. Tried on Android with 2022.3, 6000.3 and 6000.6:

| The file is from | In the app of | |
|---|---|---|
| an older Unity | a newer one | works. Only a text of TextMeshPro from 2022.3 stays empty in Unity 6: make that window again |
| a newer Unity | an older one | `load` fails and says so. The game goes on, and takes the right file as soon as it is on the server |

**What such a prefab must not have:**

| | What happens |
|---|---|
| a script that the app does not have | Unity passes over it with a warning, and what it did is missing |
| a component that no scene used and `link.xml` does not name | the same, or an error when it loads |
| a shader that the app left out, or a form of it | it is pink, or invisible |
| a large font, also one that the app has already | all that a prefab refers to is copied into the file. Take a font with few letters |

**In a browser** Unity keeps no such files, and a file lies in the memory as long as its script runs. Let your server send it with gzip, and with a header that lets the browser keep it.

**Trust a window file as you trust the code of your app.** It brings no code, but it can use all that the app has: Unity wakes every component in a prefab, with the values that the file gives it, and a button in it can call a public method of any component beside it. None of that goes through the script, its limits or a signature. So:

- *Address* is a server of yours, with `https`. Never take a window file, or its address, from players, partners or a folder that others write to.
- Who can put files there, or make them, can do in your app what its own components can do. That is everybody with a key to the server, to its storage and to the computer that builds the files. Give these keys to those who may also release the app.
- The file has no signature, and the app does not check who made it. `https` shows only that it comes from your address.

## What it costs

- **67 KB** of code in the app, zipped, beside the 300 KB of QuickJS or the 108 of Lua. `link.xml` keeps more of Unity UI.
- **A window with 100 texts and pictures** is two calls, `open` and `fill`, and 49,000 steps of JavaScript or 34,000 of Lua. A cheap phone does 20 million in about half a second, so this is a thousandth of a second or two. With a call for each part it is 100 calls and two to four times the steps.
- **A movement** is one call. After that the script does nothing until the end.

These are from a stand-in for Unity: [how it was measured](../docs/research/2026-12-31-windows-from-a-server.md).

**A window is slow the first time, in Unity itself:** letters of a new size, shaders and the layout come to life with it. The frame in which it opens, on a cheap Android phone:

| | The first time | Again |
|---|---:|---:|
| the offer of the sample | 62 to 64 ms | 9 to 10 |
| its shop, after the offer | 10 ms | 10 |
| a window with 20 rows and TextMeshPro, after both | 170 to 206 ms | 15 to 17 |

So load the windows of the day behind the loading screen, and open **each** there once. One window warms up only what the others share with it:

```ts
// behind the loading screen
await windows.load('offer-2')
const first = windows.open('offer-2')
await windows.play(first, [{ seconds: 0.1 }])     // Unity has to draw it once
windows.close(first)
```

## A small game that does it

The sample *Event demo* is a home screen with three events. [The page to try PocketWasm](../tools/page/README.md#change-a-game-that-is-in-the-store) has it too, with a form beside it. Import *Windows* and *Event demo*, put the component *Event Demo* on an empty object and press Play. After two seconds an offer flies in.

| File | What you take from it |
|---|---|
| `events.js` | all three events, 234 lines: who gets which offer, when it runs out, which day comes next, where the wheel stops |
| `events.json` | what changes from week to week: texts, prices, rewards, chances. Your server sends it alone, some 400 bytes |
| `Garden.cs` | what scripts may do in the game: ask for coins, pay, give, keep a text, put a button on the home screen. **The coins stay in C#** |
| `EventScript.cs` | runs one script with its windows, and ends it when it never stops |
| `EventDemo.cs` | starts a new script and keeps the old one until the new one has shown its window. After an endless loop the one before goes on |
| the others | the pictures, the garden and the three windows, made in code. In your game a designer makes them |

**For a real game change three things:** take the time from your server and not from the phone, keep the start of the offer too, or it begins anew with the app, and let your server work out what the wheel gave. The same seed gives the same spins there.

## Limits

- **20 windows** that are open or wait, **200 rows** in a list, **10,000 letters** in one text.
- **1,000 steps** in all movements that go on at the same time, 200 in one call, and 200 movements. One more is an error in the script, and what moves already goes on. A step that is done makes room when its whole movement is over. That is a list of 200 rows with five steps each: each step costs time in each frame, also while the script does nothing.
- **The steps of one call** for all that `onWindow` hears in a frame. The rest comes in the next one, in its order, and 100 events can wait.
- **A download** has 5 minutes, 30 seconds for its first byte, and 64 MB. It goes to your address only and follows no redirect. Each number is a field of `Windows`.
- **One script for each `Windows` object.** Two that run at the same time cannot both have the same file open: Unity allows it once.
- **Not here:** a camera, physics, lists of thousands of rows, a language for layouts. Put them into C# of your game with a method for scripts, such as `game.showMap()`, before the release. A long list is better in pages: 50 rows and a button for more.
- **Addressables:** set `Windows.Finds`, a function that gives the prefab for a name. The sample then asks it before its own server.
- **A window made in C#:** `Windows.Give("name", prefab)`.

What a Mac and phones have to show yet: [MAC.md](MAC.md#windows-from-a-server).
