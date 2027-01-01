# Scripts for apps of different ages

Players do not all have your newest app. This tool looks at each script before you upload it, and says which apps can run it. In Unity the same stands in the menu, and you need no tool: [A new version of the app](../../docs/new-version.md#a-new-version-of-the-app).

```text
$ dotnet run -c Release --project tools/apps -- check Assets/Scripts --to upload
shop.ts:3:1: app 2.0 does not have game.gift. Ask first: if (game.gift)
prices.lua: fits apps 2.0 and 2.1
shop.ts: is for app 2.1. App 2.0 goes on with what it has
looked at shop.ts: tsc and a simple search that knows no types
looked at prices.lua: a simple search that knows no types, for lua-language-server is not there
written: upload/2.0, 2.1
```

Each app has a folder of its own in `upload`, and your game downloads from `upload/` + `Application.version`. TypeScript is JavaScript there. The new files take their places when all of them are written, so an upload that breaks in the middle changes nothing. `shop.js` beside `shop.ts` is an error, for the game asks for both by one name, and so is a script from outside of `FOLDER`.

| | |
|---|---|
| `check FOLDER` | looks at all scripts in the folder and below: `.ts`, `.js`, `.lua`, `.py`, or one of them with `.txt` behind it. Name some to look only at those. `FOLDER` is the one that you chose in Unity |
| `--to UPLOAD` | writes them for your server. Without it the tool only says what it found |
| `--tsc`, `--luals`, `--pyright FILE` | the compiler of TypeScript, the language server of Lua, pyright. Without these the tool takes those of `node_modules` beside your scripts and of the `PATH` |
| `keep FOLDER VERSION` | for a game without Unity: writes down what this version offers. Call it in your build, behind `GuestFiles.Write(FOLDER)`. It writes over no file of your own, such as a `game.d.ts` without *Made from* at its top. `--out` says that players have it now; a new `VERSION` says that of the one before |
| the end | 0: all is well. 1: a script fits no app, or "stop" stopped it; for `keep`, this version breaks scripts that are out. 2: the question was wrong |

**What stands in the folder.** `apps/2.1/` has what app 2.1 offers: `game.wit` for plugins, and `game.scripts.txt` with the names as scripts write them. `apps.json` beside it has three words, and events read the first one in the same place:

```json
{ "oldest": "2.0", "olderApps": "keep", "open": "2.2" }
```

- `oldest`: the oldest app that counts. Without it all of them do.
- `olderApps`: what an app gets when a new script does not fit it. `keep`: the script that it has. `stop`: nobody gets anything until each script fits each app. `warn`: the new script all the same.
- `open`: the app that is still being made. All others are out, and nothing writes into their folders any more.

**What nobody looked at does not fit.** `shop.js:3:1: could not be checked: ';' expected.` stands for a mistake in the text of a script, and `could not be checked: tsc: ...` for a program that is not where you said, that broke, or that did not find the mistakes which this tool puts beside your scripts to try it.

**The programs get settings of this tool,** not your `tsconfig.json`, `.luarc.json` or `pyrightconfig.json`. Your own `.d.ts`, `.d.lua` and `.pyi` files beside the scripts count. Comments such as `@ts-nocheck`, `@ts-ignore`, `---@diagnostic disable` and `# type: ignore` hide no name that an app lacks.

## The simple search

It looks at each script, as in Unity, and beside it the three programs when they are there. What either one finds counts. It knows no types: it finds `game.gift(5)` and `hero.fly(3)`, and follows `const g = game`, `const { gift } = game`, `const gift = game.gift`, `local game = game` and `game['gift']`.

**Where it cannot follow, it says so,** and the script does not fit: `app 2.0 does not have all of game, and this search does not see what becomes of it here`. That is `play(game)`, `game[name]`, `(game as any)`, `Object.keys(game)` and the like. Write `game.gift` at each place. A script with a `game` of its own gets a line too: give yours another name. An app that has all of `game` gets no such line.

**It takes a script for right that asks for a name once, wherever that stands.** `if (game.gift)`, `if game.gift then` and `hasattr(game, "gift")` are questions. `game.gift?.(5)` needs none, and is none for the other places.

**What it does not see:**

- a field of a struct, such as `offer.left`, and a wrong argument. The three programs see both
- a question that comes too late, or says the opposite: `if (!game.gift) game.gift(5)`
- a method of an object with a name that the script, another class of the older app or the language has too: `add`, `get`, `remove`
- a method of an object that the script takes by a name which it puts together, `hero[name]()`, or gives away, `[1, 2].forEach(hero.fly)`
- a value that is missing and goes into something else: `string.upper(game.bonus)`
- what `eval`, `load` or `exec` run

**What no program sees:** whether a script asks before it says a new word of an enum. So this tool takes a script for right when it asks for anything that the older app lacks.

[test/run.sh](test/run.sh) runs each line of its scripts in four real apps of different ages, and then the check has to say the same as they did.
