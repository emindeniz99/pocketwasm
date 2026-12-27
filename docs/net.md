# In a .NET program or server

From an empty folder to a plugin that answers requests. You need the .NET SDK 10 and Rust with `rustup target add wasm32-unknown-unknown wasm32-wasip1`. There is no package yet, so your project refers to a clone of this repository:

```sh
export WASM=~/csharp-wasm-core      # your clone
```

## A first plugin

```sh run
dotnet new console -o hello
dotnet add hello reference $WASM/src/WasmCore/WasmCore.csproj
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
using WasmCore;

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

A `cdylib` is a library for others than Rust, here a `.wasm` file. [The same in C](../unity/README.md#your-first-plugin).

**Always give limits.** `Fuel` is the number of steps for one call, and a step is about one instruction: a million take some milliseconds. Without limits an endless loop runs for ten billion steps, about half a minute.

## A program with a main

A program that prints, or that a compiler made with its library, asks for functions with the name `wasi_snapshot_preview1`. Without them it ends in `unknown import: wasi_snapshot_preview1.fd_write`. The class `Wasi` gives them: arguments, the clock, random numbers and what the program prints.

```sh run
cd ..
dotnet new console -o program
dotnet add program reference $WASM/src/WasmCore/WasmCore.csproj
```

```rust program/greet.rs
fn main() {
    println!("hello {}", std::env::args().nth(1).unwrap());
}
```

```csharp program/Program.cs
using System.Text;
using WasmCore;

var module = new Module(File.ReadAllBytes("greet.wasm"));
// Without Write you do not see what the program prints, and no error either.
var wasi = new Wasi { Arguments = new[] { "greet", "Ada" }, Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)) };
// Functions of your own go into the same Imports, with Add.
Imports imports = wasi.AddTo(new Imports(), module);
var instance = new Instance(module, imports, new Store(new Limits { Fuel = 50_000_000, Bytes = 16 << 20 }));
Console.WriteLine("ended with " + Wasi.Run(instance));
```

```sh run
cd program
rustc --edition 2021 --target wasm32-wasip1 -O -C strip=symbols greet.rs
dotnet run
```

```text
hello Ada
ended with 0
```

- **`strip=symbols` matters:** without it a small program in Rust is 2.2 MB, and with it 80 KB. `strip=debuginfo` keeps the names of the functions for errors, at 104 KB.
- **A module of Kotlin** and others can have a `main` and functions of its own. Call `Wasi.Run(instance)` once, and then `instance.Call("price", 3)`.
- **Files** need [plugins/wasi](../plugins/wasi/README.md) in place of `Wasi`. With `Wasi` alone the program finds none.

## A server with plugins of customers

```sh run
cd ..
dotnet new web -o server
dotnet add server reference $WASM/src/WasmCore/WasmCore.csproj
```

The plugin takes a text and gives one. It needs a function that makes room in its memory, here `make`:

```rust server/shout.rs
use std::alloc::{alloc, dealloc, Layout};

#[no_mangle]
pub extern "C" fn make(length: usize) -> *mut u8 { unsafe { alloc(Layout::from_size_align(length.max(1), 1).unwrap()) } }

/// Gives the place and the length of the answer in one number of 64 bits.
#[no_mangle]
pub unsafe extern "C" fn run(at: *mut u8, length: usize) -> u64 {
    let text = String::from_utf8_lossy(std::slice::from_raw_parts(at, length)).into_owned();
    dealloc(at, Layout::from_size_align(length.max(1), 1).unwrap());
    if text == "forever" { loop { std::hint::black_box(0); } }
    let answer = text.to_uppercase().into_bytes().leak();
    (answer.as_ptr() as u64) << 32 | answer.len() as u64
}
```

```csharp server/Program.cs
using System.Text;
using WasmCore;

// Read and checked once. All requests may use the same module at the same time.
var shout = new Module(File.ReadAllBytes("shout.wasm")) { Name = "shout" };
// One customer cannot take all processors.
var turns = new SemaphoreSlim(2);

