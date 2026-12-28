# Your first script in Unity

A script in JavaScript, Lua or Python uses a class of your game. You need no compiler: change the text, press Play, and the new one runs. In a finished game the text can come from your server.

You need the package in your project: [Install](README.md#install).

1. **Turn it on:** *Edit > Project Settings > WebAssembly*, tick *One class for all guests*, *Apply*.
2. **The engine is in the package:** `quickjs.wasm`, in the Project window below *Packages > WebAssembly > Engines*. It runs the scripts and adds 276 KB to the game, zipped.
3. **Write the class.** Scripts can use its public members, and nothing else of your game:

```csharp Assets/ShopGame.cs
using System;
using UnityEngine;
using WasmCore;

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

4. **Write the script.** The name ends in `.txt`, so that Unity takes it for a text:

```js Assets/shop.js.txt
shop.log(`the shop is open, you have ${shop.gold} gold`)

function buy(item, price) {
  try {
    shop.pay(price)
  } catch (error) {
    return `no ${item}: ${error.message}`
  }
  return `one ${item}, ${shop.gold} gold left`
}
```

5. **Bring both together:**

```csharp Assets/ShopScripts.cs
using UnityEngine;
using WasmCore;

[RequireComponent(typeof(WasmBehaviour))]
public class ShopScripts : MonoBehaviour
{
	public TextAsset Script;
	ScriptHost scripts;

	void Awake()
	{
		scripts = new ScriptHost().Give(new ShopGame());
		scripts.Failed += e => Debug.LogError(e.Message + "\n" + e.Calls);    // mistakes after an await
		var engine = GetComponent<WasmBehaviour>();
		scripts.AddTo(engine.Imports);
		engine.Started += Begin;
	}

	void Begin(WasmBehaviour engine)
	{
		scripts.First(engine.Instance);
		scripts.Remember();    // a script that never ends takes the engine back to here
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

6. **Put *Shop Scripts* on an empty object.** Pull `quickjs.wasm` onto *Asset* of the component **WebAssembly** that comes with it, and `shop.js.txt` onto *Script*. Press Play. The Console says:

```text
the shop is open, you have 100 gold
one sword, 70 gold left
no castle: not enough gold
```

**The same in Lua:** pull `lua.wasm` onto *Asset* and a script in Lua onto *Script*. The C# stays as it is. The file lies beside the other one, 108 KB zipped.

```lua Assets/shop.lua.txt
shop.log("the shop is open, you have " .. shop.gold .. " gold")

function buy(item, price)
  local good, why = pcall(shop.pay, price)
  if not good then return "no " .. item .. ": " .. why end
  return "one " .. item .. ", " .. shop.gold .. " gold left"
end
```

**In Python** too, with an engine of 3 MB, zipped, that is not in the package. `plugins/guests/build.sh python python.wasm` in a clone of the repository makes it on Linux ([what to know](../docs/script-host.md#python)). Put it below `Assets` and pull it onto *Asset*.

```py Assets/shop.py.txt
shop.log(f"the shop is open, you have {shop.gold} gold")

def buy(item, price):
    try:
        shop.pay(price)
    except GameError as error:
        return f"no {item}: {error}"
    return f"one {item}, {shop.gold} gold left"
```

## Without a stutter

The start of an engine holds one frame: 20 ms on a fast phone, up to 134 on a cheap one. Behind a loading screen nobody sees it. In the middle of a game let it take many frames:

1. Set ***Start Milliseconds*** of the component **WebAssembly** to 2. It is the time that the start may take in each frame. An engine from a file or from your server is then read on another thread.
2. Begin what takes long, in place of `First`, `Run` and `Call`:

```csharp
	void Begin(WasmBehaviour engine)
	{
		scripts.Begin(engine.Instance).Ended += start => scripts.Remember();
		scripts.Begin(Script.text, Script.name);
		scripts.BeginCall("buy", "sword", 30).Ended += call => { if (call.Error == null) Debug.Log(call.Result); };
		scripts.BeginCall("buy", "castle", 500).Ended += call => { if (call.Error == null) Debug.Log(call.Result); };
	}
```

They run one after the other, for 2 milliseconds in each `scripts.Update()`. The Console says the same as before.

**`Run` and `Call` still work at any time.** They end first what you have begun, all in that frame, so a script never misses what came before it. Wait for `Ended` when that would be too long. [All rules](../docs/script-host.md#over-many-frames).

**In WebGL** there is no other thread. An engine of the project is as smooth there, and one from a server is read in one frame.

## Go on

- **Your editor knows the class:** *Tools > WebAssembly > Write Files For Guests* writes `shop.d.ts` for JavaScript and `shop.d.lua` for Lua. A wrong name is a red line while you type.
- **Write it into `Awake`,** and not into `Start`. The module starts in the component's `Start`, which can come before yours, and then a function that you add is too late.
- **A script saved on Windows** runs as it is: line ends and the mark at the front of a file do no harm.
- **Only scripts, and no plugins that use the class?** Take the tick *Plugins for them* away, below the first one: 18 KB less.
- **A mistake in a script** is a `ScriptError`. The Console says it with its place, such as `shop.js:1:5: TypeError: not a function` for `shop.logg(...)`, and below it the functions on the way there. What stood after it in your C# does not run, so put a `catch` around a script that may fail. The other scripts go on.
- **Your game asks no server at all?** Take the tick *Modules from a server* away in *Project Settings > WebAssembly*. A phone then downloads 550 to 620 KB less, for Unity's own code for the network stays out too.
- **A script that asks the player** and goes on frames later, objects of the game such as a hero, lists and structs: `docs/scripts.md` in the repository has a small game with them, and `docs/guests.md` all types.
- **Scripts that work in each frame** run 4 to 5 times as fast with the tick *Fast JavaScript* or *Fast Lua*: [Other ticks](settings.md#other-ticks).
- **A script that never ends** stops at *Million Steps* of the component, 500 at first. Set it to what a frame can bear.
- **A script from your server** is a text as any other: load it with `UnityWebRequest` and give it to `Run`. The engine can come from there too, as [a module from a server](server.md): it needs no part that a new project does not have.
- **A large library** starts once and is kept on the device: [Saved starts](README.md#saved-starts), with a tick of its own. The sample *JavaScript* does it.
- **A plugin in C, Rust or Kotlin** can use the same class: [Your first plugin](first-plugin.md#one-class-for-plugins-and-scripts).
