# Attacks on the bindings for guests

Round eight, 2026-12-26, against the bindings at commit `5567fdcb7`. The code is in [test/AttackGuests](../../test/AttackGuests). Each fault has a test that fails, and a line in [known.txt](../../test/AttackGuests/known.txt) with its place and cause. I changed nothing in `src` or `plugins`.

**Repaired since, on the same day:** all but one, which is no fault of the generator: an editor without a `tsconfig.json` has a `name` of the browser already. What is refused now has a line of the compiler that says so. The places in the text below are those of the commit above.

I ran 643 checks with .NET 10. 129 of them fail; many share a cause. The 231 checks of plugins and scripts gave the same on Mono 6.8 and with Unity's IL2CPP at `-O3` and High stripping. The one test that counts the garbage of C# says nothing there.

## What broke, worst first

**1. A script in JavaScript cannot give C# a new object.** `function pick() { return game.make() }` ends in "an object that the game has let go of". `quickjs.c:428` frees the value before C# reads the answer. QuickJS lets go of the object at once, and C# takes it out of its table. It works only when something else in the script holds the object. A getter that asks the game for an object fails the same way (`quickjs.c:117` and `139`). Lua is right.

**2. One lost promise, and no `await` goes on.** Without a handler for `Failed`, C# throws the error out of the middle of the engine (`ScriptHost.cs:205`). `quickjs.c` then believes for ever that a call is open and runs no promise. Nothing says so. An exception in the game's `Printed` handler does the same, and so does a method of the game that catches every exception of a script that was stopped below it. In Lua each `Printed` that throws takes one of 200 places, and before the 300th no script ran.

**3. A call of a function that a script does not have loses the objects in it.** A game that calls `onHit(hero)` on every script, also on those without `onHit`, loses one place for each hero. At 10,000 objects no script gets one any more. Both engines.

**4. The generator writes C# that does not compile**, and the error stands in code that the reader did not write:

- a struct with a public field `m`, `p` or `v0`. **With a field `at` it compiles, and every compiled plugin reads a place in its memory in place of the value** (`Writer.cs:153`; `this.` is missing);
- names with an `@`, such as `@event` and `@object`; a member that is called `GuestType`, `AddTo` or `GuestRead`;
- records, `new` members in a class below, and `int[]?[]`;
- in C# 11 and later, `required` fields and classes of one file.

**5. `[GuestHidden]` does not hide everything.** On a getter or a setter it does nothing: guests set `Gold { get; [GuestHidden] set; }`. A member that is hidden in `Hero` is open again in a `Boss` that overrides it. C# allows the attribute in these places, and the generator says nothing.

**6. A plugin that gives an object in a record loses a place for each call.** The `.wit` file says that the record owns the object. The plugin gives it away, as wit-bindgen's Rust does, and C# keeps it. After 10,000 calls the plugin ends in a trap. wasm-tools and wit-bindgen take `borrow<hero>` in a record that is a parameter.

**7. A plugin waits for ever when its task fails.** The exception reaches the game in `Update`, and the call of the plugin never ends. The same happens when `cabi_realloc` traps for a late answer. When the game stops a plugin that waits, the late answer is still written to the old place in its memory.

**8. A broken plugin ends all scripts.** When a method that scripts call uses a plugin and that plugin traps, `ScriptHost` takes its own engine for stopped. `[GuestCanFail]` lets such a trap through as well.

**9. Copies of answers cost no fuel.** A plugin that asks for a text of 1 MB again and again pays 22 steps for each. A million steps are then 25 seconds with .NET and 40 to 51 with IL2CPP, and the limit without a change is ten billion. The page says that copies cost fuel.

**10. The `.wit` file is refused** when two enums have one name (`Door.State` and `Window.State`), when the class is called `world`, `guest` or another word of WIT, or when a method has a parameter `self`. The `.d.ts` file has errors for `Map`, `Set` and `Date`, and when two classes with a name know the same enum.

**11. Members go missing without a word.** With `Boss : Enemy : Hero` and no mark on `Enemy`, a boss has no `hp`. Members of a base class without a mark and `readonly` fields of a struct are left out, and `GUEST002` is not said.

**12. A game with checked arithmetic** (`-checked`) ends a plugin at every `uint` from 2^31 on and every `ulong` from 2^63 on.

**13. A function that calls itself without end stops the engine** in JavaScript, where a script expects a `RangeError` that it can catch. In Lua `gsub` inside of `gsub` does it: its 64 KB of stack end before Lua's own limit of 200.

**Smaller:** `Run(null)` breaks the engine. A script that waited when `Remember` was called never gets its answer after another one was stopped. `Call` takes no enum, and its message advises a mark that C# does not allow there. `shop.open` runs without `this`. 2^53 + 1 arrives as 2^53. An answer of 900,000 empty objects makes 84 MB for a limit of 16. known.txt has the rest.

## What held

- **Lies.** 100,000 calls with random places, lengths, counts and objects: each ended in an answer or a `WasmTrap`, and C# made less than 8 MB for each. An object of another guest, of another class or that was dropped is refused.
- **The end.** Scripts that were stopped five calls deep, with questions open: with `Remember` the table and the objects are as before, and late answers do nothing.
- **Memory that grows** while the guest makes room, and calls inside of calls 20 deep.
- **Size.** Lists of a million numbers both ways, 20,000 records in records, 20,000 answers in one `Update`.
- **Garbage.** No bytes for a call with numbers, neither for plugins nor for scripts.
- **Threads.** Eight plugins and six engines at the same time, each on its own thread.
- **Names.** About 100 words of WIT, Rust, C, JavaScript and Lua as names of methods, fields, cases and parameters: all four languages take the files. Overloads, generics, `ref`, static members and 19 types that cannot cross each get a clear line. Default values such as `NaN`, `ulong.MaxValue` and texts with quotes compile.
- **Halves.** With `WASM_NO_GUEST_SCRIPTS` or `WASM_NO_GUEST_PLUGINS` every case that compiles without them compiles too.
- **Scripts that play tricks:** proxies that were taken back, getters that change the list, other prototypes, coroutines that close or resume themselves, functions of the collector.

## The stack

C# and a script that call each other without end, on a thread with so much stack:

| | holds from |
|---|---|
| IL2CPP `-O3`, x64 | 512 KB, the smallest that I tried |
| IL2CPP `-O0`, a debug build | JavaScript 8 MB, Lua 4 MB. With half of it the process ends |
| Mono | 512 KB |
| .NET 10 | JavaScript 2 MB, Lua 1 MB. With half of it the process ends |

`Limits.Nesting` is 250. A lower one helps a debug build and a server.

## What I did not try

- Unity itself: objects of Unity that were destroyed, the menu that writes the files, and two assemblies that both have classes with `[Guest]`.
- Go and C++ as guests, and plugins as components in another host.
- ARM64 and iOS. The table of the stack is for x64.
- What the generator costs an editor at each key.
- Two roots in one `Imports`, and one `GuestHost` for two plugins, which the page rules out.
