# Your first script in Unity

A script in TypeScript uses a class of your game. You need no compiler: change the text, press Play, and the new one runs. In a finished game the text can come [from your server](#from-your-server). You would rather write [JavaScript, Lua or Python](#in-another-language)? The C# stays the same.

You need the package in your project: [Install](README.md#install).

1. **Turn it on:** *Edit > Project Settings > WebAssembly*, tick *One class for all guests*, *Apply*. Do this first: without it the Console says `The type or namespace name 'Guest' could not be found`.
2. **The engine is in the package:** `quickjs.wasm`, in the Project window below *Packages > WebAssembly > Engines*. It runs the scripts and adds 300 KB to the game, zipped. `quickjs-fast.wasm` beside it is for scripts that work in most frames and make thousands of small objects: [when it is worth it](../docs/script-host.md#the-faster-quickjs). Our sample game *Arena* needs 0.2 of the 8.3 ms that a cheap phone has for a frame at 120 a second, with either.
3. **Write the class.** Scripts can use its public members, and nothing else of your game:

```csharp Assets/ShopGame.cs
using System;
using UnityEngine;
using PocketWasm;

[Guest("shop")]
public sealed partial class ShopGame
{
	public int Gold { get; private set; } = 100;

	public void Log(string text) { Debug.Log(text); }

	public void Pay(int price)
	{
		if (price < 0 || price > Gold) throw new InvalidOperationException("not enough gold");
		Gold -= price;
	}
}
```

4. **Let your editor know the class:** *Tools > WebAssembly > Write Files For Guests*, and choose the folder for your scripts, here `Assets`. Unity writes `shop.d.ts` into it, and writes it again after each compile that changes your class. From now on your editor proposes `shop.gold` while you type, and a wrong name is a red line.
5. **Write the script:**

```ts Assets/shop.ts
shop.log(`the shop is open, you have ${shop.gold} gold`)

function buy(item: string, price: number): string {
  try {
    shop.pay(price)
  } catch (error) {
    return `no ${item}: ${(error as Error).message}`
  }
  return `one ${item}, ${shop.gold} gold left`
}
```

Unity takes the types away by itself and keeps the rest, which is JavaScript. It checks no type: your editor does. An `enum`, a `namespace`, `import` and `export` are more than types, and Unity says in the Console what to write in their place.

6. **Bring both together:**

```csharp Assets/ShopScripts.cs
using UnityEngine;
using PocketWasm;

[RequireComponent(typeof(WasmBehaviour))]
public class ShopScripts : MonoBehaviour
{
	public TextAsset Script;
	ScriptHost scripts;

	void Awake()
	{
		scripts = new ScriptHost().Add(new ShopGame());
		scripts.Failed += e => Debug.LogError(e.Message + "\n" + e.Calls);    // mistakes after an await
		var engine = GetComponent<WasmBehaviour>();
		scripts.AddTo(engine.Imports);
		engine.Started += Begin;
	}

	void Begin(WasmBehaviour engine)
	{
		scripts.Start(engine.Instance);
		scripts.Checkpoint();    // a script that never ends takes the engine back to here
		scripts.Run(Script.text, Script.name);
		Debug.Log(scripts.Call("buy", "sword", 30));
		Debug.Log(scripts.Call("buy", "castle", 500));
	}

	void Update()
	{
		scripts.Update();    // answers that a script waits for
	}
}
```

7. **Put *Shop Scripts* on an empty object.** Pull `quickjs.wasm` onto *Asset* of the component **WebAssembly** that comes with it, and `shop.ts` onto *Script*. Press Play. The Console says:

```text
the shop is open, you have 100 gold
one sword, 70 gold left
no castle: not enough gold
```

You cannot pull `shop.ts` onto *Script*? Then another package of your project takes `.ts` files for itself. Choose *WasmTypeScript* in the Inspector of the file.

## From your server

**A server sends JavaScript,** the script without its types. Two things make it:

- **In Unity,** *Tools > WebAssembly > Write Scripts For Upload*. It asks for a folder, looks whether each script fits the apps that players have, and writes `1.0/shop.js` for app 1.0: [more on that](../docs/new-version.md#look-before-you-upload).
- **One file by itself,** with [Node](https://nodejs.org) 22.13 or later, in the folder of your project, on Windows in the bash that comes with Git. Node warns that this is new in it, and writes the same text as Unity:

```sh run
node -p 'require("module").stripTypeScriptTypes(require("fs").readFileSync("Assets/shop.ts", "utf8"))' > shop.js
```

**In a game with players** take [the kit for a live game](../docs/live-game.md#scripts-as-text), four files of C# to copy. `publish.mjs` puts `shop.ts` on your server as JavaScript, for 1 percent of your players first, and `Live.UseText` gives your game the text. You can turn the script off and go back to the one before, and a phone on which it failed twice leaves it alone. Put it in before the release: no download brings C# later.

**Without the kit** it is a text as any other: load it with `UnityWebRequest` and give it to `Run`. Such a script has no switch and no way back, and when the download breaks off you may get half of it. The engine can come from your server too, as [a module](server.md): it needs no part that a new project does not have.

## In another language

**JavaScript** is the same file without `: string`, `: number` and `as Error`, under the name `shop.js.txt`: with `.txt` at its end Unity takes it for a text.

**Lua:** pull `lua.wasm` onto *Asset* and a script in Lua onto *Script*. The C# stays as it is. The file lies beside the other one, 108 KB zipped.

```lua Assets/shop.lua.txt
shop.log("the shop is open, you have " .. shop.gold .. " gold")

function buy(item, price)
  local good, why = pcall(shop.pay, price)
  if not good then return "no " .. item .. ": " .. why end
  return "one " .. item .. ", " .. shop.gold .. " gold left"
end
```

**Python** needs an engine of 3 MB, zipped, that is not in the package. `plugins/guests/build.sh python python.wasm` in a clone of the repository makes it on Linux ([what to know](../docs/script-host.md#python)). Put it below `Assets` and pull it onto *Asset*.

```py Assets/shop.py.txt
shop.log(f"the shop is open, you have {shop.gold} gold")

def buy(item, price):
    try:
        shop.pay(price)
    except GameError as error:
        return f"no {item}: {error}"
    return f"one {item}, {shop.gold} gold left"
```

**C#, Rust, C and others** become a plugin, which a compiler makes: [all languages](../docs/languages.md).

## Without a stutter

The start of an engine holds one frame: 20 ms on a PC, and more than 100 on a cheap phone. Behind a loading screen nobody sees it. In the middle of a game let it take many frames:

1. Set ***Start Milliseconds Per Frame*** of the component **WebAssembly** to 2, the time that the start may take in each frame. Another thread reads the engine then.
2. In `Awake` say what belongs to the start, with your script as its library:

```csharp
engine.StartStep = (x, milliseconds) => scripts.StartFor(x, milliseconds, Script.text, Script.name);
```

3. Take `Start` and `Run` out of `Begin`. `Started` comes when all is done, and the first `Call` finds the functions of your script:

```csharp
void Begin(WasmBehaviour engine)    // all is there
{
	scripts.Checkpoint();
	Debug.Log(scripts.Call("buy", "sword", 30));
	Debug.Log(scripts.Call("buy", "castle", 500));
}
```

**In WebGL** there is no other thread. An engine of the project is as smooth there, and one from a server is read and checked in one frame.

**A script that works long** later can wait for the next frame by itself: [how](../docs/script-host.md#a-script-that-has-much-to-do).

## Go on

- **The files that Unity writes for your editor:** `shop.d.ts` for TypeScript and JavaScript, `shop.d.lua` for Lua, `shop.pyi` for Python. *Project Settings > WebAssembly* shows their folder, and there you change or stop it.
- **Your app is with players, and the next one has more for scripts?** They do not all update. A script asks first: `if (shop.gift) shop.gift(5)`, in Lua `if shop.gift then shop.gift(5) end`. Unity keeps a list of what each version has, tells you where you forgot to ask, and [writes the right scripts for each app](../docs/new-version.md#a-new-version-of-the-app).
- **Write it into `Awake`,** and not into `Start`. The module starts in the component's `Start`, which can come before yours, and then a function that you add is too late.
- **A script saved on Windows** runs as it is: line ends and the mark at the front of a file do no harm.
- **Only scripts, and no plugins that use the class?** Take the tick *Plugins for them* away, below the first one: 18 KB less.
- **A mistake in a script** is a `ScriptError`. The Console says it with its place, such as `shop:1:5: TypeError: not a function` for `shop.logg(...)` in `shop.ts`, and below it the functions on the way there. What stood after it in your C# does not run, so put a `catch` around a script that may fail. The other scripts go on.
- **Your game asks no server at all?** Take the tick *Modules from a server* away in *Project Settings > WebAssembly*. A phone then downloads 550 to 620 KB less, for Unity's own code for the network stays out too.
- **A script that asks the player** and goes on frames later, objects of the game such as a hero, lists and structs: `docs/scripts.md` in the repository has a small game with them, and `docs/guests.md` all types.
- **Scripts that work in each frame** at full speed are not what this is for: [what to take then](../docs/script-host.md#how-fast-scripts-are).
- **A script that never ends** stops at *Million Steps* of the component, 20 at first: some 0.3 seconds on a cheap phone, and less on others. While your game reads its scripts in `Started`, each may take 500, *Million Steps For Long Work*.
- **A large script that you read later** may need more than 20: JavaScript from some 140 KB on, Lua from 125, Python from 7. Read it in `Started`, or raise *Million Steps*.
- **Saving when the app goes to the background:** a plugin [hears of it by itself](../docs/doors.md#what-the-app-tells-a-module), and a script only from your C#. Write it before the release. Without such a function in the script it does nothing. In Lua the text is `if app_event then app_event(1) end`, in Python `if "app_event" in globals(): app_event(1)`:

```csharp
void OnApplicationPause(bool pauses)
{
	if (pauses && GetComponent<WasmBehaviour>().Instance != null)
		scripts.Run("globalThis.app_event?.(1)");
}
```

- **Many scripts,** some 100 KB and more, take part of a second at each start of a cheap phone. A file in which the engine has read them already takes the place of `quickjs.wasm`, and this C# stays as it is: [how to make it](../docs/script-host.md#many-scripts-in-a-file-that-has-started).
- **Buttons and timers of your scripts** need a number for a function, in the app from its first day: [one function for all that happens](../docs/script-host.md#one-function-for-all-that-happens).
- **A large library** starts once and is kept on the device: [Saved starts](README.md#saved-starts), with a tick of its own. The sample *JavaScript* does it.
- **A plugin in C, Rust or Kotlin** can use the same class: [Your first plugin](first-plugin.md#one-class-for-plugins-and-scripts).
