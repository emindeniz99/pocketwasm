# You have MoonSharp or xLua: what do you win here, and what do you lose?

Lua 5.5 runs on this engine as a module of 107 KB, with [your classes in it](guests.md#give-it-to-scripts). [MoonSharp](https://www.moonsharp.org) is a Lua in C#, [xLua](https://github.com/Tencent/xLua) brings the Lua in C to Unity.

**Where the others win:**

- **Speed.** Lua in C, which xLua has, is some 30 times as fast as Lua interpreted here. MoonSharp is as fast as Lua here on phones and PCs, and three times as fast in WebGL.
- **Calls into C#.** They take 2 µs here, 0.4 to 1.8 in MoonSharp, and far below that in xLua.
- **Reach.** Both use classes that you did not prepare, with delegates and events. Here a script sees the classes that you mark with `[Guest]`.
- **Tools.** MoonSharp has a debugger for Visual Studio Code. xLua can replace methods of C# in a finished game.

**What you win:**

- **Strangers can write the scripts.** An endless loop ends at `Fuel`, a script that wants all memory at `Bytes`, and the next one runs.
- **No garbage** in C#, neither from calls with numbers nor from what scripts compute.
- **Lua as C#,** if you turn the module into C# when you build the game: then it is eight times as fast as MoonSharp, and three times in WebGL. Scripts stay text from your server.
- **It is Lua itself,** in the version of today, and the same door takes [JavaScript, Python](scripts.md) and plugins in Rust or Go.

**So:** you write your own scripts, and MoonSharp or xLua does what you need? Keep it. Change when others write scripts, when garbage hurts, or when MoonSharp is too slow and you do not want a library in C for each platform.

## The numbers

Nine small games, the same file `games.lua` in each engine, with the same results, as IL2CPP code with `-O3` on one core of the same cloud machine, the best of three runs. WebGL is a build for a browser, in Chromium on that machine.

| | MoonSharp 3.0 | Lua 5.5 here | Lua 5.5 here, as C# | the Lua 5.3 in C of xLua | its LuaJIT |
|---|---:|---:|---:|---:|---:|
| The games, geometric mean, ms | 34 | 32 | **4.3** | 1.0 | 0.1; as on an iPhone, 0.4 |
| the same in WebGL | 23 | 81 | **8.1** | not measured | does not run there |
| Start, ms | 11 | 4 to read, 2 to start | 4 and 1 | 1 | 0.3 |
| Start in WebGL, ms | 30 | 16 and 6 | 17 and 12 | not measured | |
| Lua calls C# with two numbers, µs | 0.37 by hand, 1.8 for a class | 2.2 | 1.3 | 0.02 or more | 0.02 or more |
| the same with a text, µs | 0.36 by hand, 1.1 for a class | 2.7 | 1.5 | 0.22 or more | 0.27 or more |
| C# calls Lua, µs | 0.44 | 4.4 | 3.0 | 0.06 or more | 0.06 or more |
| Garbage of a call into C# | 409 bytes, 769 for a class | 0 | 0 | not measured | not measured |
| Garbage of one round of the games | 19 MB | 0 | 0 | 0, by its nature | 0 |
| KB more for the app, zipped, ARM64 | 850 to 1,207 | 104 to 119 | 148 on top of that | 481 to 816, and 103 for its Lua in C | |
| The module, zipped, in the app or from your server | | 107 | 107 | | |

- **In WebGL** the collector of C# runs between frames, so its time is not in MoonSharp's 23 ms. Its garbage is 19 MB for each round there too.
- **On a phone nobody measured these.** A cheap one took [three to six times as long](research/2026-12-26-what-a-frame-holds.md) for other programs on this engine. That does not say how the others do there.
- **"Or more" for xLua:** the bare calls into C that its code makes, without its own bookkeeping. xLua itself was not measured.
- **The sizes** are for an empty game. A real one has some of the classes of .NET already that MoonSharp and xLua bring along. The code that xLua generates for your classes comes on top.

[How it was measured](research/2026-12-26-lua.md).

## What each can and cannot

| | MoonSharp | xLua | Here |
|---|---|---|---|
| Language | Lua 5.2 with own additions | 5.3, 5.4 or LuaJIT, which is 5.1 | 5.5 |
| iOS | yes, it is C# | yes, with its library in C; LuaJIT makes no machine code there | yes, it is C# |
| WebGL | yes | with its Lua in C, not with LuaJIT | yes |
| New scripts without a new app | run the text | run the text | run the text |
| A script starts anew, without what the old one left | a new `Script` | a new `LuaEnv` | `instance.Restore(state)`, a state from before |
| New methods of C# without a new app | no | yes, `[Hotfix]` | no |
| Debugger | yes | others make some | no. An error has file, line and calls |
| An editor knows the game's classes | no | no | yes, by a file for [LuaLS](https://luals.github.io) that the build writes |
| Stops an endless script | when you run it as a coroutine and count | when you write that in C | yes |
| Limits memory | no | no | yes |

## Which word is which

| You know | Here |
|---|---|
| `new Script()`, `new LuaEnv()` | an `Instance` of `lua.wasm` with a `ScriptHost`. Each has memory of its own, and its `Limits` |
| `DoString(text)` | `scripts.Run(text, "shop.lua")` |
| `UserData.RegisterType<Hero>()`, `[LuaCallCSharp]` | `[Guest]` on the class, which is `partial` |
| `script.Globals["game"] = game` | `[Guest("game")]` on the class, and `scripts.Give(game)` before the start |
| `script.Call(script.Globals["buy"], "sword")`, `Global.Get` | `scripts.Call("buy", "sword")` |
| `Options.DebugPrint` | `scripts.Printed` |
| a `Table` or `LuaTable` in C# | a struct with `[Guest]`, or a `Dictionary<string, object>` |
| `yield return` of a Unity coroutine in Lua | a method that gives a `Task`: the line in Lua waits, and `scripts.Update()` in each frame lets it go on |
| a delegate or an event of C# in Lua | not there. C# calls a function of the script |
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

1. Build `lua.wasm` with `plugins/guests/build.sh lua`, and ship this very file.
2. Play once with `WASM_PROFILE` and keep `instance.Profile()`. Then `to-csharp lua.wasm Lua.cs -class FastLua -profile FILE -share 99`: 111 functions of 690.
3. Call `FastLua.Attach(module)` before you make the instance.

One thing is different then: a script that goes some hundred calls deep through C, such as `gsub` in `gsub`, ends as an endless loop does and not with an error that it can catch. `scripts.Remember()` is for that too.
