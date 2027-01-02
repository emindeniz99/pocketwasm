# All settings

| | |
|---|---|
| [Limits](#limits) | how much time and memory a module may take: the component in the Inspector |
| [What is in the game](#what-is-in-the-game) | which parts of the engine your app has: *Project Settings > WebAssembly* |
| [What a server can bring later](#what-a-server-can-bring-later) | what your app has to have on the day it goes to the store, part by part |
| [The smallest app](#the-smallest-app) | what you can take away, and what you give up |
| [Other ticks](#other-ticks) | threads, signatures, names for a build script |
| [WebGL](#webgl) | what a browser changes |

## Limits

| Field | At first | What it limits |
|---|---:|---|
| Million Steps | 20 | each `Call`, and all that your C# calls in the module itself. Also one call of the frame function, in all its frames together |
| Million Steps For Long Work | 500 | the start, what your C# does in `Started`, such as to read scripts, and each call with `Begin`, in all its frames together |
| Milliseconds Per Frame | 2 | what the frame function may take of a frame, and all calls with `Begin` together as much again. A call that needs more goes on in the next frame. 0: each call runs to its end in one frame, and the game waits for it |
| Start Milliseconds Per Frame | 0 | what the start takes of a frame, and another thread reads the file. 0: all in one frame. `Started` comes when all is done. *Million Steps For Long Work* counts for all frames together |
| Memory Megabytes | 64 | the memory of the module, with what the engine keeps of it |
| Folder Megabytes | 64 | what the module may keep in [a folder of its own](#files-of-a-program). 0: it has none |
| Depth, Registers | 8,192 and 131,072 | how deep functions may call each other, and how many values all that run may have together. Behind them stands the error `call stack exhausted`. More costs nothing until a module goes that deep, and counts as memory then |
| Lines Per Frame | 100 | what the module may print into the Console in a frame; one more line says how many were left out |
| Joins | on | whether the module may [make WebAssembly while it runs](../docs/use.md#a-plugin-that-writes-code). What it makes has the same limits. Set it before the first start |

**An endless loop holds the game until its steps are over,** if it is in a `Call`: 20 million are 0.15 to 0.3 seconds on a cheap phone. At the start 500 million are 4 to 7 seconds there. [What calls need, and how it was counted](../docs/research/2027-01-01-how-many-steps-a-call-needs.md). For a small plugin set both much lower, as [your first plugin](first-plugin.md) does with the first.

**No limit:** -1, in C# `WasmBehaviour.NoLimit`. Then nothing ends a loop that has no end: the game stands still until somebody closes it, and so does the editor. 0 is an error at once.

**The error says "out of fuel".** Look for the endless loop first; the lines below it name the functions. If there is none, raise the field. A scene that was saved when *Million Steps* was 500 for everything keeps the 500: write 20 there.

 A step is about one instruction. On a server's processor a million steps took 2 ms as IL2CPP code. `WasmBehaviour.Update` of the sample Orbit took 0.006 ms on an iPad and 0.035 ms on a Moto. The core counts steps and not time, so the same call ends at the same place on each device. A
module that reaches a limit ends in an error, and the game goes on.

## What is in the game

**Two words:** each part has a *tick* on the page *Project Settings > WebAssembly*, and a *define*, which is its name in code and in errors, such as `WASM_NO_SIMD`. The tick sets the define or takes it away. A define with `NO` in it means that the part is not there.

A new project gets *Tiny*. A project that has any define of the package keeps what it has. *Project Settings > WebAssembly* begins with one choice, says what each costs with the stripping level of your project, and how much Tiny saves:

- **Tiny**: all that you would miss only after the release. [What a server can bring to it later](#what-a-server-can-bring-later).
- **Full**: each finished part of WebAssembly 3.0. Take it when you drag a `.wasm` file into Assets that needs one, and do not want to translate it first. The importer says so and names the part.
- **Custom**: a tick for each part, with its KB, what it is for, and what happens without it.

[What *Tiny* and *Full* add to a game](Size/README.md).

## What a server can bring later

**No download brings a part of the engine that your app does not have.** So *Tiny* follows one rule: a part whose absence nobody sees before the release is in it, but for *Sockets*, which is too large. A part that your own C# needs may be missing, because without it that C# does not compile.

With *Tiny* all of this can come as files, when the app is in the store already. `test/Later` of the repository builds a game first and then gives it 51 such files:

| You want later | What you do before you publish it |
|---|---|
| a plugin in any language of [our list](../docs/languages.md#what-each-needs-in-your-app) | often nothing, as for Rust, Zig and Go. [`lower.mjs -for`](../tools/lower/README.md) says so, or translates it. Java, Dart and MoonBit go through [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) before |
| a program built for threads | [`lower.mjs -memory`](../tools/lower/README.md#programs-for-threads) |
| [scripts as text](../docs/scripts.md) in TypeScript, JavaScript, Lua or Python | the engine is a module too, QuickJS with 300 KB zipped, and runs as it is. Your app needs the tick *One class for all guests*, and the class that scripts use. It can come [started already](../tools/started/README.md) |
| **events of [the panel](../tools/scripts/docs/idea-to-phone.md)**, and all that `tools/scripts` makes with JZ | nothing: the tools do it |
| programs that print, read the clock or keep files (WASI 0.1) | [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) puts WASI into the program. Or send [`wasi.wasm`](../plugins/wasi/README.md) with it, 4 KB |
| programs of WASI 0.2 and 0.3 without links between files, components, also with async | [the converter](../plugins/components/join/README.md) makes a module of them, on your computer or on the phone |
| modules of others with SIMD, exceptions, several memories or addresses of 64 bits | [`lower.mjs`](../tools/lower/README.md) translates them |
| plugins that ask a server by themselves, over `wasi:http` | the converter. At first it may ask [any server](#plugins-that-ask-a-server) |
| a language that [translates its programs on the phone](../docs/use.md#a-plugin-that-writes-code) | nothing: the component gives it the functions |
| plugins with [a connection of their own](../docs/sockets.md), over TCP or UDP | take the tick *Sockets*, which is off at first. Then the converter |

A module that needs a part that is not there ends in an error with the name of the part. Nothing else breaks.

### What your game needs for it

Nothing but the component *WebAssembly*, or [the kit for a live game](../docs/live-game.md), which makes it. It gives each module what a program wants of any game:

- **The Console, the time, random bytes, and stacks for its tasks.**
- **A folder that stays,** for a plugin that opens files. [How much, its name, and when it is written](#files-of-a-program).
- **A sleep.** The plugin waits and the game goes on, in a call of `Begin`, in the function of each frame, and at the start when *Start Milliseconds Per Frame* is above 0. In any other call a sleep ends at once.
- **Requests and connections,** to the servers below.

A program with a `main` may wait when your C# begins it:

```csharp Assets/Ready.cs
using UnityEngine;
using PocketWasm;

public class Ready : MonoBehaviour
{
	public WasmBehaviour Plugin;    // with an empty Start Function

	void Awake()
	{
		// A newer plugin may know functions that this game does not have. It starts all the same, and ends in an error when it calls one.
		Plugin.Imports.MissingFunctionsTrap = true;
		// Begin and not Call: only a call over many frames can wait. At its end its files are closed.
		Plugin.Started += b => b.Begin("_start", (call, error) => Services.End(b.Instance.Store));
	}
}
```

The functions of your own game belong here too. A plugin can do later only what they allow, so give it more than the first one needs: read what it may know, change what it may change, and one function that takes a name and some bytes for all that you did not think of.

### Plugins that ask a server

A module can ask servers over `wasi:http`, in ordinary Rust, C or JavaScript. *Servers* of the component says which:

| A line in *Servers* | What the module may ask |
|---|---|
| `*`, at first | any server, over https and with any port |
| `http://*` | any without TLS. Unity has to allow it too: *Allow downloads over HTTP* in the Player Settings |
| `api.example.com`, `api.example.com:8443`, `http://localhost:8080` | this one |
| no line | none |

With the tick *Sockets* the same list holds for [connections of a plugin's own](../docs/sockets.md#to-whom). `*` is everybody then, and a line without a port any port of that server.

**Does a module come from strangers? Write a list.** For plugins of your own team leave it as it is: then a later plugin can ask a server that nobody knew on the day of the release. [The kit for a live game](../docs/live-game.md#publish) can also send the list.

**An empty list that a scene or a prefab saved stays empty,** and the module in it asks nobody: write `*` there. A line that is no server allows nothing, and the Console of the editor names it, and where the list stands when a request is stopped. How long a request may take and how much may wait in memory is in `HttpRules` of the component. How many, and how large, has [no limit at first](../docs/components.md#no-limits-at-first). A plugin can also read [an answer that stays open](../docs/components.md#an-answer-that-stays-open), such as a live table.

This is Unity's own network code, like the source *Url*. So the page *Project Settings > WebAssembly* asks one question for both, whether you take *Full* or *Tiny*: **does your game ask a server for anything?** If not, take the tick *Modules from a server* away. Then the app is 550 to 620 KB smaller, and *Tiny* adds 151 KB and not 181. A plugin that asks a server then hears that it is denied.

### What nobody can put right later

An app stays on phones for years, and many people never update it. A server can replace each plugin. It cannot replace this, so decide it before the release:

- **The name of your server,** in *Url*, and those in *Servers* when you wrote a list. Take a domain that you will still have in ten years, and one of your own rather than that of a service that you rent.
- **The public key,** when you sign modules. If you lose the private half, that app takes no new module, ever. If somebody steals it, that app believes them. Keep the key in two places, offline.
- **What your own C# lets a plugin do.** A plugin can use each function of the game in new ways, and cannot reach what no function gives. Give it more than the first plugin needs, and give each a result, so that `imports.AddUnknown("game")` can answer for those that come later: [the rules for functions that stay](../docs/doors.md).
- **The limits,** if they are numbers in your app. [The kit for a live game](../docs/live-game.md#publish) takes all of them from its plan. Without the kit read them from a file of your server.
- **The switch.** A game needs a way to do without a plugin, and to be told so from your server, before the first bad one.
- **Speed.** A script engine from a server is interpreted, always. What it makes of a script need not be: a language that [translates its programs on the phone](../docs/use.md#a-plugin-that-writes-code) can come later, and its programs run some 40 times as fast as in an interpreter inside of this one.
- **A fault in the engine.** A plugin can go around it, and only a new app repairs it.
- **The parts below with "yes" in the last column,** and all ticks with "no" under *Tiny* whose C# you did not write: C# for values of any type, Extism, side modules.

What can be put right: every plugin and script, the engine of the scripts, WASI, the file system with what players saved in it, the converter, and each file that a tool here makes.

Your server can also know which app asks: `Module.Parts` says [what it has](../docs/doors.md#what-the-app-says-of-itself), and `lower.mjs -for` makes the file for it.

### Every part, with one question

*Who notices that it is missing, and when?* KB with the stripping level Minimal, zipped, about ([all numbers](../docs/sizes.md)).

| Part | KB | *Tiny* | Without it |
|---|---:|---|---|
| Validator, Memory in pieces, Faster on phones | 13 | yes | a wrong module is found late, a module takes more memory, phones are slower |
| Pausing, Stacks, Services, Kept modules, Unity components | 50 | yes | a plugin cannot wait, have tasks, print or read the clock, and is asked for at each start |
| **Files for programs** | 8 to 10 | yes | no program can keep a file, ever |
| **Translated modules** | 4 to 7 | yes | no plugin in [a language with objects](../docs/languages.md#what-each-needs-in-your-app), such as Kotlin, and no program for threads that waits, ever |
| **Calls of a trap** | 5 | yes | an error of a player's phone does not say where it was |
| **Joining** | 7 to 8 | yes | no plugin can make WebAssembly while it runs, ever: a language that comes later walks through its programs and cannot translate them |
| SIMD, Relaxed SIMD, Exceptions, Tail calls, Objects with Typed references, Other memories | 43 | no | `lower.mjs` takes them out of a module before you publish it. It runs 1.1 to 1.4 times as long |
| WASI | 4 | no | `alone.mjs` or `wasi.wasm` brings it |
| Component Model | 100 | no | the converter makes modules of components |
| Programs for threads | 2 | no | `lower.mjs -memory` makes them ordinary modules. One that is not translated does not run |
| Saved states, Saved starts | 6 | no | your C# does not compile. A started engine can come from a server without them |
| One class for all guests, with `ScriptHost` | 56 | no | your C# does not compile. Plugins and scripts of any later day need it when your game talks to them that way |
| Modules as C# | 8 | no | your C# does not compile. It is for a module that you have when you build the game |
| Signed modules, The browser's engine | 6, 0.8 | no | your C# does not compile, or the component says that the key has no use |
| **Sockets** | 108 | no, and it is the one exception: it is more than half of all of *Tiny* | no plugin can open [a connection of its own](../docs/sockets.md), ever |
| **Modules from a server, Requests of modules** | 5 and 24, and 550 to 620 for Unity's network if nothing else uses it | yes, and the page asks | no source *Url*, and no plugin can ask a server, ever |

And the C# that one copies from the repository. Each needs C# of yours that names it, so you see before the release whether it is there:

| File | KB | Do you need it before the release? |
|---|---:|---|
| `Dart.cs`, `TeaVm.cs`, `MoonBit.cs` | 32, 13, 0.7 | no: `alone.mjs` puts the same into the plugin. With them a plugin is smaller and faster |
| `AssemblyScript.cs` | 10 | no: build the plugin with [wasi-shim](https://github.com/AssemblyScript/wasi-shim) |
| `Emscripten.cs` | 7 | only for `setjmp` and exceptions that were built without `-fwasm-exceptions` |
| `SideModules.cs` | 8 | **yes**, if a program should take in libraries that were built with `-shared` |
| `Extism.cs` | 8 | **yes**, if you want plugins for [Extism](../plugins/extism/README.md) |
| `ConvertedComponent.cs` | 20 | **yes**, if components should give and take values of any type. Programs, and functions with numbers and texts, run without |
| `Script.cs`, `JzScript.cs`, `Utf8.cs` and the host for events | [see there](../tools/scripts/README.md) | **yes**, for events of the panel |
| `RealFolder.cs` | 22 | no: *Files for programs* gives any program files |

## The smallest app

*Tiny* adds 181 KB. Without all that it has for later it adds 114. Choose *Custom* and take away what you will never want.

[The table above](#every-part-with-one-question) has a "yes" for each part of *Tiny*, its KB, and what nobody can do without it, for as long as people have this app. These weigh most:

- *Modules from a server*, with *Requests of modules*
- *Files for programs*. A module can still give its state to your C#
- *Services*, 7 KB, with which programs, script engines and *Files for programs* go too
- *Stacks*, 7 KB: async functions of components, WASI 0.3, plugins with tasks
- *Translated modules*, *Joining* and *Calls of a trap*

A game that makes its modules in C# can take *Unity components* away too, 21 KB. Set *Player > Managed Stripping Level* to High, and try the whole game then: it takes code out of your other packages too. Nothing here needs a `link.xml`.

## Files of a program

**The app needs the tick *Files for programs*,** which *Full* and *Tiny* have. No server brings it later. Events of the panel and scripts save without it.

### In the component

A module that opens files has a folder of its own, with its ordinary `open`, `fs::write` or `os.WriteFile`. You write no C# for it. What it needs is the file system, `files.wasm`, in one of two places:

- **In the plugin's own file.** `publish.mjs` of [the kit](../docs/live-game.md) puts it there, 10 KB zipped. So an app without `files.wasm` runs it too.
- **On the field *Files*,** for a module of your project: `files.wasm` of the package, folder `Files`. Then it is in the app, once for all plugins.

With neither the module hears `No such file or directory`, and nothing is written.

**A program for WASI** goes through [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) before, also when the app has the tick *WASI*: that part has no files. A component goes through [the converter](../plugins/components/join/README.md).

| Question | Answer |
|---|---|
| Whose folder is it? | *Folder Name*. Empty: *Signed Name*, which is the name of the plugin with the kit, or the name of the file up to its first point. So `shop.5.wasm` and `shop.6.wasm` have one folder, and `race.1.wasm` another |
| Where is it? | in `Application.persistentDataPath`, as three files: `files-shop.0`, `.1` and `.2`. What the module calls `/a/b.txt` is in them, and no name of it reaches the phone |
| How much? | *Folder Megabytes*, 64. The plan of the kit can say another number. More is an error for the module, "no space left" |
| When is it on the disk? | when the module closes the file or calls `fsync`, when the app goes to the background, and when the component ends. **When the phone kills the app in the front, or it crashes, what was written since then and not closed is gone.** A file is never half written by that: [what holds when a phone dies](../plugins/files/README.md#on-the-disk) |
| The disk is full? | the module gets an error, the file of before stays, and the Console says why |
| Two components with the same module? | the first one has the folder. The other one gets an error for each file, and the Console says it. Give it a *Folder Name* of its own |
| You go back to an older version? | it finds the files that the newer one wrote. Let a plugin write a new form under a new name, and leave the old file |
| The player deletes the data of the app | then all of it is gone, as at a first start |
| How do you delete it? | `plugin.DeleteFiles()` while it runs: it goes on with an empty folder. Else delete the three files. From the server: publish a version that deletes its files |
| WebGL | the page has to write `config.autoSyncPersistentDataPath = true`, or the files go with the page ([Unity](https://issuetracker.unity.com/issues/18407/webgl-streamwriter-not-triggering-syncfs-when-writing-a-file-to-idbfs)). Nobody has tried it with this package |

### In C#

With `Services` you run a program yourself, and your game reads its files. It wants two modules beside it. Both can also come from your server:

| File | Where it is | What it does |
|---|---|---|
| `wasi.wasm`, 4 KB | in the sample *Wasi*, folder `Resources` | the interface that Rust, C and Go expect |
| `files.wasm`, 23 KB (10 zipped) | `Files` of the package | the file system |

Put this on an empty object and pull the three files onto its fields:

```csharp Assets/Scores.cs
using System.IO;
using System.Text;
using UnityEngine;
using PocketWasm;

public class Scores : MonoBehaviour
{
	public WasmFile Program, Wasi, Files;
	Services services;

	void Start()
	{
		string folder = Path.Combine(Application.persistentDataPath, "scores");
		Directory.CreateDirectory(folder);
		services = new Services
		{
			Files = Files.Module,
			Folder = folder,    // a folder of its own for each program
			Arguments = new[] { "scores", "Ada", "120" },
			Write = (stream, bytes) => Debug.Log(Encoding.UTF8.GetString(bytes)),
		};
		int code = Services.Run(services.Start(Program.Module, Wasi.Module));
		Debug.Log("it ended with " + code + " and has " + string.Join(", ", services.FileNames()));
	}

	// The system may end a game in the background. What the program wrote and did not close is gone then.
	void OnApplicationPause(bool pauses) { if (pauses) services?.Flush(); }

	void OnDestroy() { services?.Close(); }
}
```

[This program in Rust](../samples/files/scores.rs) keeps the best scores that way. The game reads and writes the same files: `services.ReadFile("scores.txt")`, `services.WriteFile("scores.txt", bytes)`.

**`No such file or directory`, also from a program that wants to make a file,** means that it has no file system: nothing stands on *Files* of the component and the module brings none, or `Folder` is empty.

One `Services` for each folder, and one thread at a time. [The rules, and what happens when a phone dies](../plugins/files/README.md#four-rules-for-the-game).

## Other ticks

**One class for all guests** and **Component Model** have ticks of their own and are in neither: a game needs them only when its code uses them.

**Programs for threads** has a tick of its own too: atomic instructions and shared memories, so that a module that was built for threads runs on one ([how](../docs/atomics.md)). A game with *Tiny* does not need it: `tools/lower` translates such a module, and it wants *Translated modules* only.

**The browser's engine** has a tick of its own: [WebGL](#webgl).

**Sockets** has a tick of its own and is in neither: it is no part of WebAssembly, and with 108 KB it is the largest part of all. [A connection of a plugin's own](../docs/sockets.md).

**Signed modules** has a tick of its own and is in neither, because it is no part of WebAssembly and no expert has checked its code.

<a id="modules-from-a-server"></a>**Modules from a server can cost much more than the page says for them.** They use `UnityWebRequest`. If nothing else in the game does, a phone downloads 550 to 620 KB more, most of them Unity's own C++. The tick is on all the same: a game
with advertising, scores or saved games on a server pays for `UnityWebRequest` already, and a component whose source *Url* did not work in a new project would be a riddle. For an address with `http://` Unity has a setting of its own, *Allow downloads over HTTP*. If your modules are all assets and nothing in the game asks a server, take it away.

A module that needs a part that is off gets an error with the define of that part, when its file is imported. A finished game names the define too, and not where its tick is. **Apply** writes all changes at once, as *Scripting Define Symbols* of Unity
for all platforms, and Unity compiles once. A build script can set them too: `WASM_NO_VALIDATOR`, `WASM_NO_SIMD` with `WASM_NO_RELAXED_SIMD`, `WASM_NO_EXCEPTIONS`, `WASM_NO_TAIL_CALLS`, `WASM_NO_GC`, `WASM_NO_FUNCTION_REFERENCES` with `WASM_NO_GC`, `WASM_NO_MEMORIES`, `WASM_NO_PIECES`, `WASM_NO_SERVICES` with `WASM_NO_FILES`, `WASM_NO_LOADER`, `WASM_NO_WASI`, `WASM_NO_SNAPSHOTS` with `WASM_NO_SAVED_START`, `WASM_NO_PAUSE`, `WASM_NO_STACKS`, `WASM_NO_JOIN`, `WASM_NO_TRACES`, `WASM_NO_SECOND_SWITCH`, `WASM_NO_URL` with `WASM_NO_HTTP`, `WASM_NO_BEHAVIOUR` with `WASM_NO_URL`, `WASM_SIGNATURES` for signed modules, `WASM_SOCKETS` for sockets, `WASM_ATOMICS` for programs for threads, `WASM_GUESTS` for classes with `[Guest]`, with `WASM_NO_GUEST_PLUGINS` or `WASM_NO_GUEST_SCRIPTS` when only one kind of guest uses them, `WASM_COMPILED` for modules as C#, `WASM_BROWSER` for the browser's own engine, and `WASM_COMPONENTS` for components. `WASM_NO_LOWERED` takes the part for translated modules out.

**Modules as C#** is the place for C# that `tools/to-csharp` of the repository wrote of a module of yours. The file belongs into a folder with an Assembly Definition Reference to `PocketWasm`. `WASM_PROPOSALS` and `WASM_SWITCHING`, for [proposals](../docs/features.md), have no tick on the page.

**Translated modules** is for plugins in Kotlin and [other languages with objects](../docs/languages.md#what-each-needs-in-your-app), and for programs that were built for threads. `tools/lower` of the repository [translates them](../tools/lower/README.md) before you publish them, and the phone needs no collector of its own for them. The component gives such a module what it imports. A translated module of C++ does not need this part. [How to make and call one](../docs/languages.md#from-the-source-to-a-call-in-the-game).

The importer checks each asset with the validator, and the game does not check it again. If all your modules are assets, take the tick away for the release and leave it while you work: without it the importer does not check either.

All stripping levels work, Minimal to High, and no `link.xml` is needed: nothing here is found by its name at run time but the messages of Unity.

## WebGL

It runs in a browser. Unity builds WebGL without checks of arrays as long as *Player Settings > Publishing Settings > Enable Exceptions* says *Explicitly Thrown Exceptions Only*, which it does at first. The package asks for them in its own code, so a module stays inside of its memory with that setting. Know this:

- **Your own functions.** `prices[c.Int(0)]` takes a place that the module chose. Without a check it reads, or writes, whatever lies there in the game. Copy `Runtime/Checks.cs` of the package beside your scripts, once for each assembly that has such functions: Unity then checks each array in that assembly, also in WebGL. A file that you copied from `plugins` or `tools/scripts/csharp` of the repository does not compile without it.
- **Not *None*.** An error of a module is an exception, and with *None* the first one ends the page.
- **Less depth.** Safari on a phone has 1 MB for all calls, and at its end the page ends. So the usual limits are smaller here: C# and a module can call each other 100 times deep and not 250, and functions that were compiled with the game get 256 KB and not 512. `Limits` can say other numbers. [What was measured](../docs/research/2026-12-26-stack-in-webgl.md)
- **The browser can run a module itself**, 14 to 19 times as fast. Take the tick *The browser's engine* in *Project Settings > WebAssembly*, which adds 24 KB to a WebGL build with gzip or 13 to 16 with Brotli, and say in C# for which module:

  ```csharp
  behaviour.Make = (module, imports, store) =>
  {
      if (!Browser.TryUse(module, out string why))
          Debug.Log("interpreted: " + why);
      var instance = new Instance(module, imports, store);
      if (instance.Export("_initialize") is Function start) // with Make the component leaves this to you
          start.Call();
      return instance;
  };
  ```

  On other platforms `TryUse` says `false` and nothing changes. Call `behaviour.Instance.Dispose()` when you destroy the component: a browser has room for some hundred of them. [What it can and what it cannot](../docs/browser.md)
- **No `Task.Delay` and no `Task.Run`.** A page has no second thread, so they never end, and a plugin that asks such a function waits for ever. Count the frames, and answer with a `TaskCompletionSource`.
- **Memory comes back between two frames only.** Whatever C# throws away in a frame stays until its end, and a page has 2 GB or less. So a call into a module ends in "more than 256 MB of garbage in one call" before that. Each call has its own 256 MB: spread work that reads many texts or opens many modules over several frames. [What was measured](../docs/research/2026-12-27-a-module-may-not-end-the-page.md)
- **More is not needed.** *Full Without Stacktrace* checks the whole game. That is 72 KB more, 16 with Brotli, and up to a fifth slower.
