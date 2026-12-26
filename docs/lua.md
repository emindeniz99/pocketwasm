# Lua: this engine, MoonSharp or xLua?

You know Lua in Unity from [MoonSharp](https://www.moonsharp.org) or [xLua](https://github.com/Tencent/xLua). Lua 5.5 runs here as a module of 107 KB, with [your classes in it](guests.md#give-it-to-scripts). This page says when to take which.

## Pick one

- **Lua in C, such as xLua:** your team writes much of the game in Lua, or scripts have much to do in each frame. It is 30 times as fast as the two others. You trust the scripts, and you ship a library in C for each platform.
- **MoonSharp:** scripts call C# all the time and compute little, or your team wants its debugger for Visual Studio Code. All of it is C#, and it uses any C# class without preparation. You trust the scripts, and garbage is no trouble.
- **This engine:** players or others write the scripts, or scripts and other plugins come from a server. A script cannot run for ever, cannot take all memory, and leaves no garbage. It is Lua itself, not a new one that is like it.
- **This engine, with Lua as C#:** the same, eight times as fast as MoonSharp, for 148 KB more in the app.

**You have MoonSharp, and it does what you need? Keep it.** Interpreted, Lua here is not faster.

## The numbers

Nine small games, the same file `games.lua` in each engine, with the same results. IL2CPP code for x64 with `-O3` on one core of a cloud machine, the best of three runs.

| | MoonSharp 3.0 | Lua 5.5 here | Lua 5.5 here, as C# | xLua's Lua 5.3 in C | its LuaJIT |
|---|---:|---:|---:|---:|---:|
| The games, geometric mean, ms | 34 | 32 | **4.3** | 1.0 | 0.1, on an iPhone 0.4 |
| Start, ms | 11 | 4 and 2 | 4 and 1 | 1 | 0.3 |
| Lua calls C# with two numbers, µs | 0.37 by hand, 1.8 for a class | 2.2 | 1.3 | 0.02 or more | 0.02 or more |
| the same with a text, µs | 0.36, 1.1 for a class | 2.7 | 1.5 | 0.22 or more | 0.27 or more |
| C# calls Lua, µs | 0.44 | 4.4 | 3.0 | 0.06 or more | 0.06 or more |
| Garbage of such a call to C#, bytes | 409, 769 for a class | 0 | 0 | not measured | not measured |
| KB for the app, zipped, ARM64 | 850 to 1,207 | 104 to 119, and the module 107 | 148 more | 481 to 816, its Lua in C 103 of it more | |

- **"Or more" for xLua:** these are the calls into C that its code makes, without its own bookkeeping. xLua itself was not measured.
- **The sizes** are for an empty game. A real one has some of the classes of .NET already that MoonSharp and xLua bring with them. xLua's code for your classes comes on top. The module here can come from your server.
- **MoonSharp makes garbage while it computes**, some 20 MB in one round of these games. Lua here keeps its objects in its own memory, and Unity's collector sees none of them.
- No phone measured this. A cheap one took [three to six times as long](research/2026-12-26-what-a-frame-holds.md) for other programs.

[How it was measured](research/2026-12-26-lua.md).

## What each can and cannot

| | MoonSharp | xLua | Here |
|---|---|---|---|
| Language | Lua 5.2 with own additions | 5.3, 5.4 or LuaJIT (5.1) | 5.5 |
| Runs on | all of Unity, it is C# | platforms with its library in C: it brings Windows, macOS, Linux, Android, iOS, WebGL | all of Unity, it is C# |
| Stops an endless script | when you run it as a coroutine and count | with a hook that you write in C | yes, at `Fuel` |
| Limits memory | no | no | yes, at `Bytes` |
| Saves a script in the middle of its work | no | no | yes |
| Uses your C# | any registered class, by reflection | any class, with generated code or by reflection | classes with `[Guest]`, by generated code |
| Delegates and events of C# in Lua | yes | yes | no. A function that asks, or a call from C# |
| Changes C# methods of a finished game | no | yes, hotfix | no |
| Debugger | yes | others make some | no |
| Other languages | no | no | JavaScript, Python, Rust, C, Go |

## Move your scripts

Most scripts run as they are. These lines at the start give what older ones expect:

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
| `CS.UnityEngine...` of xLua, `UserData` of MoonSharp | a class with `[Guest]` that offers what scripts may do |
| MoonSharp's `json`, `string.startsWith`, `\|x\| x + 1` | write them in Lua, or give a function of C# |
| `require`, `io`, `os`, `debug`, `setfenv` | not there. Run several files one after the other: they share their globals |

## Make it fast

[tools/to-csharp](../tools/to-csharp/README.md) turns the busy functions of `lua.wasm` into C#, which Unity compiles with the game. Scripts stay text, so new ones still come from a server, and an app store sees no code that changes.

1. Build `lua.wasm` with `plugins/guests/build.sh lua`, and ship this very file.
2. Play once with `WASM_PROFILE` and keep `instance.Profile()`. Then `to-csharp lua.wasm Lua.cs -class FastLua -profile FILE -share 99`: 111 functions of 690.
3. Call `FastLua.Attach(module)` before you make the instance.

All tests of the bridge for scripts pass that way. One thing is different: a script that goes some hundred calls deep through C, such as `gsub` in `gsub`, ends as an endless loop does and not with an error that it can catch. So call `scripts.Remember()` once, as [the page for scripts](guests.md#give-it-to-scripts) says.
