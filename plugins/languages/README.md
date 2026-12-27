# What other languages want of their host

Most languages make programs for WASI, and those run with the class `Wasi` or [plugins/wasi](../wasi/README.md) and nothing from here. Some want functions of their own, because they were made for JavaScript. Each file here gives them to one language. Copy those that your game needs, and in Unity [Checks.cs](../../src/WasmCore/Checks.cs) with them, once: [why](../../unity/settings.md#webgl). Nothing in `src` knows them.

| File | For | With |
|---|---|---|
| `AssemblyScript.cs` | AssemblyScript: `abort`, `trace`, `seed`, `console` | `Numbers.cs` |
| `Dart.cs` | Dart, `dart compile wasm --standalone`: texts, numbers, futures and timers | `Bridge.cs`, `JsStrings.cs`, `Numbers.cs`, `Calls.cs` |
| `TeaVm.cs` | Java, TeaVM's target `WEBASSEMBLY_GC` | `Bridge.cs`, `JsStrings.cs`, `Calls.cs` |
| `Emscripten.cs` | C and C++ of Emscripten: `setjmp` and exceptions that were made without WebAssembly's, the clock | `Calls.cs` |
| `MoonBit.cs` | MoonBit's target `wasm-gc`: `println` | |
| `SideModules.cs` | C, C++ and Rust: libraries (`-shared`, Emscripten's `SIDE_MODULE`) that a running program takes in, such as the grammars of tree-sitter | `Calls.cs` |
| `JsStrings.cs` | each language that takes its texts from JavaScript, `wasm:js-string` | `Bridge.cs` |

```csharp
var dart = new Dart(new Limits { Fuel = 100000000 }) { Print = line => Debug.Log(line) };
var module = new Module(file);
var program = new Instance(module, dart.AddTo(new Imports(), module), dart.Store);
dart.Run(program);
if (dart.IsWaiting) dart.Update();   // in each frame: timers and futures
```

- **Your own functions come beside them.** A Dart program says `@pragma('wasm:import', 'game.spawn')` and is compiled with `-E--enable-experimental-wasm-interop`, a Java class `@Import(module = "game", name = "spawn")`, C an `import_module` attribute, and the game `imports.Add("game", "spawn", "i:", c => ...)`.
- **Texts of Dart and Java are in the memory of C#.** `Limits.Bytes` does not count them. Each character costs eight steps of `Limits.Fuel`, and a text has at most 16 million of them.
- `Dart.cs` has no `RegExp`, `Expando`, `WeakReference`, `Finalizer` or time zones. A call of one ends in a `WasmTrap` that names it.
- **Texts of numbers** are those of JavaScript, digit by digit, also where Unity's own are not. `double.Parse` of Unity is wrong in the last bit for one of 700 long texts, and `Dart.cs` uses it, so such a number can be read or written with another last digit in a game than on .NET.
- **In a small app** `Dart.cs`, `TeaVm.cs` and `MoonBit.cs` run modules that [tools/lower](../../tools/lower/README.md) translated. The core has `WASM_LOWERED` then, and no garbage collection. [The way from the source to the call](../../docs/languages.md#from-the-source-to-a-call-in-the-game).
- `bridge.wat` is a module of 300 bytes that reads the arrays of other modules for C#; `hold.wat` is the one for a small app. `build.sh` puts both into `Bridge.cs`.

What each adds to a game that already runs WASI modules, zipped, ARM64, `-Os` (`bench/glue.sh`), with the files that it needs:

| | Minimal | High |
|---|---:|---:|
| `MoonBit.cs` | 0.7 KB | 0.5 KB |
| `AssemblyScript.cs` | 10 KB | 12 KB |
| `SideModules.cs` | 8 KB | 12 KB |
| `Emscripten.cs` | 7 KB | 13 KB |
| `TeaVm.cs` | 13 KB | 17 KB |
| `Dart.cs` | 32 KB | 40 KB |

High is more than Minimal, probably because High takes more out of the game without them, which these files bring back.

`test/Languages/run.sh` builds one program in each language and runs it here; `test/Languages/run.sh hostile` calls each function with wrong types and values.
