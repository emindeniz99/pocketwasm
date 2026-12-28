# Repair a method of a game that is in the store

A player finds a sword for 0 coins, and the store takes three days for a new app. When the method that says the price has a mark, a script or a plugin from your server answers in its place, five minutes later. The code in the app stays, and runs again when the repair fails or is taken back.

**Only marked methods can be repaired, and the mark has to be in the app.** So the work is before the release: choose them.

## Which methods are worth a mark

The first mark costs 15 to 20 KB in the app, zipped, and each one more 0.8. A call that nobody repairs takes 1 to 4 ns more. So mark dozens or a hundred, and not each method.

| Mark | For the day when |
|---|---|
| what something costs, and what a reward is | a number is wrong, or players found a way to get too much |
| how hard a level is, how strong an enemy is | everybody leaves at level 12 |
| what a button does, above all one that pays | it charges twice |
| the start of each screen | a screen ends the game for some phones, and you show another one |
| whether a feature is there: `bool HasChat()` | the feature has to go today |
| what the game does with an answer of your server | the server has changed |
| what comes over a text of a player | somebody found a text that breaks the game |

**Mark small methods that decide something** and give an answer. One that does ten things can only be replaced as a whole. When a decision stands in the middle of a long method, take it out into one of its own.

**Do not mark** what runs thousands of times in a frame: a repaired call takes 15 to 36 µs in a script and 0.2 µs in a plugin, on a PC.

## Mark a method

