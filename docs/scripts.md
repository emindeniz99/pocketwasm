# Scripts as text: TypeScript, JavaScript, Lua, Python

A script engine is a module like any other: the game ships or downloads one file, and then runs scripts as text, without a compiler. **In Unity begin with [Your first script](../unity/first-script.md).** This page does the same in a .NET program, with more of it: objects, and a script that waits for the player. You come from [MoonSharp or xLua](lua.md)?

`ScriptHost` runs them. You mark a class of your game with `[Guest]`, and scripts in TypeScript, JavaScript, Lua 5.5 and Python 3.15 use it: objects, lists, records, enums, and answers of the player that they wait for. Your editor knows the types.

| | TypeScript, JavaScript | Lua | Python |
|---|---|---|---|
| The engine, zipped | 300 KB | 108 KB | 2,994 KB |
| | [ready in the repository](../plugins/guests/engines/LICENSES.md) | the same | you build it, on Linux x64 |

In the app `ScriptHost` takes 36 KB, zipped, once for all three. An engine can come from your server.

Python has [some things to know](script-host.md#python). It also runs [as a program](#lua-or-python-as-a-program), with files in and text out, for a server or a tool: 2.4 MB zipped without what is for debuggers, and its library of 3 to 10 MB. Your scripts are known when you make an event? Then [TypeScript that becomes a module](../tools/scripts/README.md) is smaller and faster. [All languages](languages.md)

`WASM` is your clone of this repository in all commands, as `export WASM=~/pocketwasm`. On Windows take the bash that comes with Git. You need the .NET SDK 10, and for TypeScript [Node](https://nodejs.org) 22.13 or later. QuickJS and Lua are under the MIT licence.

## Classes of the game, in TypeScript and Lua

The two engines lie ready in the repository: QuickJS-ng and Lua, both from their source with a small half of ours. They run on each system. QuickJS itself is as its makers publish it. [A faster one](script-host.md#the-faster-quickjs) with two changes of ours lies beside it, for games whose scripts work hard in most frames: nine small games take 205 ms with it on a cheap phone, calculated, and 250 with the original. In an empty folder:

```sh run
cp $WASM/plugins/guests/engines/quickjs.wasm $WASM/plugins/guests/engines/lua.wasm .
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
    <ProjectReference Include="$(WASM)/src/PocketWasm.Guests/PocketWasm.Guests.csproj" />
    <ProjectReference Include="$(WASM)/src/PocketWasm.Guests/Generator/PocketWasm.Guests.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
```

Mark what scripts may use. Public members are there for them, and nothing else is:

```csharp game/Game.cs
using PocketWasm;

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

```ts game/heal.ts
const hero = game.find('Ada')!
if (await game.ask(`${hero.hp} points. Heal for 30 gold?`, ['yes', 'no']) === 0) {
  game.pay(30)
  game.log(`${hero.heal(50)} points, ${game.gold} gold left`)
}
try { game.pay(500) } catch (e) { game.log((e as Error).message) }
function onHit(who: Hero, damage: number) { return `${who.hp - damage} left` }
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
using PocketWasm;

var game = new Game();
var scripts = new ScriptHost().Add(game);
scripts.Failed += e => Console.WriteLine("failed: " + e.Message + "\n" + e.Calls);   // behind an await no call of yours can throw it

var engine = new Module(File.ReadAllBytes(args[0]));
var instance = new Instance(engine, scripts.AddTo(new Imports()), new Store(new Limits { Fuel = 50_000_000, Bytes = 32 << 20 }));
if (instance.Export("_initialize") != null) instance.Call("_initialize");   // an engine that has started already has none
scripts.Start(instance);
scripts.Checkpoint();   // where a script that never ends takes the engine back to

scripts.Run(File.ReadAllText(args[1]), args[1]);
for (int frame = 0; scripts.IsWaiting; frame++)   // your Update
{
    if (frame == 3) game.Window!.SetResult(0);    // the player presses yes
    scripts.Update();
}
Console.WriteLine(scripts.Call("onHit", game.Find("Ada"), 5));
```

The engine runs JavaScript, which is TypeScript without its types. Node takes them away, and each line stays where it is. Your editor checks them, with [a file that the game writes](script-host.md#in-an-editor). In Unity you need none of this: it does it by itself.

```sh run
node -p 'require("module").stripTypeScriptTypes(require("fs").readFileSync("game/heal.ts", "utf8"))' > game/heal.js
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

- **[Scripts in full](script-host.md)** has errors, limits, numbers, a saved start and files that type your scripts in an editor.
- **[One class for every guest](guests.md)** has all types that a class can use. The same class serves plugins in Rust, C, C++, Go and Kotlin.
- **[A new version](new-version.md)** of a script while the old one still waits for the player: an engine for each, and the state goes from one to the other.
- **A press, a timer, a drag:** a script cannot give your game a function, but a number for one. [One function for all that happens](script-host.md#one-function-for-all-that-happens), from the first day.
- **Each call has the `Fuel` of the store.** A script without an end is a `ScriptError`, and the engine goes back to `Checkpoint()`.
- **A library of yours that takes long to load** loads once on your computer, and the game begins behind it: [many scripts in a file that has started](script-host.md#many-scripts-in-a-file-that-has-started). On the device do it with [a saved start](script-host.md#save-the-start).
- **In Unity** the tick *One class for all guests* brings `ScriptHost` and the generator: [your first script](../unity/first-script.md).
- **Scripts of others,** such as of players: an engine and a store for each, and a class with what they may do. [Plugins of others](plugins-of-others.md).

## Lua or Python as a program

Both run as programs for WASI, with the script as a file. A Unity app needs [the tick *Files for programs*](../unity/settings.md#files-of-a-program) for that. `$WASM/test/Languages/run.sh lua python` builds Lua from its source, fetches Python, and leaves `lua.wasm` and `python.wasm` in `~/.cache/pocketwasm-tests/languages/out`, and `wasi.wasm`, [the plugin for files](../plugins/wasi/README.md), one folder above. The file system is [plugins/files/files.wasm](../plugins/files/README.md).

```csharp
var services = new Services { Files = new Module(filesFile), Folder = folder, MaxBytes = 64 << 20, Arguments = new[] { "lua", "/hello.lua", "Ada" }, Write = (stream, bytes) => Show(bytes) };
services.WriteFile("hello.lua", script);
Instance program = services.Start(new Module(luaFile), new Module(wasiFile), limits: new Limits { Fuel = 1_000_000_000, Bytes = 64 << 20 });
int code = Services.Run(program);
services.Close();
```

Python takes 256 MB for `Bytes` and wants its library in the folder as `lib/python315.zip`, with the folder `lib/python3.15/lib-dynload` beside it. A short script took 0.3 seconds in Lua and 1 in Python, on .NET, with the reading of the module. Keep the `Module` for the next one.

## You come from MoonSharp or xLua

[lua.md](lua.md) says what you win and lose, with numbers, and which word of theirs is which here.
