# You have MoonSharp or xLua: what do you win here, and what do you lose?

Lua 5.5 runs on this engine as a module of 103 KB, with [your classes in it](script-host.md). [MoonSharp](https://www.moonsharp.org) is a Lua in C#, and it has [a fork](https://github.com/emindeniz99/moonsharp) with Lua 5.5 and an engine of its own. [xLua](https://github.com/Tencent/xLua) brings the Lua in C to Unity.

**You need Lua and nothing else, in pure C#? Take the fork of MoonSharp, not this engine.** It is 20 times as fast as Lua interpreted here and 2.7 times as fast as Lua here at its best. A script calls C# in 0.1 µs, without garbage. It has limits for time and memory, and a debugger. It has no release yet, and by its own README nobody has opened its package in a Unity editor.

**Where the others win too:**

- **xLua** has the fastest Lua, in C, and can replace all methods of the C# classes that have its attribute, in a finished game. Here [a mark and a second name](repairs.md) do that for methods with the types of `[Guest]`. You ship a library for each platform, and you trust the scripts.
- **The original MoonSharp** is as fast as Lua interpreted here on a PC, and three times as fast in WebGL. Its calls into C# take 0.4 to 1.8 µs, 2 here.

**What you win here:**

- **A small app.** 119 KB, and the module of 103 KB can come from your server. The fork adds 1,310 KB, 103 more than the original.
- **More than Lua.** The same class of your game serves [JavaScript and Python](scripts.md) and plugins in Rust, C and Go, and the engine runs [other ready programs](ready-programs.md).
- **A limit in steps**, `Fuel`, that is the same on each device, and a limit for all memory. A script that is stopped, and all that it did, [can be taken back](use.md#states-and-starts).
- **Lua itself,** the C of lua.org: texts are bytes, and `__gc` and weak tables work.
- **No garbage** in C#, neither from calls with numbers nor from what scripts compute.

**So:** Lua is a second language in your game, or its download counts: take it here. Lua is the main thing: take the fork, or xLua when it must be the fastest. What you have works, and you trust the scripts: keep it.

## The numbers

Nine small games, the same file `games.lua` in each engine, with the same results, as IL2CPP code with `-O3` on one core of the same cloud machine, the best of three runs. WebGL is a build for a browser, in Chromium on that machine.

| | MoonSharp 3.0, the original | MoonSharp, the fork | Lua 5.5 here | Lua 5.5 here, as C# | the Lua 5.3 in C of xLua | its LuaJIT |
|---|---:|---:|---:|---:|---:|---:|
| The games, geometric mean, ms | 34 | **1.6** | 32 | 4.3 | 1.0 | 0.1; as on an iPhone, 0.4 |
| the same in WebGL | 23 | **2.8** | 81 | 8.1 | not measured | does not run there |
| Start, ms | 11 | 2 | 4 to read, 2 to start | 4 and 1 | 1 | 0.3 |
| Start in WebGL, ms | 30 | 6 | 16 and 6 | 17 and 12 | not measured | |
| Lua calls a method of C# with two numbers, µs | 1.8 | **0.10** | 2.2 | 1.3 | 0.02 or more | 0.02 or more |
| the same with a text, µs | 1.1 | 0.10 | 2.7 | 1.5 | 0.22 or more | 0.27 or more |
| Lua calls a callback that you write by hand, two numbers, µs | 0.37 | 0.21 | | | | |
| C# calls Lua, µs | 0.44 | 0.17 | 4.4 | 3.0 | 0.06 or more | 0.06 or more |
| Garbage of a call of a method | 769 bytes | 0 | 0 | 0 | not measured | not measured |
| Garbage of one round of the games | 173 MB | 6 MB | 0 | 0 | 0, by its nature | 0 |
| KB more for the app, zipped, ARM64, with Unity's default stripping | 1,207 | 1,310 | 119 | 148 on top of that | 481, and 103 for its Lua in C | |
| the same with High | 850 | 1,208 | 104 | | 816, and 103 | |
| The module, zipped, in the app or from your server | | | 107 | 107 | | |

- **In WebGL** the collector of C# runs between frames, so its time is not in the numbers of the two MoonSharps.
- **Unity's incremental collector was off.** New projects have it on. The fork's own page says that Lua takes 1.2 times as long with it.
- **On a phone nobody measured these side by side.** A cheap one took [three to six times as long](research/2026-12-26-what-a-frame-holds.md) for other programs on this engine. The fork has [numbers of its own](https://github.com/emindeniz99/moonsharp/blob/master/docs/choosing.md) for such a phone.
- **"Or more" for xLua:** the bare calls into C that its code makes, without its own bookkeeping. xLua itself was not measured.
- **The sizes** are for an empty game. A real one has some of the classes of .NET already that MoonSharp and xLua bring along. The code that xLua generates for your classes comes on top.

[How it was measured](research/2026-12-26-lua.md).

## What each can and cannot

| | MoonSharp, the original | MoonSharp, the fork | xLua | Here |
|---|---|---|---|---|
| Language | Lua 5.2 with own additions | 5.5, or 5.2 by choice | 5.3, 5.4 or LuaJIT, which is 5.1 | 5.5 |
| iOS | yes, it is C# | yes, it is C# | yes, with its library in C; LuaJIT makes no machine code there | yes, it is C# |
| WebGL | yes | yes | with its Lua in C, not with LuaJIT | yes |
| New scripts without a new app | run the text | run the text, or let it change the functions of a running script | run the text | run the text |
| A script starts anew, without what the old one left | a new `Script` | a new `Script` | a new `LuaEnv` | `instance.Restore(state)`, a state from before |
| New methods of C# without a new app | no | no | yes, `[Hotfix]` | those that [the game marked](repairs.md) |
| Debugger | yes | yes | others make some | no. An error has file, line and calls |
| An editor knows the game's classes | no | yes, LuaCATS | no | yes, by a file for [LuaLS](https://luals.github.io) that the build writes |
| Stops an endless script | when you run it as a coroutine and count | yes, by time or steps | when you write that in C | yes, by steps |
| Limits memory | no | yes | no | yes |
| Scripts of strangers | not for that | `Script.CreateSandboxed()` | not for that | yes |

The rows for the others are from their pages. Of the fork's sandbox we tried 12 hostile scripts, and it stopped each.

## From the original MoonSharp to its fork

The names of the classes stay. A new `Script` runs Lua 5.5 and not 5.2. One line before the first script keeps your scripts in 5.2: `Script.DefaultOptions.LanguageVersion = LuaVersion.Lua52;`. Some results differ even then, such as rounding, the order of a sorted list and random numbers with a seed: [its page for that](https://github.com/emindeniz99/moonsharp/blob/master/docs/upgrading.md) lists them.

## Which word is which

| You know | Here |
|---|---|
| `new Script()`, `new LuaEnv()` | an `Instance` of `lua.wasm` with a `ScriptHost`. Each has memory of its own, and its `Limits` |
| `DoString(text)` | `scripts.Run(text, "shop.lua")` |
| `UserData.RegisterType<Hero>()`, `[LuaCallCSharp]` | `[Guest]` on the class, which is `partial` |
| `script.Globals["game"] = game` | `[Guest("game")]` on the class, and `scripts.Give(game)` before the start |
| `script.Globals["price"] = (Func<string, double>)Price` | a method of that class |
| `script.Call(script.Globals["buy"], "sword")`, `Global.Get` | `scripts.Call("buy", "sword")` |
| `Options.DebugPrint` | `scripts.Printed` |
| a `Table` or `LuaTable` in C# | a struct with `[Guest]`, or a `Dictionary<string, object>` |
| `yield return` of a Unity coroutine in Lua | a method that gives a `Task`: the line in Lua waits, and `scripts.Update()` in each frame lets it go on |
| a delegate or an event of C# in Lua | not there. C# calls a function of the script |
| `[Hotfix]` and `xlua.hotfix(CS.Shop, "Price", f)` | [`[CanRepair]`](repairs.md) and `repair("Shop.Price", f)`. `old(...)` is the code of the app |
| `require` | not there: `Run` the library first |
| `CoreModules.Preset_HardSandbox` | always so: no files, no network, no `debug` |
| `AutoYieldCounter` | `Limits.Fuel`, and `scripts.Remember()` once, so that the next script runs |
| `link.xml`, generated wrappers | none. The compiler writes the code of `[Guest]` while it compiles your game |

## Move your scripts

Most run as they are. These lines at the start give what older ones expect:

```lua
unpack, loadstring = table.unpack, load
math.pow = function(x, y) return x ^ y end
bit32 = {
  band = function(a, b) return a & b end, bor = function(a, b) return a | b end, bxor = function(a, b) return a ~ b end,
  lshift = function(a, n) return a << n end, rshift = function(a, n) return a >> n end,
}
```

| What changes | |
|---|---|
| `10 / 2` is `5.0` in a text, from Lua 5.3 on | `10 // 2` is `5`. MoonSharp and LuaJIT write `5` |
| A `for` cannot change its own variable, from 5.5 on | take a local one |
| `CS.UnityEngine...` of xLua | a class with `[Guest]` that offers what scripts may do |
| MoonSharp's `json`, `string.startsWith`, `\|x\| x + 1` | write them in Lua, or give a function of C# |
| `require`, `io`, `os`, `debug`, `setfenv` | not there. Run several files one after the other: they share their globals |

## Make it fast

[tools/to-csharp](../tools/to-csharp/README.md) turns the busy functions of `lua.wasm` into C#, which Unity compiles with the game.

1. Take `lua.wasm` and `lua.profile` from `plugins/guests/engines`, and ship this very `.wasm`.
2. `to-csharp lua.wasm FastLua.cs -class FastLua -profile lua.profile`. The profile names the functions that games and calls keep busy, about a fifth of all.
3. Call `FastLua.Attach(module)` before you make the instance. [What it brings, and where the file goes](script-host.md#make-scripts-fast).

One thing is different then: a script that goes some hundred calls deep through C, such as `gsub` in `gsub`, ends as an endless loop does and not with an error that it can catch. `scripts.Remember()` is for that too.
