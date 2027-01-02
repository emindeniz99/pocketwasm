# How to use it

For somebody who writes C#, in Unity or in .NET. Begin with [a plugin that is ready](net.md#a-plugin-that-is-ready): this page takes up each word of that program again and goes on from there. In Unity a component does the first steps for you, and [its pages](../unity/README.md) say how.

| You look for | |
|---|---|
| what a module, a store and an instance are | [Module, Store, Instance](module-store-instance.md) |
| a function of the game for the plugin, a call of the plugin | [Functions and their types](#functions-and-their-types) |
| what goes wrong, and how you see it | [Errors](#errors) |
| texts and arrays in the plugin's memory | [Memory](#memory) |
| a start that takes too long | [States and starts](#states-and-starts) |
| a call that is longer than a frame, a download in the middle of one | [Calls over many frames](#calls-over-many-frames) |
| files that a server gives | [Modules from a server](#modules-from-a-server) |
| a folder of files for a program | [Programs with files](#programs-with-files) |
| plugins of different people in one game | [One store or many](stores.md) |
| a crash without an exception | [What a thread needs](#what-a-thread-needs) |

## Functions and their types

```csharp
var imports = new Imports().Add("game", "say", "ii:", c => { Show(c.Text(0)); return 0; });    // the plugin calls the game
var instance = new Instance(module, imports);
long sum = instance.Call("add", 2, 3);                                                         // the game calls the plugin
```

`"ii:"` is the type of a function: two whole numbers of 32 bits, no result. A text takes two of them, its place and its length: `c.Text(0)` reads both. The next number is then `c.Int(2)`, `c.Float(2)` or `c.Double(2)`. l is 64 bits, f and d are float and double, which cross as `Bits.Of(1.5)` and `Bits.Double(x)`. For a float that is 3 write `Bits.Of(3f)`: `Call` takes only `long`, cannot see that a plain 3 is a mistake, and the plugin reads next to 0.

## Errors

| What happened | You get |
|---|---|
| the file is damaged, the module wrong or hostile, a limit is reached, `Call` has a name that is not there or is no function | a `WasmTrap`. Its `Kind` says which of these |
| too few or too many arguments, one of 64 bits where the function takes 32, more results than your array has room for, a place that the table does not have, a global that cannot be changed | a `WasmTrap` too. The module says itself what its exports are, so nobody can tell whether the game is wrong or a stranger's module, and one `catch` is enough |
| null where something has to be, a wrong key or name of a file, a call while another one runs | an `ArgumentException` or `InvalidOperationException`: only the game can do that |
| your own C# function threw | your exception. It passes through the module unchanged, but an `OutOfMemoryException` becomes a `WasmTrap` |
| `Call("half", 3)`, and `half` takes a float | a wrong result and no error. `Bits.Of(3f)` is a float, `Bits.Of(3.0)` a double |
| the module exports no memory | `Memory` is null. So is `Export("x") as Global` when x is not there or something else: look before you use them, for a cast `(Global)` gives an `InvalidCastException` |

`Kind` is `Engine` when this library made a mistake: please report it.

**Where it was:** `Calls` of the trap has the functions, `at buy (shop 3:wasm-function[12]:0x1a2)`, as a browser prints them. `Report()` is a short text to log or send home. The line of the source comes from `tools/where.mjs` [with a source map](research/2026-12-26-where-a-trap-was.md), and from `wasm-tools addr2line` [for Rust and C](net.md#a-server-with-plugins-of-customers).

## Memory

**A place in memory** that a module gives you can be anywhere. `c.Text(0)`, `c.Bytes(0)`, `Memory.Read` and `Memory.Write` check it. When the module also chooses how much work you do, take fuel for it: `c.Spend(length)`.

**Memory exists where somebody wrote to it**, in pieces of 64 KB. QuickJS holds 384 KB of its 1,344 KB after the start. A large event takes more, and `instance.Restore(state)` gives it back. [How it works and what it costs](memory.md).

## States and starts

**A state** is all that an instance has in its memory, its variables and its tables: `byte[] state = instance.Save()`, then `instance.Restore(state)`, or `Instance.FromState(state, module, imports)` for a new instance that starts there. QuickJS is ready after 4 ms instead of 11 that way.

A state that is damaged, too large for the store or of another module ends in a `WasmTrap`, and the instance is as it was. A module that shares a memory, a table or a changing global with another module has no state: `Save` says so. What you made for it alone, as with `store.MemoryFor(module)`, is in it.

**A start that takes long**, such as a script engine with a library of the game: do it once on your computer. [tools/started](../tools/started/README.md) writes a module that stands where the start ended, and the game downloads it as any other.
QuickJS with a library of 52 KB is ready after 5 ms instead of 160, at the first start on a device too, and the app has nothing for it.

**Saved starts** are for what only the device can do, and for modules that the tool refuses. `new SavedStart(path, version).Start(module, imports, () => new Store(), first)` does `first` once, saves the state in a file and goes on from it at the next starts. A function behind `first` gets the instance that goes on from the file; when it ends in a `WasmTrap`, the state is of no use and the module starts from its beginning. [Scripts](script-host.md) need it.
A damaged file, or one of another module or version, is not used. Neither is a good one that does not fit today: too little room in the store, another call that waits, or a memory that the module now shares. The module starts from its beginning then. [What a file can do and what it brings along](research/2026-12-25-saved-start.md). `WASM_NO_SAVED_START` takes it out.

## Calls over many frames

`Begin` makes a call that can take many frames, and nothing runs before `RunFor` or `Run`:

```csharp
Execution call = instance.Begin("eval", script);

void Update()    // two milliseconds in each frame; Run(100000) counts steps instead
{
    if (call == null || !call.RunFor(2))
        return;
    Show(call.Result);
    call = null;
}
```

**Let the object that owns the instance call `RunFor`,** and no coroutine of a window: Unity ends that with the window, and the call stands in the middle for good. [The component for Unity](../unity/README.md#saved-states-and-pausing) has `b.Begin` for it, which gives the result to a function of yours.

**`Limits.Fuel` does not end a call in slices**, because each slice has its own steps. For code that you do not trust, look at `call.Steps` after each and call `call.Stop()`, as [the server](net.md#a-server-with-plugins-of-customers) does.

A C# function can say that its result comes later. The module sees a plain call, so a script writes `let page = load(url)` and needs no promise:

```csharp
imports.Add("game", "load", "ii:i", c => { Pending later = c.Later(); StartDownload(c.Text(0), page => later.Done(page)); return 0; });
```

`page` is a number here, as every result: the place where your function wrote the text into the module's memory.

It works without a thread, so also in a browser. While a call is paused:

- **The instance is busy.** A slice can end anywhere, also in the middle of the module's `malloc`. So `instance.Call` is an error then, and a second call that you `Begin` waits for its turn: `Run` gives false, and `IsWaiting` is true. For work side by side, give each call an instance with a store of its own, as `new Instance(module)` has.
- While it waits for the result of a C# function, you may call the instance, and `Done` often needs that, to make a text in the module's memory. Calls that you begin meanwhile have to end first; then it goes on.
- `store.AnyOrder = true` takes this rule away, for modules that can take it: threads that have a stack each, or a plugin that knows itself when others may come in. Four calls of one small C program by turns ended in a trap within a second.
- Each paused call counts against `Limits.Bytes` with its registers.
- `call.Stop()` gives it up. The memory of the module stays as it is in the middle of its work, so go on with a saved state or a new instance. A call that waited for C# is no such case for [plugins with `[Guest]`](compiled-plugins.md).
- A state cannot be saved.
- **Threads:** a `Module` can serve many at the same time; a `Store` with its instances belongs to one at a time.
- A call that the module makes through C# cannot stop in the middle, because the C# function would have to stop too. It runs to its end on the fuel of `Limits`, and `c.Later()` in it is a trap.

**A plugin can keep many calls of its own** that go on by turns, for tasks, `async` or green threads: [stacks.md](stacks.md).

## Modules from a server

The loader keeps downloaded modules in a folder, which has to be there. The game says which files it takes; the last good one stays until the next is written whole, and beside it as the version before. `Find` gives null when there is none that the game takes, and `Keep` throws a `WasmTrap` for a file that it does not take. When a newer file is there that the game takes, `Keep` leaves that one, for the slower of two downloads may be the older one:

```csharp
var loader = new Loader(Application.persistentDataPath, (name, version, file) => Hash(file) == hashFromMyConfiguration);
byte[] file = null;
Module quickjs = loader.Find("quickjs", 3) ?? loader.Read("quickjs", 3, file = await Download("quickjs.wasm"));
var instance = new Instance(quickjs, imports, store);    // and what your game calls first, such as _initialize
if (file != null)
    loader.Keep("quickjs", 3, file);
```

**Start a new version before you keep it.** One that ends in its start would be there at each start of the game. When version 3 does not start, `loader.Find("quickjs", 0, 2)` gives the one before, if your check takes that one too: with a SHA-256, the configuration has to name both.
A module can also end the game itself, such as with too much memory on an old phone. For that write down what you start, and clear it afterwards. [The component for Unity](../unity/server.md#a-version-that-does-not-start) does all this.

A module that `Keep` has checked is not checked again, which is most of the time that QuickJS takes to read. For an engine that is ready at once, keep [a started module](../tools/started/README.md).
`instance.WarmUp(2)` in the frames of a loading screen translates the functions before their first call. **The `Module` keeps the translated code** for its next instance in another store, so keep the module when you start it again; it holds that memory until nobody has the module. [Why there is no cache of translated code](research/2026-12-26-translated-code.md).

**To take a version back,** say the highest one too: `loader.Find("quickjs", 3, 3) ?? loader.Keep("quickjs", 3, file, 3)` goes from 4 to 3. With a SHA-256 of your configuration that is not needed: the game takes no other file.

Three ways to decide which files to take:

| The game compares | It protects against | It adds |
|---|---|---|
| A SHA-256 that comes with the game's configuration over HTTPS | a file that was changed on its way, on a CDN or on the device. Not against somebody who can change your configuration | .NET's `SHA256` |
| An RSA signature, with .NET's `RSA` | also against whoever holds your servers but not your key | 294 KB zipped in a game without other cryptography, measured once in another project |
| An Ed25519 signature, with `Signature.Of(publicKey)` and `WASM_SIGNATURES` | the same. No expert has checked this code yet | see below |

For the third, `node tools/sign.mjs new-key key.pem` makes the key and prints its public half; `node tools/sign.mjs key.pem quickjs 3 in.wasm out.wasm` signs a module for its name and version. Keep `key.pem` out of the repository.

## Programs with files

`new Services { Files = new Module(filesFile), Folder = folder }` gives a program one folder, with a limit for what it may fill. The [file system](../plugins/files/README.md) is a module of 23 KB, `files.wasm`. A [plugin of 4 KB](../plugins/wasi/README.md) makes the interface WASI of it, which programs in Rust, C and Go expect. The game can download both. What it cannot download is the C# for them: a Unity app with *Tiny* needs [the tick *Files for programs*](../unity/settings.md#files-of-a-program).

What a program wrote and neither closed nor flushed is gone when the system ends the app, so call `services.Flush()` when the game goes to the background. A program without files needs neither `Files` nor `Folder`. One `Services` for a folder, and one thread at a time ([the rules](../plugins/files/README.md#four-rules-for-the-game)). [samples/files](../samples/files) keeps high scores that way.

## A plugin that writes code

A module can hand over the bytes of a new module, which is checked like any other and shares the memory and the table of its maker. So a language that comes as a plugin can translate its programs instead of walking through them. [samples/joins](../samples/joins) has such a language in 300 lines of C: as IL2CPP code on a server's processor its programs run 34 to 50 times as fast that way, and to translate three of them and join the result takes 0.4 ms.

**In Unity each module can do it,** also with *Tiny* and without C# of yours: the component gives it the functions. Its field *Joins* switches that off. In your own C# it is `new Joiner { Imports = imports }.AddTo(imports)`: then a new module may use what its maker may, and without `Imports` only what its maker exports. The new code counts against the same limits, and the maker can let go of it. [What the functions take and give](doors.md#webassembly-that-a-plugin-makes)

## What a thread needs

The engine takes at most so much of the thread's own stack with its usual limits, in KB; the C# functions of your game come on top. An iPhone gives its main thread 1 MB and others 512 KB, Android some 8 MB. An overflow ends the app, and no `catch` sees it.

| | IL2CPP | IL2CPP without optimization | Mono |
|---|---:|---:|---:|
| Read a file, run it, save it, however deep its functions go | 25 | 45 | 10 |
| A module and C# that call each other, 250 times (`Limits.Nesting`), 50 without optimization | 170 to 290 | 260 to 450 | 250 to 490 |
| Modules as C# (`Limits.NativeStack`, 512 KB) | 512 | interpreted there | up to an exception, which becomes a trap |

Without optimization means Unity's C++ configuration Debug and Xcode's scheme Debug. The engine finds that out at its start. Stores that call each other through your C# count together, so they need no more than one. [How it was measured](research/2026-12-26-attacks-around.md#fifth-round)

## Without the validator

The validator checks each module before it runs, and the define `WASM_NO_VALIDATOR` takes it out. Then a wrong module is as harmless as with it, but it fails later or gives a wrong result. Take it out when you only run modules that you checked yourself. `Loader.Validate = false` skips it for a file that the loader checked when it came: QuickJS is read in 0.7 ms then instead of 8.
