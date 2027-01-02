# A live game

For a team that ships this engine once and keeps the game for years. It says what can go wrong, gives you a kit to copy, and has three check lists. [Take the check lists](#the-week-before-the-release) if you have read the rest.

**Two kinds of files come from your server, and each has its own switch:**

| | Switch, versions and reports |
|---|---|
| events of [the panel or of tools/scripts](../tools/scripts/README.md) | are there already: [when your game is with players](../tools/scripts/docs/after-release.md) |
| plugins of your own, as `.wasm` files in Unity, [your scripts](#scripts-as-text) in TypeScript, JavaScript or Lua, and any other text | the kit on this page, [samples/live-game](../samples/live-game) |

The kit is C# of your game: change it as you like.

## What the kit does

Your server has a small file, `live.json`. The game asks for it at the start, when the player comes back, and every five minutes, and keeps it.

- **A switch:** all plugins and scripts off, or one, for everybody. It also holds at the next start without a network.
- **Some players first:** 1, 10, then 100 percent. A player stays in the same part, so who has it at 10 has it at 100.
- **A way back by itself:** a version that fails at two starts is left alone on that phone. The version before takes its place, and when that one fails too, the game goes on without the plugin.
- **An older app keeps the version before** when the new one wants a function or a part of the engine that this app does not have.
- **A version for some phones alone:** one version of your app, one system, or phones that your game gives a word.
- **A report** with plugin, version, app and phone: one a day for a version, three a day in all. It has the kind of the error and the functions on the way there, and nothing that a player wrote or is called.

## Build it in

1. In *Project Settings > WebAssembly* you need *Modules from a server* and *Kept modules*, which *Full* and *Tiny* have. Take *Signed modules* too, and [make a key](../unity/server.md).
2. Copy four files into `Assets`: `LivePlan.cs`, `LivePlugins.cs` and `LastCalls.cs` of `samples/live-game`, and `Checks.cs` of `src/PocketWasm`.
3. Put **Live Plugins** on an object. **Address** is a folder on your server, such as `https://example.com/1/`. **Reports** may stay empty.
4. Say what the plugin is for, and what the game does without it. For a script [the class is another one](#scripts-as-text):

```csharp ShopPrices.cs
using LiveGame;
using UnityEngine;
using PocketWasm;

public class ShopPrices : MonoBehaviour
{
	public LivePlugins Live;
	WasmBehaviour plugin;    // null: the game goes on without it

	void Start() { Live.Use("shop", Prepare, () => plugin = null); }

	void Prepare(WasmBehaviour shop)
	{
		plugin = null;
		shop.StartFunction = "start";
		shop.FrameFunction = "frame";
		shop.MillionSteps = 5;
		shop.MemoryMegabytes = 4;
		shop.Started += x => plugin = x;
	}

	public long Price(int item)
	{
		if (plugin == null)
			return 10;    // your price without the plugin
		try { return plugin.Call("price", item); }
		catch (WasmTrap e) { Live.Failed("shop", e); return 10; }
	}
}
```

`Prepare` comes again when another version takes the place of one that failed. Do not keep the component longer than `plugin` here.

**A first start without a network** has no plugin: nobody knows a version yet. Put the `live.json` of the release into the project as a text and pull it onto **Comes With**: then a server that has the plugins and no `live.json` is enough.

## Publish

```sh
node samples/live-game/publish.mjs LIVE shop 5 shop.wasm --key key.pem     # version 5, for 1 percent
node samples/live-game/publish.mjs LIVE shop --percent 10                  # and later 100
node samples/live-game/publish.mjs LIVE shop --megabytes 8 --million-steps 2  # it may use 8 MB and 2 million steps for a call, whatever your app says
node samples/live-game/publish.mjs LIVE shop --requests-in-minute 30       # any number of the table below, or no-limit
node samples/live-game/publish.mjs LIVE shop --servers "a.example b.example"  # whom it may ask: these two alone
node samples/live-game/publish.mjs LIVE shop --back                        # everybody goes back to version 4
node samples/live-game/publish.mjs LIVE shop --off                         # nobody has the plugin
node samples/live-game/publish.mjs LIVE --off                              # no plugin and no script at all
node samples/live-game/publish.mjs LIVE --on                               # all that were on before
node samples/live-game/publish.mjs LIVE --look-again-seconds 60            # the game asks each minute, and not every five
```

**`--off` holds at once, `--on` one start later.** The first start only hears of it, and the next one has the plugin. The kit does not wait for the server when it knows "off": while something is wrong, no player should stand in front of a start that waits.

`LIVE` is a folder on your computer. Upload the plugins and scripts first and `live.json` last. Leave out `--key` when you have none.

- **Your testers first:** copy the whole `LIVE` folder as `TEST`, publish there, give it `--percent 100`, and upload it beside the other, such as `https://example.com/test/1/`. In the game, set `Address` to it for your own accounts in an `Awake`, before the kit starts. Then publish the same file in `LIVE` for 1 percent. It has to be the whole folder: at its first start with the new address, a phone still asks for the version that it had.
- **At night, from a phone:** make `{"off":true}` the whole text of `live.json` on your server. It needs no key and no computer. Put the file of before back when all is well.
- **A new version comes at the second start.** The first one hears of it and plays on. *Off* and *back* come at once, for who plays too, when the game looks again: five minutes at most, and what your CDN keeps.
- **The servers that a plugin may ask** stand in the plan too, with `--servers`, in place of *Servers* of your `Prepare`. `"*"` is any over https, which an app that says nothing has already, `none` is nobody, and 0 takes the list out again. So an app that was released with a list does not need an update for a new server.
- **Take a bad version back before you publish the next one.** The tool keeps the versions down to the first one that all players have. When that one is bad, there is no good one below.
- **`live.json` has no signature.** Who can write on your server can switch plugins off, set their limits, say which servers they may ask, and choose among the versions that you signed. They cannot bring one of their own when you have a key, and no script either.

### The limits of a plugin

A later plugin may need more than your app allows, and one that holds phones up less. Each limit that an app has can stand in the plan, for one version of a plugin. It counts in place of the field in your `Prepare`, from the next start on:

| For `publish.mjs` | The field | Without a word of yours |
|---|---|---:|
| `--million-steps`, `--million-steps-for-long-work` | *Million Steps*, *Million Steps For Long Work* | 20, 500 |
| `--milliseconds-per-frame`, `--start-milliseconds-per-frame` | *Milliseconds Per Frame*, *Start Milliseconds Per Frame* | 2, all in one frame |
| `--megabytes`, `--folder-megabytes` | *Memory Megabytes*, *Folder Megabytes* | 64, 64 |
| `--depth`, `--registers` | *Depth*, *Registers* | 8,192, 131,072 |
| `--download-megabytes`, `--timeout-seconds` | *Max Download Megabytes*, *Timeout Seconds* | 64, 300 |
| `--lines-per-frame` | *Lines Per Frame* | 100 |
| `--requests-at-once`, `--requests-in-minute`, `--bytes-sent`, `--bytes-received` | `RequestsAtOnce`, `RequestsInMinute`, `BytesSent`, `BytesReceived` of `HttpRules` | no limit |
| `--bytes-held`, `--request-seconds` | `BytesHeld`, `Seconds` of `HttpRules` | 32,000,000, 30 |
| `--letters-in-url`, `--bytes-of-headers` | `LettersInUrl`, `BytesOfHeaders` of `HttpRules` | 2,000, 8,000 |
| `--sockets`, `--socket-buffer` | `MaxSockets`, `MaxBuffer` of `Sockets` | 32, 1 MB |

- **`no-limit` in place of a number** is none, and 0 takes the limit out of the plan again. `--folder-megabytes none` is no folder.
- **Give a limit together with the new file.** A version that failed twice on a phone is left alone there, also when it gets more later.
- **There is no ceiling in the app.** Who holds your server can raise a limit: it is your server.
- **A plugin of yours asks your server in a loop by mistake?** Then each player does, as often as the phone can, for the app has no limit of its own. `--requests-in-minute 30` or `--off` ends it without an update, as soon as the phones look again.
- **An app passes over a limit that it does not know,** and says so in the Console.

### Files of a plugin

A plugin that opens files has a folder on the phone with the name that you gave to `Live.Use`, the same for all its versions. A program for WASI needs [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) before, and a component [the converter](../plugins/components/join/README.md). `publish.mjs` sees that it opens files and puts the file system into its file, 10 KB zipped: your app needs nothing for it but the tick *Files for programs*, which *Tiny* and *Full* have. An app that has `files.wasm` itself can do with `--no-files`. [When it is on the disk, and what a player can lose](../unity/settings.md#in-the-component).

- **The version before finds the files of the newer one,** when a phone goes back. So write a new form of a file under a new name.
- **To delete what a plugin kept,** publish a version that does it, or call `plugin.DeleteFiles()` in your C#, such as for an account that the player deletes.

## Scripts as text

Your server sends a script in TypeScript, JavaScript or Lua as it sends a plugin: a line in the same `live.json`, from the same `publish.mjs`. So it has the switch, the first percent of players, the way back and the reports too.

1. [Build the kit in](#build-it-in), and tick *One class for all guests* in *Project Settings > WebAssembly*.
2. Write a class that runs the script, and that says what the game does without it:

```csharp PriceScript.cs
using System;
using LiveGame;
using PocketWasm;
using UnityEngine;

[Guest("player")]
public sealed partial class PlayerForScripts    // what scripts may use
{
	public int Level { get; set; } = 7;
}

public class PriceScript : MonoBehaviour
{
	public LivePlugins Live;
	public WasmFile Engine;    // quickjs.wasm
	public readonly PlayerForScripts Player = new PlayerForScripts();
	ScriptHost scripts;    // null: the game goes on without the script

	void Start() { Live.UseText("prices", Begin, () => scripts = null); }

	void Begin(string text)
	{
		scripts = null;
		var next = new ScriptHost().Add(Player);
		next.Failed += e => Live.Failed("prices", e);    // mistakes behind an await
		var store = new Store(new Limits { Fuel = 20_000_000, Bytes = 32 << 20 });
		var engine = new Instance(Engine.Module, next.AddTo(new Imports()), store);
		engine.Call("_initialize");
		next.Start(engine);
		next.Run(text, "prices");
		scripts = next;
	}

	void Update() { scripts?.Update(); }

	public double Price(string item, double usual)
	{
		if (scripts == null)
			return usual;
		try { return Math.Max(1, Convert.ToDouble(scripts.Call("price", item, usual))); }
		catch (Exception e) { Live.Failed("prices", e); return usual; }
	}
}
```

3. Put *Price Script* on an object. Pull the object with **Live Plugins** onto *Live*, and `quickjs.wasm` from *Packages > WebAssembly > Engines* onto *Engine*.
4. Write the script, `prices.ts`:

```ts prices.ts
function price(item: string, usual: number): number {
  return item === 'sword' && player.level > 5 ? usual / 2 : usual
}
```

5. Publish it. TypeScript becomes JavaScript here, and nobody checks the types: [your editor does](script-host.md#in-an-editor).

```sh
node samples/live-game/publish.mjs LIVE prices 1 prices.ts                 # version 1, for 1 percent
node samples/live-game/publish.mjs LIVE prices --percent 100               # for all
node samples/live-game/publish.mjs LIVE prices --back                      # everybody goes back to the version before
node samples/live-game/publish.mjs LIVE prices --off                       # nobody has the script
```

**In Lua** the class and the commands are the same, with `lua.wasm` on *Engine* and a file `prices.lua`:

```lua prices.lua
function price(item, usual)
  if item == "sword" and player.level > 5 then return usual / 2 end
  return usual
end
```

**A text that is no script** goes the same way, such as your settings in JSON, and needs no engine and no tick:

```csharp
Live.UseText("settings", text => settings = JsonUtility.FromJson<Settings>(text), () => settings = new Settings());
```

- **What counts as a failure:** an exception out of your `Begin`, a call of `Live.Failed`, and an app that ends in the first `Begin` of a version. The next frame has the version before, and after two failures the phone leaves the version alone. The report says the place in the script, and has no last calls: the kit does not see them.
- **`Begin` comes again** with the text of another version. Make a new engine, as here: the old one still has the old script in it. What the script showed is still there: [begin anew](script-host.md#begin-the-scripts-anew).
- **A new version comes at the next start,** off and back at once, as for a plugin.
- **Half a file never runs.** `live.json` has the SHA-256 of each text. What was cut off on the way, or is another file under the same name, counts as a file that did not come: the version before runs, and you get a report. So your server may not change the files, for example to make them smaller.
- **A key counts for texts too.** With *Public Key* the app takes only texts that you published with `--key`. Without one nobody checks who wrote a text, and https is what protects the way to the phone.
- **One file for apps of different ages:** let the script ask, `if (player.coins)`, and [look before you upload](new-version.md#look-before-you-upload) whether it does everywhere. `publish.mjs` does not look into a script. One that only fits app 2.1 and later gets `--only from-2.1`, and older apps keep the version before.
- **An app that has no `UseText` for a name** passes over its lines. So you can publish a script before all players have the app for it.
- **Its size** has no limit in the app. 100 KB of JavaScript take 0.2 to 0.4 seconds of a cheap phone at each start, and from some 140 KB on they need more than the 20 million steps here. For so much take [a file that has started](#all-your-scripts-as-one-plugin).
- **The engine starts in one frame,** 100 ms on a cheap phone, so let `Start` come behind your loading screen. [Over many frames](script-host.md#start-over-many-frames) is `next.StartFor` in your `Update`. An error there is for `Live.Failed`, and when the app ends there the kit does not see it.

## All your scripts as one plugin

The kit takes a script engine that [has started already](../tools/started/README.md), with your scripts in it. They are a plugin then, and the game does not read them at each start. That is worth it from some 100 KB on; below that send [the text](#scripts-as-text). [How to make the file, and what it saves](script-host.md#many-scripts-in-a-file-that-has-started).

```csharp GameScripts.cs
using System;
using LiveGame;
using UnityEngine;
using PocketWasm;

[Guest("game")]
public sealed partial class ScriptedGame
{
	public int Gold { get; private set; } = 100;
	public void Give(int gold) { Gold += Math.Max(0, Math.Min(gold, 1000)); }
}

public class GameScripts : MonoBehaviour
{
	public LivePlugins Live;
	public readonly ScriptedGame Game = new ScriptedGame();
	ScriptHost scripts;    // null: the game goes on without them

	void Start()
	{
		// The file knows each member of your classes by a number. This word says which ones this app has.
		Live.Words += " members-" + BitConverter.ToUInt32(new ScriptHost().Add(Game).Beginning(), 0).ToString("x8");
		Live.Use("scripts", Prepare, () => scripts = null);
	}

	void Prepare(WasmBehaviour engine)
	{
		scripts = null;
		var mine = new ScriptHost().Add(Game);
		mine.Failed += e => Debug.LogError(e.Message + "\n" + e.Calls);
		mine.AddTo(engine.Imports);
		engine.MemoryMegabytes = 64;
		engine.StartStep = (x, milliseconds) => mine.StartFor(x, milliseconds);    // for a new engine and for one that has started
		engine.Started += x => { mine.Checkpoint(); scripts = mine; };
	}

	void Update() { scripts?.Update(); }

	public double Price(double price)
	{
		if (scripts == null)
			return price;    // without the scripts
		try { return Convert.ToDouble(scripts.Call("price", price)); }
		catch (ScriptError e) { Live.Failed("scripts", e); return price; }
	}
}
```

```sh
node out/start.mjs quickjs.wasm -o scripts.wasm --with out/scripts.mjs -- app-2.1.start shop.js events.js     # says members-1a2b3c4d
node samples/live-game/publish.mjs LIVE scripts 7 scripts.wasm --only members-1a2b3c4d --key key.pem
```

- **`--only` keeps the file from an app with other members.** It has the version before then. Without the word such an app downloads the file, ends its start with *the engine was started for another version of the game*, and goes back to the version before, with a report. Then `--back`, before you publish the file once more with its word.
- **Your next app has other members?** Make a file for each: the same scripts with `app-2.1.start` as version 8 and with `app-2.2.start` as version 9, each with its word. More players for one of them: `publish.mjs LIVE scripts 8 --percent 100`. So keep the `.start` file of each app that you release.
- **`Prepare` comes again** when a version fails, with a new engine. What your scripts showed is still there: [begin anew](script-host.md#begin-the-scripts-anew).

## Apps of different ages

Version 2 of your app gives plugins a new function, `game.gift`, and shop 6 calls it. Half of the players still have version 1. Publish shop 6 as always:

```text
shop 6: 1 percent. An app without game gift i: has version 5, shop 5: 100 percent
```

`publish.mjs` reads what the file wants out of the file itself and writes it into its line, as `"needs": ["game gift i:"]`. Nobody has to think of it. An app compares the list with its own functions, with their types and with [`Module.Parts`](doors.md#what-the-app-says-of-itself), passes over a line that wants more, and takes the next one. That is no failure: no download, no report, and nothing is remembered. When the player updates the app, the first start has shop 6. The Console says which function was missing.

- **Give all functions in `Prepare`.** The kit looks there, before it asks for the file. With a `Make` of your own it cannot know, so it tries the file as before.
- **The tool keeps the version for the old apps** in the plan for as long as every newer one wants more.
- **A plugin that can live without the function asks first,** [`if game::has_gift()`](compiled-plugins.md#one-plugin-for-apps-of-different-ages), and one file is right for all apps. What it asks for is not in `needs`, and what it calls without asking is. The tool says both:

```text
shop 6 asks before it uses guest:game/game gift: an app without can have it too
shop 6: 1 percent
shop 5: 100 percent
```

- **It asks and calls all the same?** The old app starts it, the plugin ends at that call, and the phone goes back to the version before, as for any plugin that breaks. The report has the name of the function: `Trap, nothing gives the function guest:game/game.gift`.
- **An app that has the class and lacks one of its functions** keeps the version before, when the plugin does not ask for that function. One that does not know the class at all gets the file.

**A folder for each app is still better** when one of these is true:

- **The old app needs another file, not only an older one,** and the plugin does not ask. You repair shop 5 for the old app as shop 7. Then the new app takes shop 7 too and loses the gift. With two folders each app has its own newest version, and with a plugin that asks there is one file to repair.
- **A function has a new meaning with the same types,** or two arguments of the same type changed places. No list shows that.
- **A struct or an enum of a `[Guest]` class changed.** The types of the functions can be the same, so the old app loads the file, and says only then that the struct is another one. That counts as a failure.
- **You want other percents or another switch** for each app.

[How to make the folders](new-version.md#a-folder-for-each-app). Events need neither: [an event names its functions](../tools/scripts/docs/after-release.md), and an older game does not begin it, without a report.

### Only one app breaks

The reports say `apps: 2.1 (41)`, and everybody with app 2.0 is well. Give app 2.1 the version before, and leave the others alone. Shop 5 breaks, shop 4 was good:

```sh
node samples/live-game/publish.mjs LIVE shop 6 LIVE/shop.4.wasm --only app-2.1 --percent 100 --key key.pem
```

```text
shop 6: 100 percent, only for phones with app-2.1. The others have version 5
shop 5: 100 percent
```

- **It needs a number of its own.** It is the file of version 4 with the number 6: a phone leaves a number alone that it has passed over.
- **The words:** `app-2.1` is the version of your app, with `-` for a blank. `from-2.1` is that one and each later one. `ios`, `android`, `web` and `other` are the system. Several words in quotes, `--only "app-2.1 ios"`, have to be true together.
- **Words of your own:** set **Words** in an `Awake`, such as `Live.Words = SystemInfo.systemMemorySize < 3000 ? "slow" : ""`. Then `--only slow` is a version for these phones. Nobody can add a word to an app that is out, so think of them before the release.
- **More players for version 5** go by its number now: `publish.mjs LIVE shop 5 --percent 100`.
- **The next version is for all again,** also for app 2.1. Try it there. `--back` takes the line for app 2.1 away.
- **No plugin at all for one app** is not in the kit: `--off` is for everybody.

## What can go wrong

Each line was played: [`samples/live-game/run.sh`](../samples/live-game/run.sh) does it again in half a minute, on .NET with a stand-in for Unity. A Moto and an iPad [ran the kit too](research/2026-12-28-the-last-run-on-two-devices.md), all 18 steps right.

| What | The player | The team | What to do |
|---|---|---|---|
| The plugin breaks, at its start or in a frame | has the version before, in the same start | a report `Trap` with the function | `--back`, repair, publish the next number |
| It never ends | at its start waits as long as *Million Steps For Long Work* takes, 4 to 7 seconds on a cheap phone with the usual 500, then the same. *Start Milliseconds Per Frame* lets the game play on meanwhile, and a lower number brings the end sooner. In a frame the game plays on too, and the end comes after *Million Steps* | `Limit, out of fuel` | the same |
| It takes all memory | the same | `Trap` | the same, or `--megabytes` with the next number |
| It fails when the game calls it | your price without the plugin for a moment, then the version before | a report, because your class calls `Failed` | the same |
| It fails a second time on this phone | does not meet that version any more | nothing new | nothing: a new number is tried again |
| No version works | the game without the plugin | reports of each version | `--off`, then look |
| The app dies in the start of a new version | the version before at the next start | a report `the app ended in this version` | `--back` |
| The server is gone | nothing: what the phone knows goes on | your own alarm for the server | nothing |
| It is gone at the first start of all | the game without the plugin until the next start | the same | *Comes With* |
| The server is slow | nothing: nobody waits for it but at the first start. After 10 seconds the question ends | | |
| The answer is something else: the page of a hotel's network, half a file, no end | nothing | a warning in the Console | look at the address |
| The new `.wasm` is not there, or damaged | the version before | a report `Load, HTTP/1.1 404 Not Found` with the address, or `Malformed` | upload it. It does not count against the version |
| Half of a script comes, or another file under its name | the version before, and never the half | a report `Load` with the number of bytes | upload it once more. It does not count against the version |
| The disk is full | the plugin all the same, loaded at each start. What it wants to keep in a file is not kept, and it hears that | a warning in the Console | nothing |
| A file that your key did not sign | the version before | a report `Malformed, the module is not signed` | find out who put it there |
| An app of three years ago gets a plugin for the new one | the version before. The new one is not even downloaded. When the plugin asks first, the new one, without what this app lacks | nothing: it is no failure | [nothing, or let the plugin ask](#apps-of-different-ages) |
| It breaks in one version of your app, or on iOS alone | the version that you give these phones | reports that name the app and the phone | [a version for them](#only-one-app-breaks) |
| The clock of the player is wrong | nothing: the kit uses it for the three reports of a day only | | |
| A bad version is live | has it until the game looks again | your support | `{"off":true}`, then `--back`, and upload |

**For events** the same questions were played in [a month of a studio](../test/Month/README.md) with ten phones, and in [the release of a game](research/2026-12-27-the-team-ships.md):

| What | The player | What to do |
|---|---|---|
| The event breaks, never ends or takes too much | the event is over until the next start, and the game and the others go on | the report names the line of the script. Take it back, or go [back to the version before](../tools/scripts/docs/programmer.md#how-to-take-an-event-back) |
| No server | no event begins. One that is open goes on until its end | nothing |
| A wrong event is live | has it for six minutes at most, when your CDN keeps `all.json` for one | [`{"stop":true}`](../tools/scripts/docs/after-release.md#a-bad-event-at-night). What players got stays with them |
| The clock is two days wrong | the event begins and ends by the time of your server, once it has answered | send the header `Date` |
| The disk is full for two days | sees the windows of the event and gets nothing out of them. The reward comes when there is room again | nothing |

**An event that starts again, or that must not make a frame late.** A `Module` keeps the code that its last start made. So hold on to it:

- In an asset: `Resources.Load<WasmFile>("event").Module` is the same one each time, and all copies of a prefab share it. The second start of a sample event takes a sixth of the time ([measured](research/2026-12-27-one-module-for-each-asset.md)).
- From your server: keep the `Module` that the `Loader` gave, in a field that outlives the scene.
- Before the first start, on another thread: `var module = new Module(file); new JzScript(module, functions).WarmUp();`. When it is done, `new JzScript(module, functions)` on the thread of the game finds all code ready. Unity's own objects belong to the thread of the game, so take `asset.Module` there and hand it over.

**An engine for scripts** takes 100 ms of a cheap phone to start. In the middle of a game let it take [many frames](../unity/first-script.md#without-a-stutter). That is C# of your game, so have it in the app from the first day.

**The first window after a start** costs Unity something too, whatever your event does. Get it behind your loading screen: show one window as your events have it for two frames, with its font, a picture and a button, and hide it. On a Moto G Play the first window of Unity UI took 67 ms in one frame, and the first one of `OnGUI` 0.8 seconds. The demo game of `samples/scripts` draws with `OnGUI`, so its first event stands still that long; your windows should not be made with it. The event itself takes 34 ms the first time and 4 ms later ([measured](research/2026-12-28-the-first-second.md)).

**When the game comes back to the front,** set its frame rate again, with `Application.targetFrameRate`: one app ran at 30 instead of 60 frames a second after one of 42 returns, and [why is not known](research/2026-12-28-a-night-on-a-phone.md#ten-minutes-at-30-frames-a-second).

## Read the reports

The game sends `{ "name", "version", "report", "last", "app", "phone" }` with POST to **Reports**. Let your server write each body into a file, a line for each, and answer with nothing. Every phone tells a server its address: do not write that down.

```sh
pnpm --dir tools/scripts install --frozen-lockfile     # once
node tools/scripts/reports.mjs failed.txt --more-than 20
```

```text
41 times: shop, version 5. The script broke. The calls below say where. (Trap)
  apps: 2.1 (38), 2.0 (3)
  phones: motorola moto g play, Android OS 14 (22), samsung SM-A155F, Android OS 15 (12), iPhone14,5, iOS 19.2 (7)
  at shop.5.wasm:wasm-function[12]:0x1a2
  its last calls, the newest report:
    game.gold = 120
    game.log-in text:11 = 1
    game.pay -30 # = error
```

That is an example. The command ends with 1 when one failure came more often than `--more-than` says, so your alarm can hang on it. Events send to `/events/failed` in the same form, and the same command reads both. [From such a place to the line of your source](../unity/first-plugin.md#when-something-is-wrong). A report is a hint: anybody can send one, and a phone without a network sends none.

**The last calls** are those of the plugin or the script into your game, up to 24, with what each was given and what it answered. They are there to find the cause, and they do not say who plays:

- **A text is only its length,** `text:11`, and bytes too. A compiled plugin gives a text as two numbers, where it is and how long.
- **A number above 999,999 is `#`:** it can be a player or a purchase. One with a point keeps three digits, so it is no place on a map.
- **Your part: a small number that is private,** such as an age or a code of four digits. Put the function into **Hidden**, such as `game.login`, and its values and its answer are `?`. The name of the function is still there.

`error` is a function of yours that threw. A line without an answer did not come back. With **Reports** empty nothing is written down. A call takes 19 ns more with it, and makes no garbage (IL2CPP, x64). A `Make` of your own is asked for its own functions: only those in `plugin.Imports` are written down.

## The week before the release

- [ ] Give the functions that decide something [the line for a repair](repairs.md): prices, rewards, the button that pays. No download can add it later.
- [ ] Play the game with the switch off, and with airplane mode on after a fresh install. It is whole without any plugin.
- [ ] Write `{"off":true}` on the real server, with a phone, as at night. Take the time until a second phone obeys. Put it back.
- [ ] Look at the headers: `live.json` with `Cache-Control: max-age=60`, the plugins and scripts with a year.
- [ ] Publish a version that breaks on purpose, for 100 percent of a test folder. See the version before come, and the report arrive.
- [ ] Set *Million Steps*, *Million Steps For Long Work* and *Memory Megabytes* for the slowest phone that you support, on that phone. The plan can change each of them later.
- [ ] Tell your crash reporter which plugins run. In `Prepare` of the kit `shop.LowestVersion` is the version, and `Prepare` of `UnityEvents` has the name of the event and `host.Version`. When a phone ends the app because its memory is full, no line of C# runs any more, and the kit sees that only in the start of a new version.
- [ ] **Saving when the app goes to the background.** A plugin that exports [`app_event`](doors.md#what-the-app-tells-a-module) hears of it by itself, and a script as text from [four lines of yours](../unity/first-script.md#go-on). The files of a plugin in the component are on the disk then by themselves. Your own C# makes `Services`? Then call `services.Flush()` in your `OnApplicationPause`.
- [ ] You send scripts as text, or may do it one day? [`UseText`](#scripts-as-text) has to be in the app for each name, and no download brings it later. Without it a script has no switch, no first percent of players and no way back. Events have their own.
- [ ] A server shall check later what a player did? Then your game has to send what it needs: the version of the script, the seed, each call with its time, and each answer. [Run it again on a server](script-host.md#run-it-again-on-a-server).
- [ ] The key lies in two places, and two people know where. Who loses it needs a new app to change a plugin.
- [ ] Look through the ticks: [what your app does not have on this day, no download brings later](../unity/settings.md#the-smallest-app).
- [ ] Read [the rules of the stores](app-stores.md) and [the day for security](security-check.md).
- [ ] *Tools > WebAssembly > This Version Is Out*, on the day. Then look in git: the folder `apps/` beside your scripts has one with the number of this app, and [what it offers](new-version.md#unity-writes-down-what-each-app-has) stands in it. Each later check of a script or a plugin for old apps rests on it. Raise the number of the project right after.
- [ ] Nothing to build, only to know: a plugin of a later year [asks what this app has](compiled-plugins.md#one-plugin-for-apps-of-different-ages), and the engine answers by the names of your functions. So from this day on a function keeps its name, its types and its meaning, and something new gets a new name.
- [ ] Read [what can never be changed](#what-you-cannot-change-later), with the address and the names in front of you.

## The day

- [ ] The app goes out with a version of each plugin that is older than this week.
- [ ] Write down who may switch off, and put the address of the page of your server into their phones.
- [ ] Look at the reports after an hour, and in the evening.
- [ ] A new version: 1 percent, a day; 10 percent, a day; then 100. Compare the reports of the two versions each time.

## The years after

- [ ] Before a new app with other functions for plugins and scripts: only add, and let both [ask for what is new](new-version.md#ask-first). The Console says what breaks scripts that are out, and [the look before an upload](new-version.md#look-before-you-upload) which apps a script fits. Try plugins in the oldest app that you still support. Does it need [a folder of its own](#apps-of-different-ages) all the same? Then the old folder stays as long as players have the old app.
- [ ] You update this package: [what happens to old files, and five steps](new-version.md#you-update-this-package).
- [ ] Twice a year: try the switch again, send a report by hand, and look whether both people still find the key.
- [ ] Twice a year: ask your server with the oldest phone that you support. It has the certificates and the encryption of its year, and the kit follows no redirect. So the old address has to answer such a phone by itself.
- [ ] Never write over a file that is on the server. `publish.mjs` refuses it.
- [ ] A phone that nobody has updated for three years still asks its old address. Keep the domain.

## What you cannot change later

An app that is out keeps these until its player updates it:

- **the address** of your server and the folder in it;
- **the public key,** and with it who may publish;
- **the names** of plugins and scripts, and of the functions that your game gives them, with the types and the order of their arguments;
- **the fields of a struct and the cases of an enum** that a plugin knows: [what each change does](new-version.md#a-new-version-of-the-app);
- **the ticks that are off;**
- **what the game does without a plugin.**

### Functions to give before the release

A plugin of a later day can use what your game gives today. Go through this list with the people who will make the events:

- [ ] **Goods:** give, take, ask how much the player has, for each thing that you sell or give away. By name, so that a new thing needs no new function.
- [ ] **Windows:** show a window, a badge, a picture from your server, and close it again. Open a screen of the game by its name. [The sample Windows](../unity/windows.md) also opens windows that you make after the release.
- [ ] **Shop:** the price in the player's money, and buying.
- [ ] **What the player did:** level, days played, last purchase, and a way to hear of an event of the game by its name.
- [ ] **The next frame:** [`nextFrame`](script-host.md#a-script-that-has-much-to-do), some ten lines. A long script takes breaks with it, and no download can bring it later. Compiled plugins need nothing: the engine pauses them by itself.
- [ ] **Your server:** a request over the connection that the game has, with the player's session. If you have a connection that stays open, `send` and `received` too.
- [ ] **Numbers for you:** send a name and some values to your analytics.
- [ ] **Which engine runs,** for scripts in JavaScript: put `console.engine` into each report of an error. Begin with `quickjs.wasm`. [The faster one](script-host.md#the-faster-quickjs) is worth it when scripts make thousands of small objects in most frames: nine small games take 205 ms with it on a cheap phone, calculated, and 250 with the original. An app takes either, so this can wait until after the release.
- [ ] **The phone:** language, battery, network, the player's time zone, open an address, copy a text, vibrate. [Phone.cs](../unity/Samples/JavaScript/Phone.cs) has these seven for plugins and scripts, in Unity's own C#. For a window to share, reminders, a rating, an ad and a finer vibration, call what your game has for them.
- [ ] **What happens later:** a number for a function of the script in each method that reports more than once, and [one function that C# calls with it](script-host.md#one-function-for-all-that-happens).
- [ ] **Time:** a call in each frame with its seconds, one each second, and a wait for so many seconds.
- [ ] **The back key,** and who gets it first.
- [ ] **The screen:** its size, its safe area, and a word when it turns.
- [ ] **Typed text:** a field with a title and a longest length, as a question that the script waits for.
- [ ] **What opened the app:** the link or the notification, also one that comes while the game runs.
- [ ] **Scenes:** go to one by its name, and wait until it is there.
- [ ] **Downloads of your own files,** such as asset bundles: by name, with progress and an end.
- [ ] **Numbers and dates in the player's language:** scripts write `1234567.5` for all.
- [ ] **Rows of your tables:** one by table and number. [Large tables stay in C#](script-host.md#large-tables).
- [ ] **All away, and anew:** close what scripts made, [start their engine again](script-host.md#begin-the-scripts-anew), and `scripts.Collect()` behind the loading screen.
- [ ] **One function with a name and a text,** such as `ask(name, json)`, which today answers "unknown". An app that you update later can put something behind it, and plugins can ask for it without a new type.
- [ ] **A picture from bytes:** one that a plugin made or fetched itself, such as a code for a partner. Unity's `ImageConversion.LoadImage` does it, and the large open door does not reach that.
- [ ] **Sound,** by its name.
- [ ] **Where the fingers are,** for a small game that nobody has planned.
- [ ] **When the app goes to the background,** for scripts as text: [a few lines](../unity/first-script.md#go-on). A plugin hears it by itself.
- [ ] **A word for one player,** which your own server sends after the login: `Live.Words += " tester"` before the first plugin starts. So support can give one phone another version.
- [ ] **What the app may ask the phone for:** a sentence for the camera, the microphone or the photos in `Info.plist` ([without it iOS ends the app](https://developer.apple.com/library/archive/documentation/General/Reference/InfoPlistKeyReference/Articles/CocoaKeys.html)), each permission in the manifest of [Android](https://developer.android.com/training/permissions/declaring). No download adds one.
- [ ] **Parts of Unity that only a later asset bundle will use,** such as particles: with *Strip Engine Code* Unity [takes out what the app does not use](https://docs.unity3d.com/2018.3/Documentation/Manual/IL2CPP-BytecodeStripping.html). Name them in a `link.xml`, and try one such bundle in a real build.
- [ ] **What nobody foresees:** [the open door](open-door.md), a file to copy, lets plugins and scripts of your own team find each class of the game by its name, for 16 KB. The large one also reaches Unity and waits, for 140, and its list has to be right before the release.

[The host for events](../tools/scripts/docs/building-blocks.md) has most of them as interfaces, and `has(name)` tells an event what this app can do.

What the engine itself writes on phones, and what says its form, is in [versions.md](versions.md).
