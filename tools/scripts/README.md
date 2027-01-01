# Scripts for a game, as WebAssembly

A game's team writes an event in TypeScript or JavaScript. One command makes a module of it, another one checks it, and the game downloads the module and runs it on the core. Nothing here is part of the core: a game that does not use scripts contains none of it.

```sh
pnpm install --frozen-lockfile                   # once, in this folder
node build.mjs ../../samples/scripts/offer.ts -o offer.wasm    # the module
node check.mjs ../../samples/scripts/offer.ts                  # may it go to players?
```

`npm install -g pnpm@12` brings pnpm, or `mise install` in the folder of the repository. pnpm takes no package that is younger than a week, and runs no script of one.

[samples/scripts](../../samples/scripts) is a whole event: the types of the game's functions, an offer with a timer and a dialog, its tests, and the C# program that runs it. `samples/scripts/run.sh` does everything.

Who writes events? [A programmer](docs/programmer.md), [a designer without code](docs/designer.md), or [an AI with a person who checks](docs/ai.md). [When your game is with players](docs/after-release.md): a bad event at night, a reward that is gone, two who publish. [From an idea to a phone](docs/idea-to-phone.md) is the whole way in one page, and [five events that work](docs/five-events.md) are ready to take.

## The panel

A page to write, play, check and save events, on PocketWasm itself. It is a folder of plain files for any web server; nothing leaves the browser.

You need Node 22 or newer, pnpm 12, the SDK of .NET 10 and Python 3. All four commands run in this folder, `tools/scripts`. The third one takes about a minute:

```sh
pnpm install --frozen-lockfile                       # once
pnpm --dir panel install --frozen-lockfile           # once
node panel/build.mjs -o events
python3 -m http.server 8080 --bind 127.0.0.1 --directory events
```

Open `http://127.0.0.1:8080` in your browser, wait for **Ready** at the top, and [make an event](docs/designer.md). To give the panel to your team, put the folder `events` on a web server of yours. Its `licences.txt` has the licences of all that is in it; leave it there when others can open the page.

![The panel in seven pictures: choose the template "Offer in the shop", fill in what the player gets, start it, touch the offer, see the lower price half an hour later, check it, and save two files.](docs/pictures/panel-en.gif)

The same [in Turkish](docs/pictures/panel-tr.gif). `node panel/film.mjs events docs/pictures` makes both again after the panel has changed.

- **Your game:** `--game FOLDER` names a folder with `game.d.ts`, `preview.mjs` (what those functions do in the preview), `rules.mjs` (which reads the limits out of `EventRules`, so forms, preview, check and game have one table), `offer.ts` with its tests as the first example, `templates/`, `languages/` and `pictures/`. [samples/scripts](../../samples/scripts) is one.
- **The editor** proposes the functions of `game.d.ts`, brings their import, says what a word is, and marks mistakes where they are. It is CodeMirror, with TypeScript itself behind it.
- **A template** has `NAME.ts`, `NAME.test.json` and `NAME.schema.json`, from which the panel makes the form. `panel/build.mjs` stops when a test fails.
- **Languages:** `panel/languages/tr.json` is Turkish, and `samples/scripts/languages/tr.json` has the texts of the templates. Copy both under another name for the next language: the English text is the key, and `panel/build.mjs` says what is missing. What the compilers say stays English.
- **The browser's own engine** runs the script only to compare, in a frame without network, storage or the rights of the page.
- **Compiled ahead:** `--aot` is worth it for a panel that a team uses each day. It needs `dotnet workload install wasm-tools` once and takes a minute to build. `panel/speed.mjs` measures both; here in Chromium on x64, the best of three:

  | | usual | `--aot` |
  |---|---:|---:|
  | the engine, with Brotli | 1.05 MB; 1.55 MB without that workload | 1.94 MB |
  | until all is ready, most of it for the compilers (1.8 MB) | 4.0 s | 3.7 s |
  | the check of the sample offer | 225 ms | 122 ms |
  | 10 million rounds with numbers | 4,051 ms | 443 ms |
  | 20,000 objects with texts | 853 ms | 108 ms |

`mcp/` has the same steps for an AI: see [its page](docs/ai.md).

## What a game offers to events

[samples/scripts](../../samples/scripts) has a list to begin with: `game.d.ts` for the authors, and `host/` for the game. Copy both and make them yours. `host/run.sh` tests each limit with a script that wants more.

