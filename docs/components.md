# Components: plugins with texts, lists and records

**Most games do not need components.** Plugins in Rust, C, C++ or Go that only your game runs get the same from [a class with `[Guest]`](guests.md): texts, lists, records and objects of the game, in a plain module, with fewer tools, and scripts can use the class too. You need a component for

- a plugin that **somebody else** made as one. [35 published ones](ready-components.md) start here;
- a plugin **in C#**, or in JavaScript or Python as a file of its own, because their compilers make nothing else;
- functions that the game **does not know** when it is built;
- a program for **WASI 0.2 or 0.3**, without links between files. Sockets are there for 0.3.

**The app can stay without any of it.** [One command](publish-component.md) makes an ordinary module of a component before the game gets it. 20 KB of C# then read values of any type, or none, when you write the calls yourself.

A module of WebAssembly knows numbers and its own memory. A component is a file with modules in it that also says which types its functions take: texts, lists, records, results, resources, streams. The [Component Model](https://github.com/WebAssembly/component-model) is the standard for it, and compilers for WASI 0.2 and 0.3 make such files. [Write a component](write-component.md) goes from an empty folder to a call in the game.

## The loader

It runs a component as it is, without a converter. In Unity it is the tick *Component Model* in *Project Settings > WebAssembly*. In .NET, refer to `src/PocketWasm.Components/PocketWasm.Components.csproj` in place of `PocketWasm.csproj`. Both set the define `WASM_COMPONENTS`. In Unity a component below `Assets` is checked as any other `.wasm` file, and C# reads it with `new ComponentFile(file.Bytes)` from a field of the type `WasmFile`. Without it a game gets nothing of this: the compiled library is the same file, byte for byte. With it a phone downloads up to 104 KB more, zipped:

| Defines beside `WASM_COMPONENTS` | adds | |
|---|---:|---|
| none | 104 KB | everything on this page |
| `WASM_NO_ASYNC` | 82 KB | no `async func`, streams, futures and threads. WASI 0.2 needs none of them, WASI 0.3 does. Your own functions can still give their results later. In Unity it is the tick *Async in components* |
| `WASM_NO_ASYNC` and `WASM_NO_VALIDATOR` | 72 KB | for files that you checked yourself, such as with `wasm-tools validate`. A wrong one can give wrong results, and still cannot leave its memory |

For ARM64, with `-Os` and the stripping level Minimal, Unity's own choice ([docs/sizes.md](sizes.md)).

## Two ways to run them

**The usual way: [convert it when you publish it](publish-component.md),** with one command. The phone then gets one ordinary module, signed, and does nothing of the left column but the later starts. The table is for components that the phone gets as they are.

| | [a converter from your server](../plugins/components/join/README.md) | the loader, `WASM_COMPONENTS` |
|---|---|---|
| in the app | 0, [with C# for functions that you know when you build](../plugins/components/join/README.md#without-this-class). 20 KB for C# that reads any value by itself, async and streams with it | 72 to 82 KB |
| the same with async | 0 for programs of WASI 0.3 and functions whose types you know, 20 for functions with any values | 94 to 104 KB |
| from the server, once | 32 KB, and [the plugins for WASI](#programs-that-need-wasi) as with the loader | the plugins for WASI |
| first start of a component of 77 KB | 37 ms, of them 30 in slices | 14 ms |
| later starts | as an ordinary module, 7 ms | 14 ms |
| first start of a program for WASI 0.3, 318 KB | 65 ms, of them 59 in slices | 14 ms |
| later starts of it | 6 ms | 14 ms |
| [async, streams, WASI 0.3](../plugins/components/join/README.md#async-streams-and-wasi-03) | yes | yes |
| a task gives way to another one | 1.1 µs | 1.0 µs |
| official tests, of 1,876 | 1,575, and 296 wrong components that it takes. 5 need garbage collection or 64-bit memories | all |
| a component and its WASI plugin | share one memory, so a fault in one can harm the other | have a memory each |
| wrong components | types are checked, names are not | all rules of the standard |
| resources, several components, UTF-16 | yes | yes |

Times are for IL2CPP on x64. A game takes the converter, unless its first start must not wait or it has to refuse each wrong component. [35 components that others published](ready-components.md) run both ways. **Leave the define off** also when all your plugins are plain modules, and when the few functions of a plugin take only numbers and bytes.

The rest of this page is about the loader. The C# of the converter has the same names in another namespace.

## A plugin

The rest of this page takes the shop of [Write a component](write-component.md#the-interface): its interface `wit/shop.wit` and its file `shop.component.wasm`. [samples/component](../samples/component) has a larger one, with a download, and `run.sh` runs it.

## Call it from C#

A whole program for .NET, beside the file that you just made. `WASM` is your clone of this repository, as `export WASM=~/pocketwasm`:

```sh run
dotnet new console -o game
dotnet add game reference $WASM/src/PocketWasm.Components/PocketWasm.Components.csproj
```

```csharp game/Program.cs
using PocketWasm;

var prices = new Dictionary<string, uint> { ["sword"] = 23 };
var imports = new ComponentImports()
    .Add("game:shop/host@1.0.0", "log", c => { Console.WriteLine((string)c[0]); return null; })
    .Add("game:shop/host@1.0.0", "price", c => prices.TryGetValue((string)c[0], out uint price) ? (object)price : null);
var plugin = new ComponentInstance(new ComponentFile(File.ReadAllBytes("shop.component.wasm")), imports);

foreach (object[] offer in (object[])plugin.Call("game:shop/shop@1.0.0#offers", 3u))
    Console.WriteLine($"{offer[0]} costs {offer[1]}");
var answer = (Case)plugin.Call("game:shop/shop@1.0.0#buy", "sword", 30u);
Console.WriteLine($"{answer.Name} {answer.Value}");
```

```sh run
dotnet run --project game
```

```text
sword costs 23
sold 7
```

In a game the same looks like this:

```csharp
using PocketWasm;

var imports = new ComponentImports()
    .Add("game:shop/host@1.0.0", "log", c => { Debug.Log((string)c[0]); return null; })
    .Add("game:shop/host@1.0.0", "price", c => prices.TryGetValue((string)c[0], out uint price) ? (object)price : null);
var plugin = new ComponentInstance(new ComponentFile(file), imports);

foreach (object[] offer in (object[])plugin.Call("game:shop/shop@1.0.0#offers", 3u))
    Show((string)offer[0], (uint)offer[1]);
var answer = (Case)plugin.Call("game:shop/shop@1.0.0#buy", "sword", 30u);
if (answer.Name == "sold") gold = (uint)answer.Value;
```

A function has the name of its interface, `#` and its own name; one that stands in the world itself has only its own name. `plugin.Has(name)` says whether it is there. Versions that work together are the same: a plugin that wants `@1.0.0` takes what you gave as `@1.2.0`, and `0.2.3` goes with `0.2.12`.

| Type in the interface | In C# |
|---|---|
| `bool`, `u8` to `u64`, `s8` to `s64`, `f32`, `f64` | `bool`, `byte` to `ulong`, `sbyte` to `long`, `float`, `double`. C# gets exactly this type. A whole number that you give may have another one when it fits |
| `char`, `string` | `int`, `string` |
| `list` of numbers | an array such as `byte[]` or `uint[]` |
| any other `list`, `record`, `tuple` | `object[]`, the fields of a record in the order of the interface |
| `option<T>` | the value or `null`. An `option` in an `option` is a `Case`, "some" or "none" |
| `variant`, `enum`, `result` | `Case`, with `Name`, `Index` and `Value`. Make one by name, `new Case("sold", 5u)`, or with `Case.Ok(x)` and `Case.Error(x)` |
| `flags` | `uint`, the first flag is bit 0 |
| a resource of the component | `ComponentResource`. It is yours until you pass it on as `own` or call `plugin.Drop(it)`, which is an error while a call has it on loan. One that the component only lent you (`borrow`) is good until your function gives its result |
| a resource of your game | your own object. `imports.AddResource(interface, name, dropped)` tells you when the component lets go of it |
| `stream`, `future` | `ComponentStream`, with `Read`, `Write` and `Close`; nothing in it waits |

When you give a wrong type or too few arguments, in a call or as the result of your function, that is a `WasmTrap` too. The component says itself which types its functions have, so nobody can tell whether the game is wrong or a stranger's component, and one `catch` is enough for both. The component cannot be called after that, as after every error: make a new one. Only a name that is not there does no harm, and the component goes on.

## Functions that take their time

An `async func` of an interface can wait for a download, and the plugin goes on with other things meanwhile. In C# say that the result comes later:

```csharp
imports.Add("game:shop/downloads@1.0.0", "load", c => { StartDownload((string)c[0], page => c.Done(Case.Ok(page))); return c.Later(); });
```

A component can give a call up, and then `c.IsCancelled` says so. Answer it all the same, or stop the download when you see it: what the component gave you counts for `Limits.Bytes` until you do one of the two. A game that drops such a call without a word ends at that limit some day.

`Done` may come from another thread. Call a function that can take long, or that waits, with `Begin`, and go on in each frame:

```csharp
ComponentCall call = plugin.Begin("game:shop/news@1.0.0#headlines", new object[] { addresses });

void Update()    // two milliseconds in each frame
{
    if (call == null || !call.RunFor(2))
        return;
    Show((object[])call.Result);
    call = null;
}
```

Do not do it in a coroutine of a window. Unity ends that with the window, and the call stands in the middle of the plugin for good.

- `Limits.Fuel` counts for each slice and not for the whole call. Count the slices of a component that you do not trust, and call `call.Stop()`. A call that did not begin yet is just gone then. After any other one the component is over, as after an error, because nobody knows in the middle of what it stands.
- `call.IsWaiting` says that nothing can go on before a `Done` comes, or before the game writes or reads a stream that it has.
- Arguments go into the component when the call begins to run, not at `Begin`. So a wrong one shows in the first `Run`, and an array must not change before the call is done.
- Several calls may be open at a time. They take turns, and no thread of the system is needed, so this works in a browser. A component in Rust or C has the variables of all its functions without `async` on one stack: when such a function waits for your `Done`, end the newest call first. The converter keeps to that order by itself.
- `Call` runs to the end at once. It throws when the plugin has to wait for C#.
- A plugin can leave work behind when a function returns, such as a stream that it still writes. Any later call does some of it; `plugin.Run(steps)` does only that.
- For a parameter that is a stream, `plugin.Stream(name, 0, out writer)` makes one. For a result, `c.Stream(-1, out writer)` does in your own function.

## Programs that need WASI

Two plugins of this repository make WASI out of the class `Services`, so your game needs no code for it and can download them: [plugins/components](../plugins/components/README.md). A program that opens files needs [the tick *Files for programs*](../unity/settings.md#files-of-a-program) in a Unity app.

```csharp
var services = new Services { Files = new Module(filesFile), Arguments = new[] { "report", "2026" }, Folder = folder, Write = (stream, bytes) => Show(bytes) };
ComponentInstance program = ComponentInstance.Start(services, new ComponentFile(file), new[] { new ComponentFile(wasi2) });
int code = program.RunProgram();
services.Close();
```

| World | With | |
|---|---|---|
| `wasi:cli/command@0.2`, up to 0.2.12 | `wasi2.wasm`, 42 KB (11 KB with gzip) | cli, clocks, random, filesystem without links, io. No sockets |
| `wasi:cli/command@0.3`, up to 0.3.3 | `wasi3.wasm`, 34 KB (10 KB) | the same without io, with async and streams |
| both in one program | both, in one array | a program for 0.3 with a library for 0.2 |
| `wasi:http` 0.2, to ask | `wasi2http.wasm` in place of `wasi2.wasm`, 83 KB (23 KB) | [below](#ask-a-server) |
| `wasi:http` 0.3, to ask | `http3.wasm` beside `wasi3.wasm`, 37 KB (11 KB) | [below](#ask-a-server) |
| `wasi:config`, `wasi:keyvalue`, `wasi:logging` | a file of C# each | [below](#settings-values-and-lines-for-the-log) |
| `wasi:sockets` 0.3 | `sockets3.wasm` beside `wasi3.wasm`, 35 KB (11 KB) | TCP, UDP and names, in an app with [the tick *Sockets*](sockets.md) |
| `wasi:sockets` 0.2 | nothing | set `MissingFunctionsTrap` for a program that names them and does not call them |

There are no links between files, no terminal and no time zone. [The page about files](../plugins/wasi/README.md) says what a program can reach.

**A program that sleeps** waits by itself in a call that `Begin` made, and your game goes on. In any other call a sleep ends at once, for nothing may hold up the game. A program in Go then looks at the clock and sleeps again until the time has passed, and ends in `Trap: unreachable`: run it with `Begin`. Give a `Sleep` when the time is another one, such as in a game that stands still:

```csharp
services.Sleep = (call, nanoseconds) => { Pending later = call.Later(); After(nanoseconds, () => later.Done()); };
ComponentCall run = program.Begin(program.RunName);
```

A program that ends itself early throws a `WasmTrap` with `Kind == TrapKind.Exit` and the number in `Code`. `RunProgram` does that part for you.

## Ask a server

Libraries such as `wstd` for Rust, and `fetch` in a component that ComponentizeJS made, ask servers through `wasi:http`. Your game sends the requests itself, and can say which servers. The classes `WasiHttp` and, for Unity, `UnityHttp` are in the package, in *Tiny* too. A module that [the converter made](publish-component.md) needs no C#: call the module with `Begin`. *Servers* of the component *WebAssembly* is the list, `*` at first.

```csharp
UnityHttp net = UnityHttp.Make(gameObject, new HttpRules());    // any server. Or Hosts = new[] { "api.example.com" }
ComponentInstance program = net.Http.Start(services, new ComponentFile(file), new[] { new ComponentFile(wasi2http) });
ComponentCall run = program.Begin(program.RunName);    // and run.RunFor(2) in each Update, until it says true
```

- **`Hosts` says which servers, and at first it is `"*"`: any, over https and with any port.** You trust who wrote the program, for it is mostly you. `"http://*"` allows any without TLS: a request that anybody on the way can read should not go out because somebody forgot an `s`, and iOS, Android and Unity stop those at first too.
- **Plugins of strangers? Write a list,** of whole names: `"api.example.com"` or `"api.example.com:8443"`. `"http://"` in front allows that server without TLS. But for the two lines above no line stands for several servers, and with an empty list nothing goes out. A line that is no server, such as an empty one, allows nothing: `HttpRules.IsServer(line)` says which. A name has ASCII letters, digits, hyphens and points, so write `xn--bcher-kva.example` for `bücher.example`, and all four numbers of an address. `Refused` gets a sentence for your log when a rule stops something.
- **How many and how large** has [no limit at first](#no-limits-at-first).
- **The other rules** are the letters of an address, the bytes of the headers, and the methods. A program that breaks a rule gets the matching error of `wasi:http`, such as `HTTP-request-denied`, and goes on.
- **A redirect is an answer.** The program sees the 302 and asks again, and the rules look at the new server. So with `"*"` nobody is sent on to `http://`. Your own `send` must not follow redirects.
- **Keys stay with you.** Add them to the request in `UnityHttp.Before` or in your `send`. The program sees what the server answers, so pick a server that does not repeat them.
- **Use `Begin` and call `Update` in each frame.** `UnityHttp` does the second. `RunProgram` and `Call` cannot wait for an answer.
- **An answer comes as the server sends it:** the status and the headers first, then the body, in each frame what has arrived. **In Unity the headers come with the first byte of the body,** so let a server whose answer stays open write a line at once, such as `: hello`, and say what it sends, such as `Content-Type: text/event-stream` or `application/json`. Without a type, and with `text/plain`, an iPad holds small pieces back when the game is made with Unity 6000.3. A request goes out when its body is finished, for `UnityWebRequest` takes only a whole one. Trailers are dropped.
- **Half an answer can look like a whole one on an iPad** when the game is made with Unity 6000.3: the connection breaks off in an answer sent in chunks, and Unity says that all went well. Nothing tells the two apart, so let the server say how long the answer is with `Content-Length`, or end it with something that the program looks for, as JSON does with its last bracket. With Unity 6000.7, and on Android, it is an error.
- **Two requests at once to one server can go out one after the other** in Unity 6, on Android and since 6000.7 on iOS, when the server speaks only HTTP/1.1. So does each request beside an answer that stays open. Let the server speak HTTP/2. Where it cannot, from Unity 6000.3.12 on, write `net.Before = (_, request) => request.httpForcedVersion = HttpForcedVersion.HTTP1_1;` with `using UnityEngine.Networking;`. It is Unity's doing: [what was measured](research/2027-01-02-two-requests-in-one-frame.md).
- **Unity takes fewer headers than the standard.** A value with a parenthesis that does not close ends in `HTTP-protocol-error`, and `UnityHttp` logs which header it was. A header without a value is left out.
- **Values of headers are ASCII**, in `WasiHttp` for every network. An iPad refuses `ü` and Android sends other bytes for it, so a request with it ends in `HTTP-protocol-error` everywhere. In an answer Android leaves such a header out for the program, and an iPad ends the request.
- **A program gets no cookies.** Unity has one store of cookies for all requests of a game. `UnityHttp` forgets those for the URL of a request before it goes out and after the answer, so nothing leaks from the game or from another plugin. The game's own cookies for that URL are gone too, and it keeps those for other servers. A cookie that the answer sets for another path of the server stays until somebody asks there. `KeepsCookies` turns this off, and in a browser it does nothing.
- A component cannot be a server here.

Outside of Unity, `new WasiHttp(rules, send)` takes your own function. It answers each request once, also one that failed, and sets `Stop` of the request to what ends it: a request that the program gave up counts among those at once until its answer came. What comes before the end goes to `Part` of the request. A function that does not look at `Part` is right too: its plugins get whole answers, and each of them stays with your function until its end. [test/WasiHttp/Real.cs](../test/WasiHttp/Real.cs) has one for `HttpClient`, with pieces.

### No limits at first

A plugin may ask as often as it wants, and send and get as much as it wants: `RequestsAtOnce`, `RequestsInMinute`, `BytesSent` and `BytesReceived` are `HttpRules.NoLimit`. What protects the game itself stays. All bodies that wait in memory have 32 MB together, `BytesHeld`, so one that the program does not take in pieces has no more than that. And a request that nobody answers ends after 30 seconds, `Seconds`, which then count from one byte to the next.

**A mistake in a loop then asks your server as fast as each phone can.** Such a plugin is taken back or held in by [the plan of the kit](live-game.md#the-limits-of-a-plugin), `--requests-in-minute 30`, without an update. For plugins of strangers write numbers before the release, as they stood here until 2027-01-02: 4 at once, 30 in a minute, 16,000 bytes to send and 1,000,000 to get.

### An answer that stays open

A server can leave its answer open and write a line whenever it has news, such as a live table: [server-sent events](https://html.spec.whatwg.org/multipage/server-sent-events.html). That is plain HTTP, so PocketWasm has no class for it, and the plugin reads it by itself. In Rust, with `wstd` 0.7:

```rust
use wstd::http::{Client, Error, Request, body::util::BodyExt};

#[wstd::main]
async fn main() -> Result<(), Error> {
    let url = std::env::args().nth(1).unwrap();
    let answer = Client::new().send(Request::get(url).header("accept", "text/event-stream").body(())?).await?;
    let (mut body, mut text) = (answer.into_body().into_boxed_body(), Vec::new());
    while let Some(piece) = body.frame().await {
        text.extend_from_slice(piece?.data_ref().unwrap());
        // A line can come in two pieces, and two lines in one.
        while let Some(end) = text.iter().position(|b| *b == b'\n') {
            let line = String::from_utf8(text.drain(..=end).collect())?;
            if let Some(news) = line.strip_prefix("data:") { println!("{}", news.trim()); }
        }
    }
    Ok(())
}
```

- **It stays open while something comes.** `HttpRules.Seconds`, 30 at first, counts until the head is there, and then from one byte to the next. So let your server write a line every 15 seconds, such as `: still here`, and it stays open for hours in each app that is out. If your server cannot do that, set `Seconds = 3600` before the release, or let the plan say `--request-seconds 3600`. A plugin can ask for less, with `between-bytes-timeout`.
- **It can break off at any time,** and then reading ends with an error: `connection-terminated`, or `connection-read-timeout` when no byte came for so long. So it is when the phone drops the connection of an app in the background. Ask again, and wait longer each time.
- **Drop the body, and the request ends** on the network too. With 0.3 that takes up to 0.2 seconds while nothing comes.
- **It counts as one of the requests at once** for as long as it is open, when a game limits them.
- **A plugin that reads too slowly** gets the error `HTTP-response-body-size` when more than `BytesHeld` waits, 32 MB for all bodies together. Unity's network cannot wait for a plugin. One of `HttpClient` does, and nothing is lost there.
- **A script as text** gets news when your game gives it a function for them: a method of a class with `[Guest]` that returns a `Task<string>`, and your C# reads the answer.
- **Ask again after the app was in the background.** After a minute away the answer had ended on an iPad and on an Android phone, with an error that the plugin gets in the second of coming back. Nothing hangs.
- **In a WebGL build** nobody has tried it, and [Unity's page](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/webgl/develop/networking) does not say whether the bytes come before the end there. If they do not, an answer that ends comes as a whole, and one that never ends gives nothing.

## Settings, values and lines for the log

These three are drafts and can change, so their files name the version. A program built for another draft does not start, and the error names the interface.

```csharp
var values = new WasiValues { MaxBytes = 64000 };
values.Load(PlayerPrefs.GetString("shop-plugin", ""));
var imports = new ComponentImports();
WasiConfig.AddTo(imports, settings);                                                           // Dictionary<string, string>
WasiKeyValue.AddTo(imports, new Dictionary<string, WasiValues> { [""] = values });             // by the name that the program opens
new WasiLogging((level, context, line) => Debug.Log(context + ": " + line)).AddTo(imports);
ComponentInstance program = ComponentInstance.Start(services, file, plugins, imports);
if (values.HasChanged) PlayerPrefs.SetString("shop-plugin", values.Save());                    // now and then, not for each change
```

| File | Interface | Limits |
|---|---|---|
| [WasiConfig.cs](../plugins/components/host/WasiConfig.cs) | `wasi:config/store@0.2.0-rc.1` | the program only reads |
| [WasiKeyValue.cs](../plugins/components/host/WasiKeyValue.cs) | `wasi:keyvalue` `store`, `atomics` and `batch` `@0.2.0-draft2`, and `@0.2.0-draft` for programs of 2025 | keys, bytes, letters in a key; `IsReadOnly` |
| [WasiLogging.cs](../plugins/components/host/WasiLogging.cs) | `wasi:logging/logging@0.1.0-draft` | the least level, lines in a minute, letters in a line. More is dropped without an error |

A player can change what is on the device. Keep values that are worth something on your server.

## Strangers' components

- A wrong or damaged file ends in a `WasmTrap`, as with modules. `new ComponentFile(bytes, maxBytes: ...)` limits what the lists of a small file with millions of parts may take.
- `new Limits { Fuel = ..., Bytes = ... }` in a `Store` counts for all modules, tasks and handles of the components in it. Work that a value makes, such as a copy of a text, takes fuel too.
- **After an error nothing in that store runs any more**, because nobody knows in which state the component stopped. Give each stranger a store of its own; `Start` makes one.
- The same holds for an exception of your own function, which passes through the component unchanged. Only an `InvalidCastException` becomes a `WasmTrap`: a component can say that it gives `log` a number, and then `(string)c[0]` fails. Where it says `option`, a value can be `null`.
- `trap.Report()` counts from the module inside of the component. For [the line of the source](net.md#a-server-with-plugins-of-customers), give `addr2line` the `.wasm` from before `wasm-tools component new`.
- C# and components can call each other 62 times inside of each other with the usual `Limits.Nesting` of 250, and 12 times in a build with -O0, where it is 50: each time takes about 2 KB of the thread's stack. All components of a thread count together, also those with stores of their own.
- Types may stand in each other 100 deep, as in wasmtime.
- What the type of an export leaves out is not there, for C# and for other components.
- When a function of yours does work whose size the component chose, call `c.Spend(steps)`.

## What is not there

- A generator that makes C# classes of an interface. You write names and casts by hand.
- Saved states of components, and components that `tools/to-csharp` turned into C#.
- The parts of the proposal that are not in WASI 0.3: values as imports, shared memory, and the way for objects of garbage collection.
- `WASM_NO_PAUSE` together with `WASM_COMPONENTS` does not compile.

The official tests of the Component Model at commit `5a1a972d` pass, all 1,876 commands in 81 files, on .NET, Mono and il2cpp. `test/Components/run.sh` and `test/ComponentPrograms/run.sh` run them. The second one also runs the official tests of WASI, and ends with the names of those for 0.3 that it leaves out: one that is a server, and three for HTTP that `test/WasiHttp/run.sh` runs. [The research note](research/2026-12-26-components.md) has what else was tried.
