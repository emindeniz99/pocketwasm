# Plugins of Extism

[Extism](https://extism.org) has kits for plugins in Rust, Go, JavaScript, Python, C#, C, Zig, Haskell and AssemblyScript. A plugin has functions that take bytes and give bytes, and the same file runs in each program that has Extism. `Extism.cs` is one file that runs them here; `src` knows nothing of it. In Unity copy [Checks.cs](../../src/PocketWasm/Checks.cs) with it.

```csharp
var plugin = new ExtismPlugin(new Module(kernelFile), new Module(pluginFile), new Limits { Fuel = 50000000 });
plugin.Config["greeting"] = "Welcome";
plugin.Add("player", "l:l", c => plugin.New(PlayerName(plugin.Text(c.Long(0)))));   // a function of the game
string answer = plugin.Call("greet", "Ada");
```

- **The kernel** is a module of 3,474 bytes that Extism makes: [extism-runtime.wasm](https://github.com/extism/extism/blob/v1.42.0/runtime/src/extism-runtime.wasm), BSD-3-Clause. It holds the texts between plugin and game in a memory of its own. Ship it with the game or download it; it is not in this repository.
- **What a plugin reports as an error** is a `WasmTrap` of the kind `Exception` with its text, and `Code` is the number that it returned.
- **Many frames:** `Execution call = plugin.Begin("greet", bytes)`, run it, then `plugin.Answer(call.Result)`.
- **The network** is off. `Http` gets the request and answers now or some frames later.
- `plugin.Variables` is what the plugin keeps between calls. Save them with the game if it should remember.
- After a trap that is not such an error, such as the end of its fuel, make a new plugin: the old one stopped in the middle of its work.

## What it costs

`Extism.cs` adds 8 KB to a game with stripping level Minimal and 11 KB with High (ARM64, `-Os`, zipped, `bench/glue.sh`), beside the core with WASI, pausing and the parts that a plugin needs. The plugins of `test/Extism`, which count the words of a text of 5,000 words:

| Kit | File | Read it | Start and first call | 5,000 words | A small call | Memory |
|---|---:|---:|---:|---:|---:|---:|
| Rust | 102 KB | 1 ms | 5 ms | 9 ms | 0.02 ms | 2.4 MB |
| Go, built with TinyGo | 294 KB | 3 ms | 3 ms | 20 ms | 0.95 ms | 2.0 MB |
| JavaScript | 2,486 KB | 22 ms | 12 ms | 37 ms | 0.10 ms | 4.7 MB |
| Go | 2,908 KB | 62 ms | 30 ms | 19 ms | 0.01 ms | 9.3 MB |

IL2CPP for x64 with `-O3`, on a cloud machine that did other work at the same time, so take them as a rough size. A phone is slower, and none was tried.

Take Rust for a game: a file of a 25th of the size of the others, and ready in 6 ms. JavaScript brings QuickJS along.

`test/Extism/run.sh` builds these plugins with Extism's kits and runs them.
