# Scripts as text: JavaScript, Lua, Python

A script engine is a module like any other: the game ships or downloads one file, and then runs scripts as text, without a compiler. This page is for scripts of your team or of players, and for somebody who comes from [MoonSharp or xLua](lua.md).

| Language | Its file, zipped | Functions of the game in scripts | |
|---|---:|---|---|
| JavaScript, QuickJS | 303 KB | yes, with a class that you copy | [below](#javascript-with-functions-of-the-game) |
| JavaScript, Lua 5.5 or Python 3.15 | 279, 107 and 2,994 KB | yes, with the classes that you mark with `[Guest]`, and `await` for answers that come later | [guests.md](guests.md#give-it-to-scripts) |
| Lua 5.5 or Python 3.15 | 125 KB; 2,352 KB and its library of 3 to 10 MB | no: arguments and files in, text out | [below](#lua-or-python-as-a-program) |

Your scripts are known when you make an event? Then [TypeScript that becomes a module](../tools/scripts/README.md) is smaller and faster. [All languages](languages.md)

## JavaScript with functions of the game

`WASM` is your clone of this repository, as `export WASM=~/csharp-wasm-core`. You need the .NET SDK 10, and npm to fetch QuickJS, which is under the MIT licence. In an empty folder:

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
// QuickJS names functions for modules of its own, which a script like this never calls.
Imports imports = scripts.AddTo(new Imports { MissingFunctionsTrap = true });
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

The copied files do not use C#'s checks for null, so switch those off:

```sh run
cd scripts
dotnet run -p:Nullable=disable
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
- **A call runs to its end.** `QuickJs.cs` does not go on in the next frame, and `c.Wait()` in a function that it calls is a trap. Events in TypeScript [can stand still](../tools/scripts/README.md#in-c) and wait for the player.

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

[lua.md](lua.md) says what you win and lose, with numbers, and which word of theirs is which here.