| Group | Functions | Limits in `EventRules`, for one event |
|---|---|---|
| Windows and offers | `showWindow`, `ask`, `askNow`, `showOffer`, `showBadge` | one window at a time, 1,000 letters, 4 buttons; none by itself for 5 seconds after the player closed one |
| Rewards and saved data | `giveReward`, `giveDrawn`, `giveItems`, `nameOf`, `pay`, `save`, `saved` | `pay` asks the player, but for a touch on a button with that price; `giveItems` only with the clock of your server; a reward counts once for its name; the game draws, from 12 choices at most; 10 times a day; at most 100 gems, 1,000 gold or 1 skin at a time, all lines of a list together; an offer is sold for its own price, once; 4,000 letters saved, and 20 saves and 20,000 letters in a frame |
| The game's server | `request`, `remote` | paths below `/events/` only; 2 at once, 10 a minute; 4,000 letters out, 100,000 bytes in |
| Pictures, sounds, effects | `loadPicture`, `playSound`, `playEffect` | 8 pictures, which go at the end of the event; 5 sounds and 5 effects a second, more are dropped |
| Purchases | `products`, `buy` | one at a time, and 10 questions for products a minute; after a no only for a touch; the store asks, and the game gives what it confirms, never the script |
| Windows made of parts, what happens in the game, facts about the player, places in the game, counting | `showView`, `happened`, `facts`, `group`, `openScreen`, `track` | 60 parts, 20 changes in a frame, 10 screens and 30 countings a minute, 300 a day: [building blocks](docs/building-blocks.md) |
| Outside of the game | `remind`, `showAd`, `share`, `askForRating`, `vibrate` | for all events together: 6 reminders, an ad and a window for sharing only after a touch and 10 a day, a rating once in 60 days |
| Things in the scene | `put`, `move`, `play`, `takeAway` | 10 things, 20 changes in a frame, and all go at the end of the event |
| Which game is this | `has`, `hostVersion` | |