1. Turn on *One class for all guests* in *Project Settings > WebAssembly*. For scripts, take [what their engine needs](script-host.md#the-three-engines) too: *Exceptions* for Lua, *WASI* for JavaScript.
2. Copy [`samples/repairs/Repairs.cs`](../samples/repairs/Repairs.cs) into the game, and `src/WasmCore/Checks.cs` once.
3. Write the head of the method alone, with the mark. Its code goes below it under the name with `Old` in front, and the class becomes `partial`:

```csharp Shop.cs
using LiveGame;
using WasmCore;

[Guest]
public sealed partial class Item
{
	public string Name;
	public int Worth;
}

public partial class Shop
{
	[CanRepair]
	public partial int Price(Item item, int level);

	int OldPrice(Item item, int level)
	{
		return item.Worth - level * 10;
	}
}
```

The rest of the game calls `Price` as before. The compiler says it when something is missing, with the line to write.

- **The types** are [those of `[Guest]`](guests.md#the-types): numbers, texts, lists, enums, and your own structs and classes with `[Guest]`. A `Vector3` or a class without the mark cannot go to a script, and the compiler says so.
- **What cannot have a mark:** a method with `ref` or `out`, a generic one, one that gives a `Task`, one that shares its name with another, and one in a struct or in a class inside of another. Mark a method that these call.
- **Private ones, static ones and those that Unity calls** can have one: `[CanRepair] private partial void Start();` and `void OldStart() { ... }`. Write the word `private`.
- **The name** for who repairs it is `Shop.Price`. `[CanRepair("shop.price")]` gives another one. Like the types, it can never change in an app that is out.

## Repair it

**In JavaScript.** `old` is the code of the app:

```js
repair("Shop.Price", (item, level) => Math.max(1, old(item, level)))
```

**In Lua:** `repair("Shop.Price", function(item, level) return math.max(1, old(item, level)) end)`. In Python it is a `lambda` or a function.

- **When the class of the method has `[Guest]`,** the script gets the object first: `(shop, item, level) => ...`. `old` never takes it.
- **`repairs.has("Shop.Price")`** says whether this app has the mark. A repair for a method that it does not have is an error, and then nothing of the script counts.
- **Write `repair` at the start of the script,** and not in a function that runs later.

**In a compiled plugin,** for a method that is busy: the game writes `repairs.wit` and `old.wit` with [the other files](compiled-plugins.md#in-the-plugin). A plugin has to have each function of an interface, so leave in `repairs.wit` only the lines of what you repair. In Rust:

```rust
impl Guest for Plugin {
    fn shop_price(level: i32) -> i32 {
        old::shop_price(&old::shop_price_item(), level).max(1)
    }
}
```

An object does not come as an argument: `old::shop_price_item()` gives it, and `old::this_shop()` the one whose method it is, when its class has `[Guest]`. A method that gives an object gets it by `old::shop_best_give(&item)`.

## Bring it to the players

[The kit for a live game](live-game.md) brings the plugin: with a signature, for some players first, with a switch and a way back. Put its `LivePlugins` on an object, and this class beside it. It takes scripts; the engine `quickjs.wasm` lies in the app:

```csharp Fixes.cs
using LiveGame;
using UnityEngine;
using WasmCore;

public class Fixes : MonoBehaviour
{
	public LivePlugins Live;
	public WasmFile QuickJs;    // plugins/guests/engines/quickjs.wasm
	Repairs repairs;
	ScriptHost scripts;

	void Start()
	{
		repairs = new Repairs(new MarkedMethods());
		// A repair that failed is a version that failed: the report goes, and the version before comes.
		repairs.Failed += (by, method, e) => Live.Failed(by, e);
		Live.Use("fixes", Prepare, () => repairs.TakeOut("fixes"));
	}

	void Prepare(WasmBehaviour plugin)
	{
		repairs.TakeOut("fixes");
		plugin.Started += x => repairs.Run("fixes", scripts = scripts ?? Engine(), x.Instance);
	}

	// An engine for repairs alone, with what one of them may take.
	ScriptHost Engine()
	{
		var made = new ScriptHost();
		repairs.Give(made);
		var module = new Module(QuickJs.Bytes, false);
		Imports imports = new Wasi().AddTo(made.AddTo(new Imports()), module);
		var engine = new Instance(module, imports, new Store(new Limits { Fuel = 5000000, Bytes = 16 << 20 }));
		engine.Call("_initialize");
		made.First(engine);
		return made;
	}
}
```

```sh
node samples/repairs/pack.mjs fixes.js fixes.wasm
node samples/live-game/publish.mjs LIVE fixes 1 fixes.wasm --key key.pem     # 1 percent, then --percent 100
node samples/live-game/publish.mjs LIVE fixes --off                          # the code of the app for everybody
```

**With a compiled plugin** no engine is needed, and `Prepare` is this:

```csharp
void Prepare(WasmBehaviour plugin)
{
	repairs.TakeOut("fixes");
	var host = new GuestHost();
	plugin.Make = (module, imports, store) => new Instance(module, repairs.AddTo(imports, module, host), store);
	plugin.Started += x => repairs.Use("fixes", x.Instance, host);
}
```

**A new version is there at the second start,** as with each plugin of the kit. *Off* and *back* come while somebody plays.

## What happens when a repair is wrong

| What | The player | The team |
|---|---|---|
| It throws, gives nothing, or a text for a number | gets the answer of the app's code, in the same call | hears of it: which method, the error and its line. The repair is out |
| It never ends | waits for its steps, `Fuel`, once. Then the same | the same |
| It fails after it called `old` | gets what `old` gave. The code of the app does not run a second time, for it may have paid | the same |
| The code of the app throws in `old` | the game sees that exception, as without a repair | nothing. The repair stays |
| It calls the method that it repairs | the code of the app answers inside | nothing |
| It is taken back while it runs | this call ends, and the next one has the app's code | |
| Two repair the same method | the first one stays | an error for the second, of which nothing counts |
| A plugin traps | the app's code. All that this plugin repaired is out, for its memory may be in the middle of something | hears of it |
| Another thread calls the method | the app's code | nothing |

**What a repair did before it failed stays done.** One that takes coins and then fails has taken them, and then the code of the app runs. So let it compute first and act last, best with one `old`.

## Try it before you need it

- [ ] Repair one method of each kind on a phone, with a script that changes something you can see. Take it back.
- [ ] Publish a repair that throws. The game goes on, and the report arrives.
- [ ] Write the list of all names into the notes of the release. In the editor `new MarkedMethods().List` has it.

[What it costs, and why it is built this way](research/2026-12-28-repairs.md).
