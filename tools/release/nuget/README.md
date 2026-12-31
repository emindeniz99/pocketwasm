# PocketWasm

A small WebAssembly engine in safe C#, for .NET and Unity. It runs plugins in Rust, C and other languages, and scripts in JavaScript and Lua, with limits on steps and memory. No native code, no dependencies.

```csharp
using PocketWasm;

var imports = new Imports().Add("game", "say", "ii:", c => { Console.WriteLine(c.Text(0)); return 0; });
var limits = new Limits { Fuel = 5_000_000, Bytes = 4 << 20 };    // steps for each call, and bytes in all
var plugin = new Instance(new Module(File.ReadAllBytes("plugin.wasm")), imports, new Store(limits));
Console.WriteLine(plugin.Call("add", 2, 3));
```

- [From an empty folder to a plugin that answers requests](https://github.com/emindeniz99/pocketwasm/blob/main/docs/net.md)
- [Scripts as text](https://github.com/emindeniz99/pocketwasm/blob/main/docs/scripts.md): the engines `quickjs.wasm` and `lua.wasm` are files of [each release](https://github.com/emindeniz99/pocketwasm/releases)
- [Unity](https://github.com/emindeniz99/pocketwasm/blob/main/unity/README.md) takes the package `com.emindeniz99.pocketwasm` and not this one

**Versions 0.x can break your C#.** [What a version may change](https://github.com/emindeniz99/pocketwasm/blob/main/docs/new-version.md). MIT licence.
