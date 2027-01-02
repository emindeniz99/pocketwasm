# A new version

For the programmer of the game.

| What is new | |
|---|---|
| a plugin or script, while players still have the one before | the next lines, and [change while the game runs](#change-while-the-game-runs) |
| your app, with other functions for plugins and scripts, while players still have old apps | [A new version of the app](#a-new-version-of-the-app) |
| this package, which you update in your project | [You update this package](#you-update-this-package) |
| an event of the panel, or one that has to stop | [When your game is with players](../tools/scripts/docs/after-release.md) |

**The simple way: change at the next start** of the game or of the scene. Then you only need [step 5](#the-file-on-the-device), the file. In Unity the component does that step by itself: [a version that does not start](../unity/server.md#a-version-that-does-not-start).

## Change while the game runs

A version never changes its code. You start the new one beside the old one, hand over its state, and let the old one end:

1. Give version 2 a `Store`, an `Instance` and a `ScriptHost` or `GuestHost` of its own, and the same object of the game.
2. Ask version 1 for its state with a function of yours, and hand it to version 2.
3. Go on calling `Update` of version 1 until nothing in it waits.
4. Close the windows that nobody hears any more.
5. Keep the file of version 2, now that it has started.
6. Change the number of your saved starts, when a class with `[Guest]` has changed.

Do not run the text of version 2 in the engine of version 1. JavaScript stops at the first `const` that is there already. Lua runs it, and functions of version 1 that version 2 no longer has stay.

## The first four steps

This goes on in the folder of [Classes of the game, in TypeScript and Lua](scripts.md#classes-of-the-game-in-typescript-and-lua), with its `quickjs.wasm` and its project file:

```sh run
dotnet new console -o week
cp game/game.csproj week/week.csproj
```

```csharp week/Game.cs
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    internal TaskCompletionSource<string>? Window;

    public void Log(string text) => Console.WriteLine(text);

    public Task<string> Ask(string text)
    {
        Console.WriteLine($"[{text}]");
        return (Window = new TaskCompletionSource<string>()).Task;
    }
}
```

Version 1 counts visits and asks the player something:

```ts week/event1.ts
let state = { visits: 40 }
function save() { return state }
async function visit() {
  state.visits++
  const answer = await game.ask('Open the chest?')
  game.log(`version 1 hears ${answer} at visit ${state.visits}`)
}
```

Version 2 also counts keys. `load` keeps its own beginning for what version 1 did not know:

```ts week/event2.ts
let state = { visits: 0, keys: 3 }
function save() { return state }
function load(old: Partial<typeof state>) { state = { ...state, ...old } }
async function visit() {
  state.visits++
  game.log(`version 2 at visit ${state.visits} with ${state.keys} keys`)
}
```

Version 3 has a mistake. An editor that [knows the class](script-host.md#in-an-editor) marks it, and somebody sent it all the same:

```ts week/event3.ts
let state = { visits: 0, keys: 3 }
gmae.log('version 3')
```

The server sends JavaScript, [the scripts without their types](../unity/first-script.md#from-your-server):

```sh run
for one in 1 2 3; do
  node -p 'require("module").stripTypeScriptTypes(require("fs").readFileSync("week/event'$one'.ts", "utf8"))' > week/event$one.js
done
```

The game changes from one to the next. When the new one fails, the old one stays:

```csharp week/Program.cs
using PocketWasm;

var game = new Game();
var engine = new Module(File.ReadAllBytes("quickjs.wasm"));   // one for all versions
var old = new List<ScriptHost>();                             // versions that still wait for something
ScriptHost now = Start("event1.js");

now.Call("visit");                  // opens a window
Change("event3.js");
Change("event2.js");
now.Call("visit");
game.Window!.SetResult("yes");      // the player answers version 1
Update();
Console.WriteLine($"{old.Count} old versions");

ScriptHost Start(string file)
{
    var scripts = new ScriptHost().Add(game);
    var store = new Store(new Limits { Fuel = 50_000_000, Bytes = 32 << 20 });
    var instance = new Instance(engine, scripts.AddTo(new Imports()), store);
    instance.Call("_initialize");
    scripts.Start(instance);
    scripts.Checkpoint();
    scripts.Run(File.ReadAllText("week/" + file), file);
    return scripts;
}

void Change(string file)
{
    ScriptHost next;
    try
    {
        next = Start(file);
        next.Call("load", now.Call("save"));
    }
    catch (ScriptError e)
    {
        Console.WriteLine($"{file} stays out: {e.Message}");
        return;
    }
    old.Add(now);
    now = next;
    // Here you keep the file.
}

// In each frame.
void Update()
{
    now.Update();
    foreach (ScriptHost one in old)
        one.Update();
    old.RemoveAll(one => !one.IsWaiting);
}
```

```sh run
dotnet run --project week
```

```text
[Open the chest?]
event3.js stays out: event3.js:2:1: ReferenceError: gmae is not defined
version 2 at visit 42 with 3 keys
version 1 hears yes at visit 41
0 old versions
```

- **Version 1 keeps its own state** after the change. What it does with an answer that comes late is lost for version 2. When that must not be, wait until `now.IsWaiting` is false before you change, or let a function of the game do it.
- **Both versions live with fields that they do not know.** Then you can also go back from version 2 to version 1.
- **Let go of an old version** by taking it out of the list. Nothing of it stays in memory, also when the game still has its windows.
- **A window** does not know that nobody waits for it. Write down which version opened it, and close it when you let go of that version.
- **A compiled plugin** goes the same way, with a `GuestHost` for each version. It gives its state to a function of your class, such as `game.Keep(byte[] state)`, and version 2 asks for it.

## The file on the device

Start version 2 before you keep its file. A version that ends in its start would be there at each start of the game:

```csharp
byte[] file = null;
Module next = loader.Find("event", 2) ?? loader.Read("event", 2, file = Download("event2.wasm"));
Instance plugin = Begin(next);    // your function: new Instance, and its first call
if (file != null)
    loader.Keep("event", 2, file);
```

The loader leaves the version before on the device. When version 2 does not start and there is no network, `loader.Find("event", 0, 1)` gives version 1. [More on the loader](use.md#modules-from-a-server).

**To take a version back,** say in your configuration which one is the highest: `loader.Find("event", 1, 1)`. For the component of Unity these are *Lowest Version* and *Highest Version*.

## A new version of the app

Version 2 of your app has a class with one more method. Players update for months, so the scripts and plugins on your server meet old apps all that time. This is for both, and it takes three things:

| | |
|---|---|
| in your C# | [add, and never change](#add-and-never-change) |
| in a script or a plugin | [ask first](#ask-first), and one file is right for all apps |
| with each version | [Unity writes down what it has](#unity-writes-down-what-each-app-has), so your editor knows old apps, and [somebody looks before an upload](#look-before-you-upload) |

### Add, and never change

A new method, property or class breaks no plugin and no script that players have. These changes do:

| You change | A script in JavaScript or Lua | A compiled plugin |
|---|---|---|
| the name of a method, or you take it away | an error when it calls it | does not start, and says which function. One that [asks](compiled-plugins.md#one-plugin-for-apps-of-different-ages) starts, and does without it |
| the name of a class with `[Guest]` | runs | the same as for its methods. One that asks for something else starts, and ends at the first call of such an object |
| the arguments of a method | an error when it calls it | does not start, when the types are others |
| the places of two arguments of the same type | **runs, and takes the price for the count** | **the same** |
| the places of two fields of a struct | runs, for it writes their names | does not start, and names the struct |
| one field more in a struct | an error when it gives one to the game, for the new field is not there | does not start, and names the struct |
| one case more at the end of an enum | runs | runs. Give the new case to no plugin that does not know it |
| the names or the order of the cases of an enum | an error when it writes a name that is gone | does not start, and names the enum |

**A plugin that never calls a method with the struct starts all the same.** The game knows the structs from a note that `wit-bindgen` and `kotlin.sh` put into the plugin, also into one that you made long ago. Go needs [one command more](compiled-plugins.md#in-the-plugin) for it. A plugin without the note, because a tool took it out, starts as before: then the price is the count. A [component](compiled-plugins.md#in-the-plugin) keeps the note for what it calls, and loses it for what it offers.

So give the changed thing a new name, such as `Sell2` or `Bag2`, and keep the old one until no player has the old app.

**Unity tells you** in the Console, when your classes change so that scripts that are out break: `game.pay needs why now`, and what to do. For plugins [`grown.sh`](guests.md#leave-room-for-later) compares two versions of `game.wit`.

### Ask first

App 2.1 has `gift`, and app 2.0 does not. Whoever asks is right for both. There is one file on the server, and you repair a mistake once.

| | A member | A method of an object | A whole class |
|---|---|---|---|
| JavaScript, TypeScript | `if (game.gift) game.gift(5)` | `if (hero.fly) hero.fly(3)` | `if (typeof shop !== 'undefined') shop.buy('hat')` |
| Lua | `if game.gift then game.gift(5) end` | `if hero.fly then hero:fly(3) end` | `if shop then shop.buy("hat") end` |
| Python | `if hasattr(game, "gift"): game.gift(5)` | `if hasattr(hero, "fly"): hero.fly(3)` | `if "shop" in globals(): shop.buy("hat")` |
| Rust | `if game::has_gift() { game::gift(5) }` | `if Hero::has_fly() { hero.fly(3.0) }` | ask for a function of it: `shop::has_buy()` |
| C, C++, Go, Kotlin | [the same question](compiled-plugins.md#one-plugin-for-apps-of-different-ages) | | |

It is one question about one member: `gift` in a script and `gift` in `game.wit` are the method `Gift` of your class, and an old app says no to both. `openChest` in a script is `open-chest` in `game.wit`, `has_open_chest()` in Rust.

Three things differ:

| | In a script | In a compiled plugin |
|---|---|---|
| Nobody asked | that line is an error in the old app, and the other scripts go on | the old app does not start the plugin, and names the function |
| Who reminds you | your editor or Unity, and the look before an upload | no compiler does. `publish.mjs` of [the kit](live-game.md#apps-of-different-ages) says what a file asks for and what it needs |
| A new field of a struct | may be missing: `if (offer.left)` | makes another struct of it. Give the new thing a function and a struct of its own |

**A new word of an enum** cannot be asked for. Ask for something that came with it, before a script says `game.best = 'legendary'`: an old app takes the word for an error.

### Unity writes down what each app has

Choose the folder of your scripts once, with *Tools > WebAssembly > Write Files For Guests*. From then on Unity writes after each compile what your classes offer into `apps/2.1` there, with the number from *Project Settings > Player > Version*. Put it into git with the scripts. Nothing of it goes into the game, and no part of it runs in a build.

**Your editor then knows all apps that count.** `game.d.ts`, `game.d.lua` and `game.pyi` have what any of them has, and each member that one of them lacks says so: *Not every app has it. Ask first: if (game.gift)*.

| You write | Who tells you that you did not ask |
|---|---|
| TypeScript, JavaScript | the editor, with a red line. It needs `"strict": true` in `tsconfig.json`; Unity writes such a file beside your scripts when there is none |
| Lua | Unity, in the Console when the script changes. An editor says it only of a local name, `local gift = game.gift` |
| Python | Unity, in the same way |

**When is an app out?** From then on its folder stays as it is. Unity knows it in three ways, and one is enough:

- **The number of the project is a new one.** Then players have the version before. Nobody has to do anything, and the Console says what it did.
- **On the day of the release:** *Tools > WebAssembly > This Version Is Out*. The same button stands in *Project Settings > WebAssembly*.
- **In a build with a command:** `Unity -batchmode -quit -projectPath . -executeMethod PocketWasm.Editor.WasmApps.ThisVersionIsOut`, behind the build.

**You went on with the old number after the release?** Then `apps/2.1` also has what came later, and the looks below find nothing wrong in a script that fails in app 2.1. Give the project a new number first, and then take the folder back as it was on that day: `git checkout v2.1 -- Assets/Scripts/apps/2.1`. To be safe, raise the number on the day of each release.

**Your build server writes the number, and the project keeps an old one?** Then Unity cannot know which app is which. Let the number of the next release stand in the project, and change it there.

**In *Project Settings > WebAssembly*** you choose the oldest app that counts. Older ones are no longer looked at, and nobody has to ask for what all others have.

**Apps from before the first folder** left nothing. Say in C# what they lack, and write the oldest one that players have into `apps.json` beside your scripts, `"oldest": "1.2"`. What has no such line counts as there from the start:

```csharp
[Since("1.3")]
public void Gift(int count) => Gold += count;
```

Later ones need no such line, and it does no harm: the files for scripts say *Since app 1.3* then, and `game.wit` and `game.kt` too. Where the line and a folder disagree, Unity says so, and the folder counts.

### Look before you upload

*Tools > WebAssembly > Write Scripts For Upload* asks for a folder, looks at each script for each app, and writes the scripts that fit: `2.0/shop.js`, `2.1/shop.js`. TypeScript is JavaScript there. Put the folder on your server, and let the game ask for `https://example.com/` + `Application.version` + `/shop.js`.

**A script does not fit an app?** *Project Settings > WebAssembly* has three ways:

| | |
|---|---|
| It keeps the script that it has | the first choice. The old app goes on with the last script that fits it |
| Nobody gets a script until each one fits | for a team that wants one script for all |
| It gets the new script all the same | the Console says what will fail |

[tools/apps](../tools/apps/README.md) is the same for a terminal or a build server. It also takes the compiler of TypeScript, the language server of Lua and pyright where they are there, and those see more than the simple search in Unity: a wrong argument, and a field of a struct. What the search cannot follow, such as `play(game)`, does not fit an older app, and the line says so: [what it sees and what not](../tools/apps/README.md#the-simple-search).

Keep the upload folder, in git or on the server: an app that keeps its script has it there.

### A folder for each app

**What cannot do without the new method may not reach the old app.** For a compiled plugin, with [the kit for a live game](live-game.md#apps-of-different-ages) you do nothing: its plan says what each plugin wants, and an old app keeps the version before. Without the kit, or when the old app needs plugins of its own, give each app its own folder on the server:

1. Write a number beside your class, and raise it with each app that adds something for guests: `const int Api = 2;`
2. Put it into the address **and** into the name: *Place* `https://example.com/2/coins.wasm`, *Signed Name* `coins-2`. The first app goes on asking for `https://example.com/1/coins.wasm` and `coins-1`.
3. Sign each file for its app: `node tools/sign.mjs KEY.pem coins-2 1 IN.wasm OUT.wasm`. A file in the wrong folder is refused then, and the Console says its name.
4. Repair a mistake in both folders, for as long as players have both apps.
5. The files for the old app stay on a phone that updates. Let the new app take them away once: `foreach (string f in Directory.GetFiles(Application.persistentDataPath, "wasm-coins-1-*")) File.Delete(f);`

| The player | gets |
|---|---|
| has app 1 | the files of folder 1 |
| updates to app 2 | those of folder 2 at the next start, and needs a network for it |
| installs app 2 | those of folder 2 |

A script as text has such a folder from [the look before an upload](#look-before-you-upload). With the kit one folder is enough: `publish.mjs ... --only from-2.1` is for app 2.1 and later, [and older apps keep the version before](live-game.md#scripts-as-text).

**Events of `tools/scripts` need none of this.** An event names the functions that it needs, and a game without one of them does not begin it. [New building blocks, and older games](../tools/scripts/docs/building-blocks.md)

**Saved starts begin anew by themselves** when you give `scripts.StartRestored` to `SavedStart` or to *Restored* of `WasmSavedStart`. Without it, raise their version with each app that changes a class with `[Guest]`. A state that you saved yourself with `instance.Save()` is refused after such a change: save what `save()` of your script gives, and not the memory of the engine.

**A saved state of a compiled plugin goes on** in the next app, for the plugin finds functions by their names. The objects of the game that it held are gone: each use of an old one is a trap, and never another object.

## What a version may change

| | 0.1.0, 0.2.0 and the others before 1.0.0 | From 1.0.0 on |
|---|---|---|
| **Your C#:** names, arguments, what a method gives | can break with each second number, and not from 0.1.0 to 0.1.1. [CHANGELOG.md](../CHANGELOG.md) names each change | breaks with the first number only |
| **Plugins and scripts on your server** | go on. [test/Later](../test/Later/run.sh) keeps an app of each release and runs what comes later in it | the same |
| **What players have on their phones:** progress, rewards, files of programs | is read | the same |

An app that is out does not change by any of this: it keeps the engine that it was built with. So name one version in your project and update when you want to, not by itself. The first releases come before somebody from outside has reviewed the code, and [SECURITY.md](../SECURITY.md) says so.

## You update this package

Players keep files that the package before wrote, and your server has modules for both apps. **Old plugins, events and scripts go on, and nothing that a player made is lost in silence.** What the engine cannot read it knows as foreign.

| You have | With the new package | What you do |
|---|---|---|
| plugins in Rust, C, C++ or Go, and scripts as text | run as before | nothing |
| events on your server | run as before | nothing |
| plugins in Kotlin, and modules that `tools/lower` or `tools/scripts` made | run, or end at their start with an error that names what is missing | in the second case make them anew with the tools of the new package |
| a script engine on your server, `quickjs.wasm` or `lua.wasm` | runs as before | nothing |
| modules that phones keep | are read, or loaded once more. The second needs a network | nothing |
| saved starts | are made anew by themselves | nothing |
| what events note on a phone: rewards, their own saves | is read | nothing |
| files of programs | are read | nothing |
| a state of `instance.Save()` that you keep yourself | can be refused | keep what `save()` of your script or plugin gives, and never the memory of the engine |
| C# that `tools/to-csharp` wrote | may not compile. The line says so | run the tool again |
| C# that you copied out of the repository, such as `EventHost.cs` or `ConvertedComponent.cs` | belongs to the version it came from | copy it anew from the new one, and bring your changes along |

There is no release yet, so nobody has done this with a real game. [Tests](../test/Versions/README.md) let next versions of the engine meet such files. Until the first release a form may still change, and [CHANGELOG.md](../CHANGELOG.md) says what is lost.

**In this order:**

1. Read [CHANGELOG.md](../CHANGELOG.md) from your version on.
2. Close Unity and [install the package](../unity/README.md#install) over the old one.
3. Look at *Project Settings > WebAssembly*. A part that is new comes with its tick on. So a project with *Tiny* says *Custom* then: choose *Tiny* again, or keep the part.
4. Look with git at the folder of [the files for scripts and plugins](script-host.md#in-an-editor), which Unity writes after the compile. Files that are the same need no new plugins.
5. Build the app, and install it over the one that players have, on a phone where somebody has played. Look at the rewards, the saves and one event.

**Back to the package before:** saved starts, kept modules and states are made anew. If the new package wrote the files of programs in a later form, the old app cannot read them: `ReadFile` throws an `IOException`, and the files stay as they are for the day when the new app comes back. Notes of events in a later form count as none in the old app, so a player can get a reward again. The changelog will name such a version.

[The tests behind this page](research/2026-12-27-update-while-in-use.md). [Those of the release](research/2026-12-27-the-team-ships.md), [and of an update](research/2026-12-27-a-new-version-of-the-core.md).
