# Your first script in Unity

A script in JavaScript or Lua uses a class of your game. You need no compiler: change the text, press Play, and the new one runs. In a finished game the text can come from your server.

You need the package in your project: [Install](README.md#install).

1. **Turn it on:** *Edit > Project Settings > WebAssembly*, tick *One class for all guests*, *Apply*.
2. **Get the engine:** *Window > Package Manager > WebAssembly > Samples*, import *JavaScript*. In newer versions, such as 6000.3, the Package Manager is below *Window > Package Management*. It brings `quickjs.wasm`, which runs the scripts: 276 KB in the game, zipped.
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
		scripts.Failed += Tell;
		var engine = GetComponent<WasmBehaviour>();
		scripts.AddTo(engine.Imports);
		engine.Started += Begin;
	}

	void Begin(WasmBehaviour engine)
	{
		scripts.First(engine.Instance);
		scripts.Remember();    // a script that never ends takes the engine back to here
		try
		{
			scripts.Run(Script.text, Script.name);
			Debug.Log(scripts.Call("buy", "sword", 30));
			Debug.Log(scripts.Call("buy", "castle", 500));
		}
		catch (ScriptError e) { Tell(e); }
	}

	static void Tell(ScriptError e) { Debug.LogError(e.Message + "\n" + e.Calls); }    // what is wrong, and the line in the script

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

**The same in Lua:** pull `lua.wasm` onto *Asset* and a script in Lua onto *Script*. The C# stays as it is. The file lies in `plugins/guests/engines` of the repository, 103 KB zipped.

```lua Assets/shop.lua.txt
shop.log("the shop is open, you have " .. shop.gold .. " gold")

function buy(item, price)
  local good, why = pcall(shop.pay, price)
  if not good then return "no " .. item .. ": " .. why end
  return "one " .. item .. ", " .. shop.gold .. " gold left"
end
```

## Go on

- **Your editor knows the class:** *Tools > WebAssembly > Write Files For Guests* writes `shop.d.ts` for JavaScript and `shop.d.lua` for Lua. A wrong name is a red line while you type.
- **A mistake in a script** is a `ScriptError`, and `Tell` writes it with its place, such as `TypeError: not a function` and below it `at buy (shop.js:4:8)`. Without the `catch` in `Begin` the component takes it for a module that does not start, says *could not load it*, and the line is not in the Console. The other scripts go on.
- **A script that asks the player** and goes on frames later, objects of the game such as a hero, lists and structs: `docs/scripts.md` in the repository has a small game with them, and `docs/guests.md` all types.
- **A script that never ends** stops at *Million Steps* of the component, 500 at first. Set it to what a frame can bear.
- **A script from your server** is a text as any other: load it with `UnityWebRequest` and give it to `Run`. The engine can come from there too, as [a module from a server](server.md).
- **A large library** starts once and is kept on the device: [Saved starts](README.md#saved-starts). The sample *JavaScript* does it.
- **A plugin in C, Rust or Kotlin** can use the same class: [Your first plugin](first-plugin.md#one-class-for-plugins-and-scripts).