var app = WebApplication.Create(args);
app.MapPost("/shout", async (HttpRequest request) =>
{
    string text = await new StreamReader(request.Body).ReadToEndAsync();
    await turns.WaitAsync();
    try { return Results.Text(await Run(shout, text)); }
    catch (WasmTrap trap)
    {
        app.Logger.LogWarning("{Plugin}: {Report}", shout.Name, trap.Report());
        return Results.Text(trap.Kind + ": " + trap.Message, statusCode: 422);
    }
    // The function of the plugin takes more or fewer arguments. One that is not there is a WasmTrap.
    catch (ArgumentException wrong) { return Results.Text(wrong.Message, statusCode: 422); }
    finally { turns.Release(); }
});
app.Run();

// A store for each request: only one thread at a time may use it, and nothing of one customer stays for the next.
static async Task<string> Run(Module module, string text)
{
    var instance = new Instance(module, new Imports(), new Store(new Limits { Fuel = 5_000_000, Bytes = 16 << 20 }));
    if (instance.Memory == null) throw new WasmTrap(TrapKind.Unlinkable, "the plugin exports no memory");
    byte[] bytes = Encoding.UTF8.GetBytes(text);
    int at = (int)instance.Call("make", bytes.Length);
    instance.Memory.Write(at, bytes);
    // In slices, so that long plugins take turns and hold up no short one. Fuel holds for make, and not for all slices together: this loop
    // counts them. 100 million steps are about half a second.
    Execution call = instance.Begin("run", at, bytes.Length);
    for (int slice = 1; !call.Run(1_000_000); slice++)
    {
        if (slice == 100) { call.Stop(); throw new WasmTrap(TrapKind.Limit, "out of steps"); }
        await Task.Yield();
    }
    return instance.Memory.Text((int)(call.Result >> 32), (int)call.Result);
}
```

```sh run server
cd server
rustc --edition 2021 --target wasm32-unknown-unknown --crate-type cdylib -O -C strip=debuginfo shout.rs
dotnet run --urls http://127.0.0.1:5198
```

```sh run client
curl -s -d hello http://127.0.0.1:5198/shout
curl -s -d forever http://127.0.0.1:5198/shout
```

```text
HELLO
Limit: out of steps
```

- **Threads:** share a `Module` or a `ComponentFile`. Never share a `Store` or an `Instance`.
- **Plugins from outside:** `Loader` keeps them in a folder and takes only files that you accept, such as by their SHA-256. For one that you do not accept, `Keep` throws a `WasmTrap`. [More](../README.md#modules-from-a-server).

  ```csharp
  using System.Security.Cryptography;

  Directory.CreateDirectory("plugins");
  var loader = new Loader("plugins", (name, version, file) => Convert.ToHexString(SHA256.HashData(file)) == hashes[name]);
  Module plugin = loader.Find("shout", 3) ?? loader.Keep("shout", 3, await http.GetByteArrayAsync(address));
  ```
- **Where it broke:** `trap.Report()` names the functions, `at run (shout:wasm-function[5]:0x567)`. For Rust, build once more with `-g` in place of `-C strip=debuginfo` and keep that file: `wasm-tools addr2line shout-g.wasm 0x567` says the line. The numbers are the same in both, so ship the small one. In C it is `-g` too. `tools/where.mjs` does it for compilers that write a source map, such as AssemblyScript.
- **A plugin that gets no more memory** often says only `Trap: unreachable`: Rust ends that way when `Bytes` is reached.

## More than numbers, and other parts

- **Texts, lists and records without counting bytes:** [components](components.md). Refer to `src/WasmCore.Components/WasmCore.Components.csproj` in place of `WasmCore.csproj`.
- **Programs with files:** [plugins/wasi](../plugins/wasi/README.md). `Services.Start` takes `Limits` too, and the folder has to be there before.
- **A part that a page calls a define or a tick**, such as `WASM_SIGNATURES`, belongs to the engine and not to your project. Write it into the reference:

  ```xml
  <ProjectReference Include="$(WASM)/src/WasmCore/WasmCore.csproj" AdditionalProperties="Ticks=WASM_SIGNATURES" />
  ```

  Several stand with `%3B` between them. A file that you copy from `plugins` and that begins with `#if WASM_...` needs the same name in `DefineConstants` of your project.
