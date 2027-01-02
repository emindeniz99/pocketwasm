# In a .NET program or server

From an empty folder to a plugin that answers requests. You need the .NET SDK 10 and Rust with `rustup target add wasm32-unknown-unknown`. Without Rust, begin with [a plugin that is ready](#a-plugin-that-is-ready).

There is no package yet, so your project refers to a clone of this repository. Say where it is, and then begin in an empty folder:

```sh
export WASM=~/pocketwasm      # your clone
```

## A plugin that is ready

```sh run
dotnet new console -o ready
dotnet add ready reference $WASM/src/PocketWasm/PocketWasm.csproj
```

The plugin stands in the text below. It says something through a function of yours, `say`, and has a function of its own, `add`:

```csharp ready/Program.cs
using System;
using PocketWasm;

// A plugin of 109 bytes. Yours is File.ReadAllBytes("plugin.wasm").
byte[] file = Convert.FromBase64String("AGFzbQEAAAABDAJgAn9/AGACf38BfwIMAQRnYW1lA3NheQAAAwIBAQUDAQABBxACBm1lbW9yeQIAA2FkZAABCg8BDQBBCEEVEAAgACABagsLGwEAQQgLFUhlbGxvIGZyb20gdGhlIHBsdWdpbg==");
var imports = new Imports().Add("game", "say", "ii:", c => { Console.WriteLine(c.Text(0)); return 0; });
var store = new Store(new Limits { Fuel = 5_000_000, Bytes = 4 << 20 });   // steps for each call, and bytes in all
var instance = new Instance(new Module(file), imports, store);
Console.WriteLine(instance.Call("add", 2, 3));
```

```sh run
dotnet run --project ready
```

```text
Hello from the plugin
5
```

`"ii:"` is the type of `say`: two whole numbers and no result. A text goes as two numbers, its place in the plugin's memory and its length, and `c.Text(0)` reads it.

## A first plugin

```sh run
dotnet new console -o hello
dotnet add hello reference $WASM/src/PocketWasm/PocketWasm.csproj
```

A module knows numbers and its own memory. So a text goes as two numbers: its place in that memory, and its length in bytes.

```rust hello/plugin.rs
#[link(wasm_import_module = "game")]
extern "C" { fn say(text: *const u8, length: usize); }

#[no_mangle]
pub extern "C" fn add(a: i32, b: i32) -> i32 {
    let text = format!("adding {a} and {b}");
    unsafe { say(text.as_ptr(), text.len()) }
    a + b
}
```

```csharp hello/Program.cs
using PocketWasm;

// "ii:" says: say takes two whole numbers and gives nothing. c.Text(0) reads the place from number 0 and the length from number 1.
var imports = new Imports().Add("game", "say", "ii:", c => { Console.WriteLine(c.Text(0)); return 0; });
var store = new Store(new Limits { Fuel = 5_000_000, Bytes = 4 << 20 });
var instance = new Instance(new Module(File.ReadAllBytes("plugin.wasm")), imports, store);
Console.WriteLine(instance.Call("add", 2, 3));
```

```sh run
cd hello
rustc --edition 2021 --target wasm32-unknown-unknown --crate-type cdylib -O -C strip=debuginfo plugin.rs
dotnet run
```

```text
adding 2 and 3
5
```

A `cdylib` is a library for others than Rust, here a `.wasm` file. [The same in C](../unity/first-plugin.md). [With Cargo, tests, and what each mistake looks like](rust-plugin.md).

**Always give limits.** `Fuel` is the number of steps for one call, and a step is about one instruction: a million take some milliseconds. Without limits an endless loop runs for ten billion steps, about half a minute.

## A program with a main

You have a whole program, in Rust, C, Go, Kotlin or another language, that prints and reads its arguments. Let its compiler make a file for WASI, the interface through which such a program reaches the system. In Rust that is one target, after `rustup target add wasm32-wasip1`:

```rust program/main.rs
fn main() {
    for name in std::env::args().skip(1) {
        println!("hello {name}");
    }
}
```

```sh run
cd ..
dotnet new console -o program
dotnet add program reference $WASM/src/PocketWasm/PocketWasm.csproj
rustc -O -C strip=symbols --target wasm32-wasip1 program/main.rs -o program/main.wasm
```

The class `Wasi` is the system that the program sees:

```csharp program/Program.cs
using System.Text;
using PocketWasm;

var module = new Module(File.ReadAllBytes("main.wasm"));
var wasi = new Wasi { Arguments = new[] { "main", "Ada" }, Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)) };
var program = new Instance(module, wasi.AddTo(new Imports(), module), new Store(new Limits { Fuel = 1_000_000_000, Bytes = 64 << 20 }));
int code = Wasi.Run(program);
Console.WriteLine("ends with " + code);
```

```sh run
cd program
dotnet run
```

```text
hello Ada
ends with 0
```

- **`Write` gets what the program prints.** Without it one line on the standard error says that nobody listens.
- **`strip=symbols` matters:** without it this small program is 2.2 MB, and with it 64 KB.
- **Other languages:** C and C++ with [wasi-sdk](https://github.com/WebAssembly/wasi-sdk), Go with `GOOS=wasip1 GOARCH=wasm`, Kotlin with the target `wasmWasi`. The C# is the same. [What each needs of the engine](languages.md#the-numbers): Kotlin wants garbage collection, exceptions and SIMD, which a plain build has.
- **A program that opens files** ends in an error of its own here, such as `No such file or directory`, also when it wants to make one: the class `Wasi` gives no files. Give it a folder with [plugins/wasi](../plugins/wasi/README.md).
- **`unknown import: ...`** with another module than `wasi_snapshot_preview1` is a function that your game has to give, as `say` above. `module.ImportNames` lists them all.

## A server with plugins of customers

```sh run
cd ..
dotnet new web -o server
dotnet add server reference $WASM/src/PocketWasm/PocketWasm.csproj
```

The plugin takes a text and gives one, and writes to your log. It needs a function that makes room in its memory, here `make`:

```rust server/shout.rs
use std::alloc::{alloc, dealloc, Layout};

#[link(wasm_import_module = "host")]
extern "C" { fn log(text: *const u8, length: usize); }

#[no_mangle]
pub extern "C" fn make(length: usize) -> *mut u8 { unsafe { alloc(Layout::from_size_align(length.max(1), 1).unwrap()) } }

/// Gives the place and the length of the answer in one number of 64 bits.
#[no_mangle]
pub unsafe extern "C" fn run(at: *mut u8, length: usize) -> u64 {
    let text = String::from_utf8_lossy(std::slice::from_raw_parts(at, length)).into_owned();
    dealloc(at, Layout::from_size_align(length.max(1), 1).unwrap());
    let line = format!("got {} bytes", length);
    log(line.as_ptr(), line.len());
    if text == "forever" { loop { std::hint::black_box(0); } }
    let answer = text.to_uppercase().into_bytes().leak();
    (answer.as_ptr() as u64) << 32 | answer.len() as u64
}
```

```csharp server/Program.cs
using System.Text;
using PocketWasm;

// Read and checked once, here and not in a request. All requests may use the same module at the same time.
Customer Read(string name, string file) => new(name, new Module(File.ReadAllBytes(file)) { Name = name }, new SemaphoreSlim(1));
var customers = new[] { Read("ada", "shout.wasm"), Read("bob", "shout.wasm") }.ToDictionary(c => c.Name);

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1 << 20);
var app = builder.Build();
app.MapPost("/{name}", async (string name, HttpContext http) =>
{
    if (!customers.TryGetValue(name, out Customer? customer)) return Results.NotFound();
    // One call at a time for each customer: a plugin without end holds up nobody else.
    if (!await customer.Turn.WaitAsync(2000)) return Results.StatusCode(429);
    try { return Results.Text(await Run(customer, await new StreamReader(http.Request.Body).ReadToEndAsync(), http.RequestAborted)); }
    catch (WasmTrap trap)
    {
        app.Logger.LogWarning("{Plugin}: {Report}", name, trap.Report());
        return Results.Text(trap.Kind + ": " + trap.Message, statusCode: 422);
    }
    finally { customer.Turn.Release(); }
});
app.Run();

// A store for each request: only one thread at a time may use it, and nothing of one request stays for the next.
async Task<string> Run(Customer customer, string text, CancellationToken gone)
{
    int lines = 0;
    var imports = new Imports().Add("host", "log", "ii:", c =>
    {
        // What a plugin says is a stranger's text, and it can say much.
        if (++lines <= 20 && c.Int(1) <= 500) app.Logger.LogInformation("{Plugin} says {Text}", customer.Name, c.Text(0));
        return 0;
    });
    var instance = new Instance(customer.Plugin, imports, new Store(new Limits { Fuel = 5_000_000, Bytes = 16 << 20 }));
    if (instance.Memory == null) throw new WasmTrap(TrapKind.Unlinkable, "the plugin exports no memory");
    byte[] bytes = Encoding.UTF8.GetBytes(text);
    int at = (int)instance.Call("make", bytes.Length);
    instance.Memory.Write(at, bytes);
    // In slices, so that a long plugin takes turns with other work. Fuel holds for make and not for all slices together,
    // so this loop looks at Steps. 100 million are about a quarter of a second.
    Execution call = instance.Begin("run", at, bytes.Length);
    while (!call.Run(1_000_000))
    {
        if (call.Steps > 100_000_000 || gone.IsCancellationRequested) { call.Stop(); throw new WasmTrap(TrapKind.Limit, "out of steps"); }
        await Task.Yield();
    }
    return instance.Memory.Text((int)(call.Result >> 32), (int)call.Result);
}

record Customer(string Name, Module Plugin, SemaphoreSlim Turn);
```

```sh run server
cd server
rustc --edition 2021 --target wasm32-unknown-unknown --crate-type cdylib -O -C strip=debuginfo shout.rs
dotnet run --urls http://127.0.0.1:5198
```

```sh run client
curl -s -d hello http://127.0.0.1:5198/ada
curl -s -d forever http://127.0.0.1:5198/ada
```

```text
HELLO
Limit: out of steps
```

**What it holds a customer to:** 1 MB for a request, one call at a time, 100 million steps, 16 MB of memory, 20 lines in the log, and the end of the call when the client goes away. What is yours to do:

- **All customers together** can take the number of customers times 16 MB, when all call at once. If that is too much, let a second `SemaphoreSlim` hold the calls of all.
- **To switch a customer off,** take them out of the dictionary, or put a `Customer` with another module in; use a `ConcurrentDictionary` then. A call that runs keeps the module that it began with. Count the traps of a customer, if one that always fails is to go by itself.
- **A plugin that asks servers** needs the class `WasiHttp`, which is not in this program. Write a list into `HttpRules.Hosts` then: at first it is `"*"`, and a customer could ask what only your own network should reach. And numbers, for at first there are none: `RequestsAtOnce = 4, RequestsInMinute = 30, BytesSent = 16000, BytesReceived = 1000000, BytesHeld = 4000000`.
- **Read a plugin when it is uploaded:** `new Module(file)` throws a `WasmTrap` for a wrong one. A file made for it can take 44 times its size in memory, so limit the size, and what it may take: `new Module(file, true, 16 << 20)`.
- **A function that waits,** for a database say: `Pending later = c.Later();` in the function, `later.Done(result)` from any thread, and in the loop `if (call.IsWaiting) await Task.Delay(1); else await Task.Yield();`. [More](use.md#calls-over-many-frames)

**What a plugin costs,** on .NET 10, Linux x64 with 4 cores, for `shout.wasm` (32 KB) and for QuickJS (660 KB):

| | `shout` | QuickJS |
|---|---:|---:|
| reading the file, once | 0.9 ms | 6 ms |
| a new instance with its store | 0.02 ms, 120 KB | 0.4 ms, 460 KB |

The four cores made 20,500 calls of `shout` in a second, each with a new store. Registers and places for calls begin small and grow up to `Limits.Registers` and `Limits.Depth`; what is more than at first counts against `Limits.Bytes`. [The program that measured](research/2026-12-26-a-stranger-follows-the-guides/cost.cs) takes your module too.

**In one process** a hole in the engine would reach the other customers and your secrets. [What is shown and what is not](security-check.md). A process or container for each customer, with the limits of the system, does not depend on that.

- **Threads:** share a `Module` or a `ComponentFile`. Never share a `Store` or an `Instance`.
- **A server behind a game** has [seven things to do](../tools/scripts/docs/your-server.md): who asks, each reward once, its own clock.
- **Plugins from outside:** `Loader` keeps them in a folder and takes only files that you accept, such as by their SHA-256. For one that you do not accept, `Keep` throws a `WasmTrap`. [More](use.md#modules-from-a-server), and [how to change to a new version](new-version.md) while the old one still runs.

  ```csharp
  using System.Security.Cryptography;

  Directory.CreateDirectory("plugins");
  var loader = new Loader("plugins", (name, version, file) => Convert.ToHexString(SHA256.HashData(file)) == hashes[name]);
  Module plugin = loader.Find("shout", 3) ?? loader.Keep("shout", 3, await http.GetByteArrayAsync(address));
  ```
- **Where it broke:** `trap.Report()` names the functions, `at run (shout:wasm-function[5]:0x567)`. For Rust, build once more with `-g` in place of `-C strip=debuginfo` and keep that file: `wasm-tools addr2line shout-g.wasm 0x567` says the line. The numbers are the same in both, so ship the small one. In C it is `-g` too. `tools/where.mjs` does it for compilers that write a source map, such as AssemblyScript.
- **A plugin that gets no more memory** ends in `Trap: unreachable, after Limits.Bytes allowed no more memory`: Rust gives up that way. Raise `Bytes`, or look for what the plugin keeps.

## More than numbers, and other parts

- **Texts, lists and records without counting bytes:** [components](components.md). Refer to `src/PocketWasm.Components/PocketWasm.Components.csproj` in place of `PocketWasm.csproj`.
- **Programs with files:** [plugins/wasi](../plugins/wasi/README.md). `Services.Start` takes `Limits` too, and the folder has to be there before. .NET has all of it; in Unity it is the tick *Files for programs*.
- **A part that a page calls a define or a tick**, such as `WASM_SIGNATURES`, belongs to the engine and not to your project. Write it into the reference:

  ```xml
  <ProjectReference Include="$(WASM)/src/PocketWasm/PocketWasm.csproj" AdditionalProperties="Ticks=WASM_SIGNATURES" />
  ```

  Several stand with `%3B` between them. A file that you copy from `plugins` and that begins with `#if WASM_...` needs the same name in `DefineConstants` of your project.