- **What the game does not have on the day it goes to the store, no later event can use.** [Building blocks](docs/building-blocks.md) is the list to look through before that day.
- **Before the first release, read [what a studio has to know](docs/building-blocks.md#what-a-studio-has-to-know):** an event can take coins, what a player writes can leave the phone, and `openScreen` opens each name that your game takes.
- **Call `host.Touched()`** when the player touches the badge or the offer. It calls `touched()` of the script.
- **One table:** `EventRules` in `EventHost.cs`. `rules.mjs` reads its text, so the forms, the preview and both checks refuse what the game refuses. `Takes` in it says for each function which arguments are names, texts or numbers. Make the panel again when you change it.
- **A frame** gives all answers and timers together the steps of one call, 20 million. The rest waits for the next frame.
- **A reward comes once,** whenever the game ends. The host saves the reward with the note that it is given, calls `Give(giving, items)`, and closes the note. After a start it gives what is still noted. Save the name `giving` with your player and give nothing for one that you know, as `DemoGame` does.
- **A failure goes home:** `host.Failed(e)` sends the report with the name and version of the event to `/events/failed`, once a day for each version. It has nothing of the player. What your server sees of a request, such as the address and cookies, it sees here too: decide what it keeps.
- **A game copies the files that it wants:** `EventHost.cs`, and beside it `EventViews.cs`, `EventBlocks.cs`, `EventOutside.cs` and `EventStage.cs`, 3 to 10 KB each ([what it costs](docs/building-blocks.md#what-it-costs)).
- `EventHost.cs` has the limits and knows nothing of Unity. `EventRules.May` takes the list `functions` of `NAME.json`: a script that needs another one does not start, unless it asks for it with `has` (`optional` in `NAME.json`).
- `EventOrder.cs` has what `NAME.json` says, and the check of its signature. **Without a key you trust whoever can write on your server.** [With one](docs/programmer.md#sign-what-the-game-does) your team signs what an event gives, when it ends and which module runs, and an old event does not come back.
- `UnityGame.cs` does saved data with the class `Loader`, which keeps the modules too (so not with `WASM_NO_LOADER`), requests, downloads, pictures, sounds and effects in Unity. `DemoGame.cs` is a whole small game with the simplest windows. `StandInShop` sells nothing: put Unity IAP or another store behind `IShop`.
- What a device keeps, a player can change. When a reward is worth something, let your server count it: `Load` and `Save` are virtual.

## What the author writes

`game.d.ts`, beside the script or in a folder above it, says what the game offers. The team that makes the game writes it once.

```ts
declare module "game" {
  export interface Offer { id: string; price: number }
  export function coins(): number
  export function showOffer(offer: Offer): void
  export function ask(text: string, buttons: string[]): Promise<number | null>
}
```

- **A script imports those functions and exports its own,** which the game calls. It can import other files of its folder. There is `console.log`, `setTimeout` and `setInterval`, and no DOM and no Node.
- **Between script and game go** numbers, texts, booleans, `null`, `Uint8Array`, and lists and objects of these. C# gets and gives lists and objects as JSON. `Map`, `Date` and `bigint` do not go.
- **An answer that comes later** is a `Promise` in `game.d.ts`, or a function as the last argument, which the game calls once.
- **An exception in C#** is an `Error` in the script, and the script can catch it, also when the function called another module that broke. So is a value that no script can hold, such as a `long` above 2^53: give it as a text.
- **Names that begin with `glue_`** belong to the code between script and game.
- **A `.js` file** works too. Say the types of its exported functions in JSDoc: a value without a type arrives in C# only when it is a number, text, boolean, `null` or `Uint8Array`, and lists and objects that the script gives arrive as JSON.

## What the check does

`offer.test.json` names calls, answers and waiting times, and what the game's functions give. It has no code, so it means the same everywhere. The [sample](../../samples/scripts/offer.test.json) shows each form.

| In a step | |
|---|---|
| `"call": "start", "with": [..]` | calls a function of the script |
| `"answer": 0` | answers the question that waits longest |
| `"wait": 60` | lets 60 seconds pass |
| `"gives"`, `"throws"` | what has to come back |
| `"game": [["pay", 400]]` | what the script has to call meanwhile, in this order; other calls may stand between |

In `"game"` at the top or in one test, a function has a value, `{ "each": [1, 2] }` for one after the other, or `{ "error": "text" }`.

The tests run on three engines: JZ's module on PocketWasm as players get it, the text in Node, and JZ's module on V8. A fourth is our JavaScript engine in C#, which is not public yet: who has it names the folder of its sources in `JS_ENGINE`. When PocketWasm and V8 agree against Node, JZ compiles that line otherwise than JavaScript is. When only PocketWasm is alone, the fault is ours. The check ends with 1 for any difference, and for a test that does not give what it says.

Before that, `build.mjs` and `check.mjs` name what JZ does otherwise, with file, line and what to do. [test/rules/differences.ts](test/rules/differences.ts) has a line for each of these messages. The most likely ones in an event:

- `toUpperCase` changes only a to z; `localeCompare` compares character codes; there is no `Intl` and no `toLocaleString`.
- `getHours` and its like mean UTC. There is no `setDate`.
- `Date.parse` and `new Date(text)` read only the day and lose the time.
- `Object.freeze` does nothing.
- `Math.sin`, `Math.pow` and others can differ in the last digits.
- A regular expression has to be known when the script is compiled.

`check.mjs` runs the text in Node, which keeps nobody in: a script can reach your files there. Check scripts of strangers in the panel or with `mcp/`.

The check sees only what the tests reach. A line that no test runs was only looked at by the rules.

## The smallest game

**Each module that `build.mjs`, the panel and `approve.mjs` make runs on *Tiny* too,** the build of the engine without exceptions, and the same file runs on *Full*. As the last step, [lower.mjs](lower.mjs) takes the exceptions out, with the tool of [tools/lower](../lower/README.md). That costs an event 0.7 to 2.4 KB of its download and 6 to 9 % more steps ([measured](../../docs/research/2026-12-26-events-on-tiny.md)).

- `lower.wasm` is in the repository, so nobody needs Rust. After a change in `tools/lower`, run `./lower.sh`; `test/run.sh` says when it is too old.
- `build.mjs --simd` and `--tail-calls` leave that step out: such a module needs a game with these parts.
- `check.mjs` plays the module of the game on PocketWasm, and the one that JZ made on V8, so a fault of this step shows too.

## In C#

[csharp](csharp) has `Script`, `JzScript` and `ScriptcScript`. Copy the ones that you need beside the core, `Utf8.cs` with `ScriptcScript`, and in Unity [Checks.cs](../../src/PocketWasm/Checks.cs) too. `ScriptcScript` is not there with `WASM_NO_WASI`.

```csharp
JzScript script = null;
script = new JzScript(new Module(file), new Dictionary<string, Func<object[], object>>
{
	["coins"] = a => coins,
	["showOffer"] = a => { shop.Show(JsonUtility.FromJson<Offer>((string)a[0])); return null; },
	["ask"] = a => { dialog.Show((string)a[0], button => script.Answer(a[2], button)); return null; },
});
script.Call("start", "{\"minutes\":60}");
script.Advance(Time.deltaTime * 1000);      // in Update
```

- **`ask` gets one argument more than `game.d.ts` says**, the last one: give it to `Answer`. In the place of a callback stands the same.
- **A script can also stand still in the middle of a plain call.** Set `script.MayWait = true`, and let a function that `game.d.ts` shows as `ask(..): number` do this: `object one = script.Wait(); dialog.Show(text, button => script.Answer(one, button)); return one;`
  The call that brought the script there gives `null`, frames and timers go on, and one question waits at a time. `JzScript` only.
- **Where it failed:** `ScriptException.Place` is the line of the script, such as `42`, or `1:42` for the second file, and `script.Place` says it after a limit. `script.Report(e)` is a text to send home: the class, the line, which function of the game refused, the steps and, for a trap, its calls. It leaves the message out, because a script can write anything into one.
  The script notes its line as it runs. That costs the sample events up to 4 % more steps and up to 1.4 % more bytes, and a loop that only counts 40 % more steps ([measured](../../docs/research/2026-12-26-line-of-a-script.md)). `build.mjs --fast` leaves it out.
  JZ has source maps too, but only without its optimizer: such a module is 35 % larger, frees no memory between calls, and does not say where an error came from that the script threw.
- **Keep the `Module` when a script can start again.** It holds the code that the last start made, so a sample event of three days takes a third of the time at its second start ([measured](../../docs/research/2026-12-27-where-an-event-goes.md)). A loading thread can do that work for the first start too:
  `var module = new Module(file); new JzScript(module, functions).WarmUp();` and then, on the thread of the game, `script = new JzScript(module, functions)`. Nobody starts the one that prepared, and no function of the game runs there.
- **`script.Steps`** says what an event costs: about one step for each instruction, the same number on each device. A long text that the script gives or gets costs a step for each letter, and an error of the game 5,000.
- **Scripts of strangers, on a server:** set `script.MostSteps` to where `Steps` has to end, and no call gets more than what is left. Making a script costs `script.StepsToMake`.
- **The code at the top of a script** runs with the first call, or when you call `Start()`. By then the script has its `Log` and `Clock`, and your functions know it.
- **An answer fits only the script that asked.** One for the script before it, whose dialog is still open, does nothing.
- **`ScriptException`:** the script threw. It can go on. An error after an `await`, in a timer or in a promise that nobody waits for goes to `Unhandled`. Set it: without it, the call in which such an error happens throws.
- **`WasmTrap`:** the script reached a limit or broke, or the module is none of these compilers. Take a new one.
- **All timers of one `Advance` together** get about the steps of one call. The others run in the next one, in their order.
- **A function of the game that the script needs and that is missing** is a `WasmTrap` when the script is made, not in the middle of an event.
- **Module and class belong together:** JZ says that its form of values can change with each version. Pin both; `package.json` does it for the module.

## JZ or scriptc

[JZ](https://github.com/dy/jz) 1.0.3 is the usual way. [scriptc](https://github.com/vercel-labs/scriptc) 0.6.0 by Vercel Labs takes only strict TypeScript, calls itself experimental, and frees memory while a call runs.

**Credits:** each module holds code of JZ, which is under the MIT licence. Put [its notice](../../unity/THIRD-PARTY-NOTICES.md) where your game names the work of others.

| | JZ | scriptc |
|---|---|---|
| installed | 18 MB, and TypeScript | 1.1 GB, and zig |
| promises, `async` | yes | no: use callbacks |
| the game calls the script from inside a function that the script called | yes | no |

```sh
pnpm --dir scriptc install --frozen-lockfile         # once; zig: python3 -m pip install ziglang==0.16.0
node scriptc/build.mjs gift.ts -o gift.wasm
node check.mjs gift.ts --module gift.wasm
```

## Work on it

`test/run.sh` runs the tests; `IL2CPP=1` runs those of C# as a Unity program too. `conformance/run.mjs` runs JZ's own tests and its part of test262 on PocketWasm. `bundle.mjs`, `compile.mjs`, `compare.mjs` and `check/steps.mjs` ask it for nothing and run in a browser too. Reports are in [docs/research](docs/research).

An exception that starts in C# cannot be caught by a module on this core, so the glue gives errors back as a value and throws them itself. When the core learns it, `check` in `glue.mjs` can go.
