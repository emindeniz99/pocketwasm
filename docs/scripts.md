# Scripts as text: JavaScript, Lua, Python

A script engine is a module like any other: the game ships or downloads one file, and then runs scripts as text, without a compiler. This page is for scripts of your team or of players, and for somebody who comes from [MoonSharp or xLua](#you-come-from-moonsharp-or-xlua).

**There are two ways to run scripts in C#. Take the first one,** `ScriptHost`, unless a line on the right is what you need:

| | [`ScriptHost`](#classes-of-the-game-in-javascript-and-lua) | [`QuickJs.cs`, a file to copy](#javascript-with-the-published-engine) |
|---|---|---|
| Languages | JavaScript and Lua 5.5, with one class of the game for both | JavaScript |
| What scripts get | classes, objects, lists, records and enums of the game, with types for the editor | functions that take and give numbers, texts, true and false |
| A script waits for the player | yes: `await` in JavaScript, a plain call in Lua | no |
| The engine, zipped | 279 KB for JavaScript, 107 for Lua. A script of ours builds both, on Linux x64 | 303 KB, as npm has it. Nothing to build |
| In the app | 36 KB, zipped | less: one file of 10 KB source. Not measured |
| In Unity | the tick *One class for all guests* | copy three files, or import the sample *JavaScript* |

Python runs [as a program](#lua-or-python-as-a-program), with files in and text out. Its file has 12 MB zipped and its library 3 to 10 more: good for a server or a tool. Your scripts are known when you make an event? Then [TypeScript that becomes a module](../tools/scripts/README.md) is smaller and faster. [All languages](languages.md)

`WASM` is your clone of this repository in all commands, as `export WASM=~/csharp-wasm-core`. You need the .NET SDK 10, and npm to fetch QuickJS, which is under the MIT licence.

## Classes of the game, in JavaScript and Lua

First the two engines. QuickJS is the published one with 19 KB of ours, and Lua comes from lua.org. The script brings its tools the first time, some 350 MB, and runs on Linux x64 only: on Windows take WSL, on a Mac a container. In an empty folder:

```sh run
npm pack quickjs-wasi@3.11.0
tar -xzf quickjs-wasi-3.11.0.tgz
$WASM/plugins/guests/build.sh quickjs package/quickjs.wasm quickjs.wasm
$WASM/plugins/guests/build.sh lua lua.wasm
dotnet new console -o game
```

The project needs the engine and a source generator, which writes the code for your classes while they compile:

```xml game/game.csproj
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$(WASM)/src/WasmCore.Guests/WasmCore.Guests.csproj" />
    <ProjectReference Include="$(WASM)/src/WasmCore.Guests/Generator/WasmCore.Guests.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
```

Mark what scripts may use. Public members are there for them, and nothing else is:

```csharp game/Game.cs
using WasmCore;

[Guest("game")]
public sealed partial class Game
{
    readonly Hero ada = new Hero();
    public int Gold { get; private set; } = 100;
    internal TaskCompletionSource<int>? Window;

    public void Log(string text) => Console.WriteLine(text);
    public Hero? Find(string name) => name == "Ada" ? ada : null;

    public void Pay(int price)
    {
        if (price < 0 || price > Gold) throw new InvalidOperationException("not enough gold");
        Gold -= price;
    }

    // The player answers some frames later. The script waits for it, and the game goes on.
    public Task<int> Ask(string text, string[] buttons)
    {
        Console.WriteLine($"[{text} {string.Join(" / ", buttons)}]");
        return (Window = new TaskCompletionSource<int>()).Task;
    }
}

[Guest]
public sealed partial class Hero
{
    public int Hp { get; private set; } = 40;
    public int Heal(int points) => Hp += points;
}
```

The same script twice. An error of the game is an error in the script:

```js game/heal.js
const hero = game.find('Ada')
if (await game.ask(`${hero.hp} points. Heal for 30 gold?`, ['yes', 'no']) === 0) {
  game.pay(30)
  game.log(`${hero.heal(50)} points, ${game.gold} gold left`)
}
try { game.pay(500) } catch (e) { game.log(e.message) }
globalThis.onHit = (who, damage) => `${who.hp - damage} left`
```

```lua game/heal.lua
local hero = game.find("Ada")
if game.ask(hero.hp .. " points. Heal for 30 gold?", { "yes", "no" }) == 0 then
  game.pay(30)
  game.log(hero:heal(50) .. " points, " .. game.gold .. " gold left")
end
local good, why = pcall(game.pay, 500)
if not good then game.log(why) end
function onHit(who, damage) return (who.hp - damage) .. " left" end
```

```csharp game/Program.cs
using WasmCore;

var game = new Game();
var scripts = new ScriptHost().Give(game);
scripts.Failed += e => Console.WriteLine("failed: " + e.Message + "\n" + e.Calls);   // behind an await no call of yours can throw it

var engine = new Module(File.ReadAllBytes(args[0]));
// QuickJS asks WASI for the time. Lua asks for nothing.
Imports imports = new Wasi().AddTo(scripts.AddTo(new Imports()), engine);
var instance = new Instance(engine, imports, new Store(new Limits { Fuel = 50_000_000, Bytes = 32 << 20 }));
instance.Call("_initialize");
scripts.First(instance);
scripts.Remember();   // where a script that never ends takes the engine back to

scripts.Run(File.ReadAllText(args[1]), args[1]);
for (int frame = 0; scripts.IsWaiting; frame++)   // your Update
{
    if (frame == 3) game.Window!.SetResult(0);    // the player presses yes
    scripts.Update();
}
Console.WriteLine(scripts.Call("onHit", game.Find("Ada"), 5));
```

```sh run
dotnet run --project game quickjs.wasm game/heal.js
dotnet run --project game lua.wasm game/heal.lua
```

Both print the same:

```text
[40 points. Heal for 30 gold? yes / no]
90 points, 70 gold left
not enough gold
85 left
```

- **[One class for every guest](guests.md)** has all types, the limits, errors, and files that type your scripts in an editor. The same class serves plugins in Rust, C, C++ and Go.
- **Each call has the `Fuel` of the store.** A script without an end is a `ScriptError`, and the engine goes back to `Remember()`.
- **In Unity** the tick *One class for all guests* brings `ScriptHost` and the generator: [a class in Unity](../unity/first-plugin.md#one-class-for-plugins-and-scripts). Call `scripts.Update()` in `Update`.

## JavaScript with the published engine

Three files of C# to copy, and QuickJS as npm has it. Functions of the game take and give numbers, texts, true, false and null:

```sh run
dotnet new console -o scripts
dotnet add scripts reference $WASM/src/WasmCore/WasmCore.csproj
cp $WASM/samples/two-engines/QuickJs.cs $WASM/samples/two-engines/IScripts.cs $WASM/tools/scripts/csharp/Utf8.cs scripts/
npm pack quickjs-wasi@3.11.0
tar -xzf quickjs-wasi-3.11.0.tgz
cp package/quickjs.wasm scripts/
```

A script that asks the game for a price:

```js scripts/shop.js
function buy(item) {
  const cost = price(item)
  if (cost === null) return `no ${item} here`
  log(`${item} costs ${cost}`)
  return `sold, ${cost - 3} with a discount`
}
```

```csharp scripts/Program.cs
using System.Text.Json;
using WasmCore;
using WasmCore.Samples;

var quickjs = new Module(File.ReadAllBytes("quickjs.wasm"));
var scripts = new QuickJs();
// What scripts may call. A value is a double, a string, a bool or null.
scripts.Give("log", a => { Console.WriteLine(a[0]); return null; });
scripts.Give("price", a => (string)a[0] == "sword" ? 23.0 : null);

var store = new Store(new Limits { Fuel = 50_000_000, Bytes = 16 << 20 });
Imports imports = scripts.AddTo(new Imports());
var instance = new Instance(quickjs, new Wasi().AddTo(imports, quickjs), store);
instance.Call("_initialize");
scripts.First(instance);

scripts.Run(File.ReadAllText("shop.js"));
Console.WriteLine(Buy("sword"));
Console.WriteLine(Buy("shield"));

// A new text takes the place of the old one: that is a reload.
scripts.Run("function buy(item) { return 'closed today' }");
Console.WriteLine(Buy("sword"));

// A mistake and an endless loop end in a ScriptError, and the game goes on.
try { scripts.Run("nothing.at.all"); } catch (ScriptError e) { Console.WriteLine(e.Message); }
try { scripts.Run("for (;;);"); } catch (ScriptError e) { Console.WriteLine(e.Message); }

// JSON makes a text of the script out of a value, whatever is in it.
object Buy(string item) => scripts.Run($"buy({JsonSerializer.Serialize(item)})");
```

```sh run
cd scripts
dotnet run
```

```text
sword costs 23
sold, 20 with a discount
no shield here
closed today
ReferenceError: nothing is not defined
too much time
```

- **After an endless loop** the engine goes back to the state that it had after `First`. Scripts that you ran later are gone: run them again.
- **In Unity** copy the same three files and `Checks.cs` of `src/WasmCore`. The sample *JavaScript* of [the package](../unity/README.md#install) has them, with QuickJS from an address.
- **QuickJS is ready faster** when your computer did its start: [tools/started](../tools/started/README.md).
- **A call runs to its end,** with what stands behind an `await` or in a `then`. The value of an `async` function is what it came to, and an error in it that nobody catches is a `ScriptError`. `QuickJs.cs` does not go on in the next frame, and `c.Wait()` in a function that it calls is a trap. Events in TypeScript [can stand still](../tools/scripts/README.md#in-c) and wait for the player.

## Lua or Python as a program

Both run as programs for WASI, with the script as a file. `$WASM/test/Languages/run.sh lua python` builds Lua from its source, fetches Python, and leaves `lua.wasm` and `python.wasm` in `~/.cache/csharp-wasm-core-tests/languages/out`, and `wasi.wasm`, [the plugin for files](../plugins/wasi/README.md), one folder above.

```csharp
var services = new Services { Folder = folder, MostBytes = 64 << 20, Arguments = new[] { "lua", "/hello.lua", "Ada" }, Write = (stream, bytes) => Show(bytes) };
services.WriteFile("hello.lua", script);
Instance program = services.Start(new Module(luaFile), new Module(wasiFile), limits: new Limits { Fuel = 1_000_000_000, Bytes = 64 << 20 });
int code = Services.Run(program);
services.Close();
```

Python takes 256 MB for `Bytes` and wants its library in the folder as `lib/python315.zip`, with the folder `lib/python3.15/lib-dynload` beside it. A short script took 0.3 seconds in Lua and 1 in Python, on .NET, with the reading of the module. Keep the `Module` for the next one.

## You come from MoonSharp or xLua

| You know | Here, with `ScriptHost` |
|---|---|
| `new Script()`, `new LuaEnv()` | an `Instance` of the engine. Each has memory of its own, and its `Limits` |
| `DoString` | `scripts.Run(text, name)` |
| `UserData.RegisterType<Hero>()`, `[LuaCallCSharp]` | `[Guest]` on the class, which is `partial` then |
| `script.Globals["game"] = game` | `scripts.Give(game)`, for a class with `[Guest("game")]` |
| `script.Globals["price"] = (Func<string, double>)Price` | a method of that class |
| `script.Call(script.Globals["buy"], "sword")`, `Global.Get` | `scripts.Call("buy", "sword")` |
| `[CSharpCallLua]`, a delegate or event for a script | not there. C# calls a function of the script by its name |
| tables between C# and scripts | lists, and a struct with `[Guest]`. For a table with any names a `Dictionary<string, object>` in `Call` |
| coroutines that wait for the game | a method that gives a `Task`: a line in Lua waits for it, and JavaScript writes `await`. Coroutines of Lua itself are there |
| reload of a script | `Run` the new text. For a clean start make a new `Instance` |
| `[Hotfix]`, replacing a method of C# | not there. Only what you put into a script can change later |
| `CoreModules.Preset_HardSandbox` | always so: a script reaches what you mark, no files and no network. `io`, `os`, `package` and `debug` of Lua are not there |
| `require` | not there: `Run` the library first |
| `AutoYieldCounter`, a script that does not end | `Limits.Fuel`, and `Limits.Bytes` for memory |
| `link.xml`, generated wrappers, native libraries for each platform | none of them. The compiler writes the wrappers, and nothing is found by its name at run time |

A script runs slower here than in xLua, whose Lua is native code. [Numbers for QuickJS](research/2026-12-26-speed.md)
