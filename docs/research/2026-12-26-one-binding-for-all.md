# One class in C# for every guest

2026-12-26. The question: xLua and moonsharp have helpers in C# that make bindings easy. What do we have, by which schema do host and guest talk, and what changes when somebody takes Lua in place of JavaScript?

**Answer before this work:** four ways, each by hand, and none for Lua. **Answer now:** you write one class and mark it with `[Guest]`. A source generator makes the rest while the game compiles. The schema for compiled plugins is WIT, the interface language of the Component Model. All script engines share one small protocol, so Lua and JavaScript see the same functions with the same names. [docs/guests.md](../guests.md) says how to use it.

## What you write

**In C#**, once:

```csharp
[Guest("game")]
public sealed partial class Game
{
    public double Gold { get; private set; } = 100;
    [GuestCanFail] public void Pay(double price) { /* throws when there is too little gold */ }
    public Offer[] Offers() { /* ... */ }
    public Hero Find(string name) { /* ... */ }
    public Task<int?> Ask(string text, string[] buttons) { /* a window of the game */ }
}

[Guest] public partial struct Offer { public string Name; public double Price; }          // a struct is copied
[Guest] public sealed partial class Hero { public int Hp { get; } public void Hit(int damage) { /* ... */ } }   // a class stays in C#
```

**In the guest:**

| JavaScript, with QuickJS | Lua |
|---|---|
| `for (const o of game.offers())`<br>`  if (o.price <= game.gold) game.pay(o.price);`<br>`game.find("Ada").hit(5);`<br>`const n = await game.ask("Buy?", ["yes", "no"]);` | `for _, o in ipairs(game.offers()) do`<br>`  if o.price <= game.gold then game.pay(o.price) end`<br>`end`<br>`game.find("Ada"):hit(5)`<br>`local n = game.ask("Buy?", {"yes", "no"})` |

```rust
wit_bindgen::generate!({ path: "game.wit", world: "guest" });
use guest::game::game;

for o in game::offers() { if o.price <= game::gold() { game::pay(o.price)?; } }
game::find("Ada").hit(5);
let n: Option<i32> = game::ask("Buy?", &["yes".into(), "no".into()]);
```

**To give it to a guest:**

```csharp
var game = new Game();
var plugin = new Instance(module, game.AddTo(new Imports()));   // Rust, C, C++, Go

var scripts = new ScriptHost().Give(game);                         // QuickJS, Lua and other engines
scripts.First(new Instance(engine, scripts.AddTo(imports)));
scripts.Run(File.ReadAllText("shop.lua"), "shop.lua");
```

An answer that comes later is a `Task` in C#. JavaScript has `await` for it. In Lua and in Rust the line waits by itself.

## What others do

[R]: read on 2026-12-26 at the link. [K]: known from their source, not read again.

