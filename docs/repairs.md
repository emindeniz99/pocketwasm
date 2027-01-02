# Repair a function of a game that is in the store

**A rule that will change belongs into a script or a plugin from the first day.** Prices, events and how hard a level is are then only a download, and you need none of this. A number alone belongs into a setting from your server. The line below is for what you did not foresee: a sword that costs less than nothing, while the store looks at the new app for three days.

**The line has to be in the app before the release.** Nobody can add one later. Give it to 20 or 50 functions that decide something: what a thing costs, what a reward is, what the button that pays does, whether a screen opens. Not to what runs a thousand times in a frame.

## In the game

Copy [`samples/repairs/Repairs.cs`](../samples/repairs/Repairs.cs), and turn on *One class for all guests*. Then each function gets a name and one line:

```csharp Shop.cs
using LiveGame;
using PocketWasm;

public static class Marks
{
	public static readonly Repair Price = new Repair("Shop.Price"), Open = new Repair("Shop.Open");
}

[Guest]
public sealed partial class Item
{
	public int Worth;
}

[Guest("shop")]
public sealed partial class Shop
{
	public int Opened;

	public int Price(Item item, int level)
	{
		if (Marks.Price.Takes(out int price, item, level)) return price;
		return item.Worth - level * 10;
	}

	public void Open()
	{
		if (Marks.Open.Takes(out object _)) return;
		Opened++;
	}
}

public static class Scripts
{
	// An engine of its own for each version, with what a repair may take.
	public static ScriptHost Repair(Repairs repairs, Shop shop, byte[] engine, string by, string script)
	{
		var scripts = new ScriptHost().Add(shop).Add(repairs);
		var instance = new Instance(new Module(engine), scripts.AddTo(new Imports()), new Store(new Limits { Fuel = 5000000, Bytes = 16 << 20 }));
		instance.Call("_initialize");
		scripts.Start(instance);
		repairs.Run(by, scripts, script);
		return scripts;
	}
}
```

At the start: `var repairs = new Repairs(Marks.Price, Marks.Open);` with all marks, and `repairs.Failed = (by, name, e) => live.Failed(by, e);` for the report of [the kit for a live game](live-game.md). `repairs.TakeOut("fixes")` takes all repairs of `fixes` back.

## The repair

A global function of the script, and its name. It calls the function that it repairs, and gets the code of the app:

```ts
function price(item: Item, level: number): number { return Math.max(1, shop.price(item, level)); }
repairs.add("Shop.Price", "price");
```

Lua and Python do the same. In a compiled plugin the function is one of a class with [`[GuestExports]`](compiled-plugins.md), and the game says which belongs where:

`if (fixes.Has("Price")) repairs.Add("fixes", "Shop.Price", a => fixes.Price((Item)a[0], (int)a[1]));`

Arguments are those of [`[Guest]`](guests.md#the-types). Give an enum as `(int)kind`. A repair gives back a text, yes or no, an object or a struct of the game, or a number as `int`, `long`, `float` or `double`; for another kind of number the code of the app runs.

## When it goes wrong

- **An error, a trap, too many steps, no answer, a text or 1.5 for a whole number:** the code of the app runs in the same call. All repairs of this script or plugin are out, and `Failed` says why.
- **What the repair did before stays done.** Did it call the code of the app before it failed? Then a function without a result, such as one that pays, does not run a second time, and `Failed` still tells you. One with a result does, because the game needs the number: let a repair of such a function call it last.
- **Two for one function:** the first stays. The second is an error, and nothing of its script counts.
- **Another thread** gets the code of the app.

## What it costs

As IL2CPP code on a PC, one argument there and one back:

| | |
|---|---|
| A call that nobody repairs | 2 ns more, and 4 in all when 1,000 marked functions take turns. No garbage |
| A repaired call in JavaScript | 3 µs, and 11 with an object and the code of the app |
| The first marked function, in a game that has scripts | 10 KB in the app, zipped |
| Each one more | 0.1 KB |
| A game without the file | nothing |

## Left out

- **A look at the call by the compiler.** Nothing says that a mark is missing in `new Repairs(...)`, or that a repair has the wrong types. The first call says it.
- **A repair without a line in the app,** as xLua has it. That needs a tool that changes the assemblies in Unity's build.
- **The result of the app's code is not kept** for a repair that fails after it.
- **A way to the players for the text of a script.** [The kit for a live game](live-game.md#scripts-as-text) is that way, for plugins and for scripts. Who can write on your server changes your prices, unless the app has a key.
- More than three arguments: give an object with `[Guest]`. Or copy one more `Takes`.
