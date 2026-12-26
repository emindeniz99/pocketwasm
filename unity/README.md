# WebAssembly in Unity

Runs `.wasm` modules in a Unity game, in C# only: with Mono and IL2CPP, on phones too. A plugin in C or Rust, a script engine, or rules of the shop can come as a file, also after the game is in the store. A module reaches its
own memory and the functions that you give it, nothing else. For Unity 2022.3 and 6000.0 and later.

It interprets, so it is for events, rules and small work in a frame, not for heavy work in each frame.

## Install

Unpack the zip into the folder `Packages` of your project, so that `Packages/com.emindeniz99.csharp-wasm-core/package.json` is there. In the repository `unity/stage.sh OUT ZIP` makes both.

*Window > Package Manager > In Project > WebAssembly > Samples* has five samples. Import one, add its component to an empty object and press Play:

- **Orbit**: a plugin in C moves a cube in each frame, and calls two functions of the game.
- **Offer**: JavaScript that [JZ](https://github.com/dy/jz) compiled to WebAssembly chooses an offer of the shop. It gets and gives numbers only.
- **Event**: a weekend offer in TypeScript with windows, a clock and saved data. Needs the package Unity UI, which a project from the command line does not have; the Console says so then. Needs *Exceptions* of the settings, so with *Small* the import of its module is an error.
- **JavaScript**: scripts as text, without a build step. QuickJS runs them and comes from an address; the started engine stays on the device.
- **Wasi**: a program that prints, with the WASI of the core or with a plugin of 4 KB in its place, which can come from a server and gives files too. It needs *Services* of the settings.

## Use

1. Put a `.wasm` file below `Assets`. Unity imports it, and an error in it is in the Console at once. The Inspector shows what it exports and imports.
2. Add the component *Scripts > WebAssembly* to an object and give it the file.
3. Write the name of a function in *Start Function* or *Frame Function*. The function of each frame may take the seconds since the last one.

A module that wants functions of the game gets them in C#, in an `Awake`, because the module starts in `Start`:

```csharp
using UnityEngine;
using WasmCore;

public class Game : MonoBehaviour
{
	void Awake()
	{
		var plugin = GetComponent<WasmBehaviour>();
		plugin.Imports.Add("game", "say", "ii:", c => { Debug.Log(c.Text(0)); return 0; });
		plugin.Started += p => Debug.Log(p.Call("add", 2, 3));
	}
}
```

`"ii:"` says two whole numbers and no result. The letters are `i` and `l` for 32 and 64 bits, `f` for float and `d` for double. A call takes and gives `long`; `Bits.Of` and `Bits.Float` or `Bits.Double` turn floating point into it and
back. `WasmBehaviour.Create(gameObject, file)` does it without the Inspector, and `new Instance(new Module(file.Bytes), imports)` without the component.

### One class for plugins and scripts

With the tick *One class for all guests* you write no letters for types. Mark a class with `[Guest("game")]`, and its public members are there for plugins in Rust, C, C++ and Go, and for scripts in JavaScript and Lua:

```csharp
[Guest("game")]
public sealed partial class Game
{
	public int Gold { get; private set; } = 100;
	public void Log(string text) { Debug.Log(text); }
}

// in Awake, before the module starts
new Game().AddTo(plugin.Imports);
```

*Tools > WebAssembly > Write Files For Guests* writes `game.wit`, `game.d.ts` and `game.d.lua` for who makes them. `docs/guests.md` of the repository has the types, the limits, and how to run scripts.

### From a file or a server

| Source | Place |
|---|---|
| Asset | none: the `.wasm` file of the project |
| File | a path on the device; without a root it is below `Application.persistentDataPath`. The folder StreamingAssets of an Android game is no folder of files: use an asset |
| Url | an address. *Modules from a server* of the settings has to be on, as it is in a new project |

**A module of a server stays on the device** under the name in *Signed Name*, also without a key. The next start does not ask the server and works without a network. Raise *Lowest Version* to get a newer module. The validator checks a file when
it comes and not at each start. When the device has no room, the module runs, and the Console says that it was not kept.

A download ends in an error after *Timeout Seconds*, 60 at first, or above *Most Megabytes*, 16 at first.

**Sign what comes from outside.** `node Tools~/sign.mjs new-key KEY.pem` makes a key and prints its public half for *Public Key*. `node Tools~/sign.mjs KEY.pem NAME VERSION in.wasm out.wasm` signs a module for a name and a version. With a public
key the component takes only modules that this key signed for *Signed Name*, of *Lowest Version* or a newer one. Needs the tick *Signed modules*; without it a public key is an error, and nothing runs. If you trust your server and use HTTPS, you do not need it.

### Events for a live game

The sample Event shows how a team can give players a new event without a new game. `offer.ts.txt` is the script; `game.d.ts.txt` lists the functions of the game that it may call, and `EventGame.cs` has them. `EventSample.cs` loads the
module from the *Address*, a plain web address, or without one from the project. It keeps the time that the server says in its answer, because a player can change the clock of the device. `EventWindows.cs` makes the windows
in code and loads pictures from their address.

`tools/scripts/build.mjs` in the repository turns a script into a module and says what is wrong with it; `check.mjs` beside it plays a list of tests before players get it. The classes `Script` and `JzScript` of the sample carry texts,
lists and objects between C# and the script. The sample trusts the device with coins and items. A real game asks its server.

### Limits

| Field | What it limits |
|---|---|
| Million Steps | the start, and each `Call` |
| Million Steps Per Frame | the function of each frame |
| Megabytes | the memory of the module, with what the engine keeps of it |
| Lines Per Frame | what the module may print into the Console in a frame; one more line says how many were left out |

A step is about one instruction. On a server's processor a million steps took 2 ms as IL2CPP code. `WasmBehaviour.Update` of the sample Orbit took 0.006 ms on an iPad and 0.035 ms on a Moto. The core counts steps and not time, so the same call ends at the same place on each device. A
module that reaches a limit ends in an error, and the game goes on.

### When something is wrong

The Console says the name of the module, what the component wanted to do and why it could not: `WebAssembly: shop: could not call update, which is not called any more: Trap: unreachable`. After an error in the function of a frame
that function is not called any more; `Error` of the component has the text. `Call` gives the `WasmTrap` to you.

Under the error stand the functions of the module that ran, the last one first, such as `at buy (shop:wasm-function[12]:0x1a2)`. The number at the end is the place in the file; `node tools/where.mjs shop.wasm 0x1a2` of the repository gives the line of the source, when your compiler wrote a source map.
`trap.Report()` is the same as a short text that a finished game can send home. It has nothing of what the player did, but the message of an exception of your own C# is in it.

## What is in the game

A new project has each finished part of WebAssembly. *Project Settings > WebAssembly* begins with one choice, says what each costs with the stripping level of your project, and how much Small saves:

- **Full**: everything.
- **Small**: the core with the validator. Without SIMD, exceptions, tail calls, typed references, objects, other memories, memory in pieces, WASI, saved states, pausing, joining, the calls of a trap and modules from a server.
- **Custom**: a tick for each part, with its KB, what it is for, and what happens without it.

**One class for all guests** and **Component Model** have ticks of their own and are in neither: a game needs them only when its code uses them. **Signed modules** too, because it is no part of WebAssembly and no expert has checked its code.

**Modules from a server can cost much more than the page says for them.** They use `UnityWebRequest`. If nothing else in the game does, a phone downloads some 620 KB more, about 400 of them Unity's own C++. The tick is on all the same: a game
with advertising, scores or saved games on a server pays for `UnityWebRequest` already, and a component whose source *Url* did not work in a new project would be a riddle. If your modules are all assets, take it away.

A module that needs a part that is off gets an error with the symbol of that part, when its file is imported. A finished game says only what failed, so look in the editor. **Apply** writes all changes at once, as scripting define symbols
for all platforms, and Unity compiles once. A build script can set them too: `WASM_NO_VALIDATOR`, `WASM_NO_SIMD` with `WASM_NO_RELAXED_SIMD`, `WASM_NO_EXCEPTIONS`, `WASM_NO_TAIL_CALLS`, `WASM_NO_GC`, `WASM_NO_FUNCTION_REFERENCES` with `WASM_NO_GC`, `WASM_NO_MEMORIES`, `WASM_NO_PIECES`, `WASM_NO_SERVICES`, `WASM_NO_LOADER`, `WASM_NO_WASI`, `WASM_NO_SNAPSHOTS`, `WASM_NO_PAUSE`, `WASM_NO_JOIN`, `WASM_NO_TRACES`, `WASM_NO_URL`, `WASM_SIGNATURES` for signed modules, `WASM_GUESTS` for classes with `[Guest]`, with `WASM_NO_GUEST_PLUGINS` or `WASM_NO_GUEST_SCRIPTS` when only one kind of guest uses them, and `WASM_COMPONENTS` for components.

A module that comes with the game can run as C# of its own, for scripts five to six times as fast: `tools/to-csharp` of the repository writes that file. It needs the symbol `WASM_COMPILED`, which has no tick on the page, and a folder with an Assembly Definition Reference to `WasmCore`.

The importer checks each asset with the validator, and the game does not check it again. If all your modules are assets, take the tick away for the release and leave it while you work: without it the importer does not check either.

All stripping levels work, Minimal to High, and no `link.xml` is needed: nothing here is found by its name at run time but the messages of Unity.

## Saved starts

A script engine with a library of the game has much to do before the first script. Add the component *Scripts > WebAssembly Saved Start* beside the first one: the first start does it and saves the state on the device, and the next ones go on
from there. On a server's processor QuickJS with a library of 52 KB was ready after 5 ms instead of 173. On a phone, a Moto, QuickJS without a library took 9 ms from a saved state and 47 without.

```csharp
var saved = gameObject.AddComponent<WasmSavedStart>();
saved.Version = 3;
saved.First = instance => { scripts.First(instance); scripts.Run(library); };
```

*Functions* of the component calls functions of the module without any C#. Raise *Version* when the library or the functions of the game change. A new module needs no new version, and a damaged file is written again.

- What belongs to every start goes into `Started`. The state has the seed of random numbers too, so a script engine draws the same ones at each start: the sample JavaScript gives it `Random.value` of Unity.
- The file is in `Application.temporaryCachePath`: the device may delete it, and then the next start is a first one.
- A player who changes the file changes what the scripts do, as with every file on a device. Let a server decide what is worth money, and keep secrets out of the engine.

## Saved states, and pausing

`b.Instance.Save()` gives the state of a module as bytes. To go on from one, set `Make` before the component starts:

```csharp
b.Make = (module, imports, store) => Instance.Continue(state, module, imports, store);
```

A call of *Frame Function* that needs more than *Million Steps Per Frame* goes on in the next frame, and the function is called again after its end, with the seconds since the last call. The game draws and plays meanwhile. `Call` of the
component still ends in an error at its limit. For a call of your own that takes several frames, ask the engine:

```csharp
Execution call = b.Instance.Begin("solve", 42);
while (!call.RunFor(2)) yield return null; // two milliseconds in each frame
Debug.Log(call.Result);
```

Of two calls that are paused at the same time, the one that began first waits until the other one is done. So a *Frame Function* that was in the middle of its work stands still until `solve` has its result.

A C# function may give its result later, such as after a download. It says so with `Pending later = c.Wait();`, and `later.Done(result)` lets the module go on in the next frame. The module sees a plain call.

## What was tried

`unity/check.sh` compiles the package with the compilers of Unity 2022.3 and 6000.0, with and without the ticks, and plays the component, the importer, the page and the samples on a stand-in for Unity. `unity/il2cpp.sh` does it with Unity's
own linker and il2cpp at all four stripping levels. The samples Orbit, Offer and Event of a first version ran in the editors 2022.3 and 6000.3, on an iPad, on an Android phone and as WebGL. **What came after that was not tried there**: the sample
JavaScript, saved starts, the plugin for WASI and the repairs of Orbit and Event. [MAC.md](MAC.md) has the steps.