| | How C# reaches the script | What we take | What we leave |
|---|---|---|---|
| [xLua](https://github.com/Tencent/xLua/blob/master/Assets/XLua/Doc/configure.md) | `[LuaCallCSharp]` on a type or in a list: a menu writes wrappers in C#. Without them xLua uses reflection, and a stripped build can miss members [R]. An object is a userdata with a number, and `__gc` gives the number back [K]. `[GCOptimize]` passes structs without garbage [R] | wrappers written before the build, numbers for objects, structs by value | the second path by reflection: it hides a missing wrapper until a phone finds it |
| [moonsharp](https://www.moonsharp.org/objects.html) | `UserData.RegisterType<T>()`: a descriptor for each type, by reflection, or [written before the build](https://www.moonsharp.org/hardwire.html) with a tool. All public members are visible unless an attribute hides them. Automatic registration of every type exists, and the page itself calls it dangerous [R] | you name each type | the table of types for the whole process, reflection |
| csharp-js-engine, not public yet | `[JsExport]` on a class: a source generator writes a class for each type and the `.d.ts` | the generator for Roslyn 3.8, the rules for names, "a struct is a copy", a warning for each member that cannot cross | its generated code: that writes into values of its own engine, and a module has bytes |
| [Extism](https://extism.org/docs/concepts/memory) | one block of bytes in, one block out; host functions pass offsets. A schema in JSON, [XTP](https://docs.xtp.dylibso.com/docs/concepts/xtp-schema), names the types and generates code [R] | one block for each call | JSON as the format, see below |
| [wasm-bindgen](https://rustwasm.github.io/docs/wasm-bindgen/contributing/design/js-objects-in-rust.html) | an object of JavaScript stays in a list, and Rust has its number. Dropping it calls an import that frees the place [R] | the same for objects of C# | |
| WIT and [wit-bindgen](https://github.com/bytecodealliance/wit-bindgen) | a file names the functions and types; the layout in memory is a standard. Generators for guests in Rust, C, C++, C#, Go, D, Zig, MoonBit [R] | the file and the layout, for all compiled guests | |
| [Hako](https://github.com/6over3/hako) | QuickJS as WebAssembly for .NET, `[JSClass]` with a source generator, no reflection [R]. Unity is not mentioned | proof that a generator fits here | it speaks to QuickJS alone |
| [Javy](https://github.com/bytecodealliance/javy) | a script is a program: JSON through stdin and stdout [R] | | no calls while a script runs |

Nobody of these has one class for compiled plugins and script engines together. WIT comes near: it has script languages too, but each script then becomes a component with the whole engine in it ([11 MB for JavaScript](../components.md)).

## Compiled guests: WIT and its layout

The generator writes two things of the class: the functions as `Imports`, and the text of a `.wit` file. The functions take their arguments the way the [canonical ABI](https://github.com/WebAssembly/component-model/blob/main/design/mvp/CanonicalABI.md) lays them out. So wit-bindgen makes the guest's side, and the result runs as a plain module without `WASM_COMPONENTS`. The same file with `wasm-tools component new` is a component.

| C# | WIT | |
|---|---|---|
| `bool`, `byte` to `ulong`, `float`, `double`, `string` | `bool`, `u8` to `s64`, `f32`, `f64`, `string` | |
| `T[]`, `List<T>` | `list<T>` | |
| `T?`, and `string?` or `Hero?` where nullable annotations are on | `option<T>` | without the annotation, a null for a compiled guest is an exception |
| a struct with `[Guest]` | `record` | copied |
| an `enum` | `enum` | a number that has no name ends in a trap |
| a class with `[Guest]` | `resource` | a number for the guest, the object stays in C# |
| `Task<T>`, `Task` | the plain `T` | the module waits: start the call with `Begin` |
| `[GuestCanFail]` | `result<T, string>` | without it an exception of C# passes through the module to the game, as in the whole core |

## Script engines: one protocol

A script engine needs four things: call a member, get an answer, let go of an object, and hear of an answer that comes later. The parts that differ are how a value is written down, and who takes it apart.

| | Handles | JSON | Packed bytes |
|---|---|---|---|
| What crosses | the number of a value in the engine; C# asks for type and content with several calls | one text | one block: a byte for the type, then the content |
| Engine's side | nothing, when it exports such functions as quickjs-wasi does. Lua and Python have other ones, so C# needs a file for each engine | QuickJS has it. Lua needs a reader and a writer | a header in C that all engines share, and a file for each |
| C# side | new for each engine | reader and writer of JSON | reader and writer of bytes |
| A list of ten records | some 60 calls between C# and module | one | one |
| Whole numbers of 64 bits, bytes, NaN, objects | yes | needs rules on top | yes |

**We choose packed bytes.** The sample [two-engines](../../samples/two-engines) works with handles. [The measurements](#measured) confirm the choice.

**QuickJS stays as npm has it.** `quickjs-wasi` exports the C functions of QuickJS. So our file in C becomes a module of a few KB that imports them, and `wasm-merge` of Binaryen makes one file of the two. Nobody compiles QuickJS. One file also keeps saved states, signatures and `WasmBehaviour` as they are, which two instances side by side would not.

**Lua** has no such package for 5.5. We compile lua.org's source with the same header.

## Objects of C#, and guests that lie

- A guest holds a number. C# keeps a list of objects for each guest, and the number is a place in it. A guest can only reach objects that it was given and has not let go of. Each use compares the type.
- When a script forgets an object, its engine's collector tells C#. C# may send the same object again at that moment. So C# counts how often it sent each one, and the engine says how many it got when it lets go. When the list is full, C# asks the engine to collect, and then the call fails with an error for the script.
- Only members of classes with `[Guest]` exist for a guest. A member whose type cannot cross is a warning while you compile.
- Lengths, counts and places from a guest are checked, take fuel, and count against a limit for one call.

## The same class for csharp-js-engine

**One class can have both attributes today**, and each generator writes its own half:

```csharp
[Guest("game"), JsExport] public sealed partial class Game { /* ... */ }
```

We tried this with the class of `samples/one-game` in copies of both projects, on .NET. Properties, an exception, an object, a list of texts and a `Task` worked in a script of that engine, with the same names. Three things differ:

| | `[Guest]` | `[JsExport]` |
|---|---|---|
| a struct with a text or an enum in it | a copy | an error of the generator: only fields that are numbers. So `Offer` and `Offers()` stay away from its scripts |
| an enum | its name, `"rare"` | a number |
| `long` above 2^53 | bigint | an error |

**Proposal for that project**, in this order. Nothing was changed there.

1. Its generator treats `PocketWasm.GuestAttribute` as `[JsExport]` and `GuestHiddenAttribute` as `[JsHidden]`, found by their names. Then neither project refers to the other. Its look for an attribute on a type goes through `Types.Attribute`.
2. A struct with fields of any exported kind becomes a plain object, member by member. Structs of numbers keep their fast way.
3. For classes with `[Guest]`, an enum crosses as its name. A game that moves from one engine to the other then keeps its scripts and its `.d.ts`.

The other way needs no change over there: a file in C# that speaks our packed bytes, as `quickjs.c` does. We advise against it. That engine calls C# in 39 ns, and packing the values would take that away.

## Order of work

1. Compiled guests: attribute, generator, `.wit`. Verified with Rust, C, C++ and Go from wit-bindgen, and a module that lies.
2. The protocol with QuickJS, then Lua. `samples/one-game` runs `shop.js` and `shop.lua` on one class.
3. `.d.ts` and annotations for LuaLS.
4. Objects as numbers.
5. Measured as IL2CPP code: KB, time and garbage of a call.

All five are done.

## Measured

**Time and garbage.** `bench/guests.sh`: IL2CPP code for Linux x64, `-O3`, stripping High, Unity 6000.0.85f1, the best of 20 rounds of 500 calls in 3 processes. Each time has the loop of the guest around the call in it. The bytes are those that .NET allocates for a call; IL2CPP has no exact counter.

| One call | Plugin in C | QuickJS | Lua |
|---|---:|---:|---:|
| a number there and back | 65 ns, 0 B | 3.9 µs, 0 B | 2.9 µs, 0 B |
| a text there and back, "hello world" | 0.43 µs, 48 B | 8.1 µs, 48 B | 3.6 µs, 48 B |
| a list of ten records from C# | 2.9 µs, 0 B | 143 µs, 0 B | 97 µs, 0 B |
| a list of ten records to C# | 1.6 µs, 664 B | 114 µs, 664 B | 53 µs, 664 B |
| read a property | 60 ns, 0 B | 3.1 µs, 0 B | 1.8 µs, 0 B |
| C# calls a function of the script | | 3.2 µs, 24 B | 11 µs, 24 B |

48 bytes are the text itself, 664 the array and its ten texts. Nothing comes on top.

**The three ways for scripts**, with the same calls in QuickJS:

| | Packed bytes | JSON | Handles |
|---|---:|---:|---:|
| a number | 3.9 µs, 0 B | 76 µs, 176 B | 5.2 µs, 0 B |
| a text | 8.1 µs, 48 B | 75 µs, 256 B | 8.1 µs, 48 B |
| ten records from C# | 143 µs, 0 B | 593 µs, 2,712 B | 262 µs, 264 B |
| ten records to C# | 114 µs, 664 B | 975 µs, 3,496 B | 68 µs, 664 B |

The choice stands. Handles win one row: when C# reads a list of a script. They need a C# file for each engine, and packed bytes do not. JSON loses each row.

**Beside others.** These figures were measured by other projects of this repository, with other calls and other loops, so compare the powers of ten and no more.

| | Call with numbers | Text | Where from |
|---|---:|---:|---|
| this, plugin in C | 65 ns | 430 ns | above |
| csharp-js-engine | 39 ns | 35 ns | its README, IL2CPP x64 |
| MoonSharp | 104 ns | 87 ns | the same table |
| xLua | 424 ns, three floats, from C# | | a measurement of our own, not public |
| this, Lua | 2.9 µs | 3.6 µs | above |
| this, QuickJS | 3.9 µs | 8.1 µs | above |

A plugin calls the game as fast as MoonSharp does. A script engine inside of WebAssembly is interpreted twice, and calls the game 30 to 40 times as slowly as MoonSharp. That is enough for a few hundred calls in a frame. Take csharp-js-engine, which is not public yet, when scripts call the game in tight loops.

**Size in the app.** `bench/guest-size.sh`: a game that runs a module already, with a class of four methods, a struct, an object and a `Task`, less the same game that gives the class to nobody. ARM64, `-Os`, bytes zipped, program and metadata. "Each class more" has two properties, a field and four methods. The code of the game stays whole in this program, as in Unity below the stripping level High.

| | High | each class more | Minimal | each class more |
|---|---:|---:|---:|---:|
| for plugins alone, `WASM_NO_GUEST_SCRIPTS` | 15,515 | 325 | 16,171 | 158 |
| for scripts alone, `WASM_NO_GUEST_PLUGINS` | 36,125 | 665 | 32,994 | 575 |
| for both | 47,245 | 1,109 | 44,488 | 1,042 |
| without the define `WASM_GUESTS` | 0 | 0 | 0 | 0 |

The half for scripts has more to do: it reads values of any kind, says what is wrong with each argument, counts objects, and goes back after a stopped script. Both halves have the repairs of [the attack](2026-12-26-attacks-on-the-guests.md) in them, which brought 1.6 KB for plugins and 3.6 for scripts at High. Taking any `IDictionary` from the game was another 1 KB, because .NET's enumerator comes with it. So a script takes a `Dictionary<string, object>` and no other one.

**The engines** as files, zipped: QuickJS 279 KB, 303 as published on npm, because `join.mjs` leaves out what nobody calls. Our bridge in it has 19 KB, not zipped. Lua 107 KB, or 96 with `-Os`.

## What went wrong on the way

- **Two collectors.** C# wrote an object into an answer while Lua let go of an older reference to it, so the script got a dead number. Counting on both sides solved it.
- **WIT has one list of names for types and functions.** A property `Item Item` is legal in C# and an error there. Such a type is `item-object` in the file.
- **One lambda for each member** was the obvious code. It made a class for plugins four times as large as the same class for scripts, which have one `switch`.
- **Unity's package has a namespace `PocketWasm.Scripts`**, so our first name for `ScriptHost` did not compile there. Only the package's own check found it.

**Later:** [other formats, old games with new plugins, and the other direction](2026-12-27-ways-to-pass-values.md).

## Not done

- Python. Its engine needs a file like `lua.c`; C# is ready.
- Phones, and the Unity editor itself. Unity's compiler, linker and il2cpp took the code; Mono 6 of Ubuntu ran the tests.
- Delegates, events and dictionaries as arguments.
- `ComponentInstance` does not take a class with `[Guest]`. A plain module does the same with less code.
