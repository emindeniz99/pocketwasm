# A second attack on the bindings for guests

2026-12-27, against the bindings at `0a424019`, by somebody who had not written them. The code is in [test/AttackGuests2](../../test/AttackGuests2/README.md), and each fault has a line in [known.txt](../../test/AttackGuests2/known.txt) with its place. I changed nothing in `src` or `plugins`. [The first attack](2026-12-26-attacks-on-the-guests.md) ran before mine and is still clean.

**My advice: repair 1 to 3 before the branch goes into main.** The first two lose answers or end a plugin in games that do what the page says. The third lets a script take memory without a limit. The rest can follow.

`test/AttackGuests2/run.sh` makes 508 checks, and 64 of them fail. They have 23 causes. Unity's IL2CPP at `-O3` with High stripping and Mono 6.8 give the same.

**Repaired on the same day, all 23 causes and the smaller ones.** `test/AttackGuests2/run.sh` now makes 530 checks, and none fails. [The last part](#how-each-was-repaired) says how.

## What broke, worst first

**1. An answer is lost when it comes while another call stands in the middle of its work.** The frame loop of the page calls `RunFor(2)` and then `host.Update()`. With two calls of one plugin, one can wait for a text while the other one is out of time:

```csharp
Execution first = plugin.Begin("ask");      // waits for a text
first.Run(100000);
Execution second = plugin.Begin("spin");    // stands in the middle
second.Run(1000);
window.SetResult("hello");
host.Update();  // InvalidOperationException: a paused call stands in the middle of its work
```

`first` has ended then, and its answer is gone. The text needs `cabi_realloc` in the plugin, and since `36e2b65dc` the store lets no call in there. An answer that is only a number arrives. In 30 rounds of 100 calls, 254 things went wrong this way with a plugin in C, and 215 with one in Rust. On a fast phone the second call ends within its slice, so a developer will not see it.

The same happens to scripts when their engine shares a `Store` with a plugin: `scripts.Update()` throws, and the script waits for ever, because the question has left the list already (`GuestHost.cs:75`).

A way out: `Update` leaves a question in its list while the store lets nobody in, and gives its answer in a later frame. `Store.AnyOrder = true` is none: with it the same rounds end in broken memory, 2,804 times in C and 1,397 in Rust. So the rule of the core is needed, and this test sees it when calls disturb each other.

**2. A plugin is dead after some thousand questions that fail.** A method without `[GuestCanFail]` whose task fails ends the call of the plugin, as the page says. The plugin's own stack in its memory stays where it stood, though:

```c
int ask(void) { game_ask(&question, &answer); ... }   // the window fails each time
```

After 2,049 calls, each further one ends in `out of bounds memory access`. `call.Stop()` on a call that waits does the same: a function with 300 bytes on its stack is dead after 126. `docs/use.md` says for `Stop` that one goes on with a saved state or a new instance; `docs/guests.md` says it for neither. For a failed task it is our own code that stops the call (`GuestMemory.cs:310`).

A way out: remember `__stack_pointer` at `Begin`, where the module exports it, or say on the page that the instance is used up.

**3. A script in Lua takes memory of C# without a limit.** Each question that waits is about 140 bytes in C#, and nobody counts them:

```lua
local t, f = { 2, 1 }, function() game.never() end
for i = 1, 1000000 do pcall(table.sort, t, f) end    -- 138 MB in C#, with a limit of 32 MB
```

`Update` then looks at a million questions in each frame, 15 ms with .NET. The same works with a coroutine that asks and is resumed by the script. JavaScript keeps a promise in its own memory for each question, so its limit holds.

**4. A question is asked where nothing can wait.** In a comparison of `table.sort` Lua says "ask answers later, and nothing can wait here", but C# was called first. The window is open, and its answer goes nowhere (`lua.c:158`).

**5. `load` takes compiled scripts.** The page says that they are left out, and only `Run` refuses them:

```lua
return load(string.dump(function() return 5 end))()    -- 5
```

Lua does not check them. 3,000 damaged ones end the engine in `out of bounds memory access`, and with it every other script. C# is not touched.

**6. The generator writes C# that does not compile** for a struct without a namespace that is called `Text`, `Bool`, `Bytes` or `S32`, when both kinds of lists are there:

```csharp
public List<string> Names() => ...;
public List<Text> Signs() => ...;      // [Guest] public partial struct Text { public int Size; }
```

`CS1503 cannot convert from List<Text> to List<string>` stands in `Guests.g.cs`. `Shapes.Word` gives both the word `Text`, and the second list takes the function of the first. `Shot?[]` and `MaybeShot[]` clash as well, and so do `string[][]` and `ArrayOfText[]`.

**7. An array of texts or heroes comes as several arguments.** `scripts.Call("show", new[] { "a", "b" })` calls `show("a", "b")`. `Call` takes `params object[]`, and C# takes each array of a class for the list itself. An array of numbers or a `List<string>` arrives as one argument, so a game finds out late. The page can say it, or `Call` can take an array whose type is not `object[]` as one argument.

**8. A `.wit` file is refused when the struct comes from another assembly.** In Unity each asmdef is one. `Cell` has a `Unit` in it and stands in `Lib`, where nobody gives one to a guest. The game does:

```csharp
public Cell[] Cells(Cell c) => ...;    // Cell is of Lib
```

`game.wit` has `who: borrow<unit>` then, and wasm-tools says "returns a type which contains a borrow". The generator keeps what was true in `Lib` (`GuestOwns`). Scripts notice nothing. Two warnings for each class name `GuestAdd` and `GuestType` as members of the game, too.

**9. The generator takes 11 seconds for 300 classes that have an enum each,** and 23 for 400, at each compilation. Without the enums it is 0.4 and 0.7. `Reach.IsShared` walks through all types again for each place where an enum stands.

**10. One `Update` can take as long as many calls.** It gives all answers that came, and each script goes on with the fuel of a whole call. A script that asks 50 questions and counts after each answer held one frame for 2.3 seconds, where the longest single call has 49 ms. No limit is passed. `Update` could stop after so many milliseconds and go on in the next frame.

**11. `null` becomes the default.** `string Level(int? level = 5)` gets 5 from `game.level(null)`, as from `game.level()`. In C# they differ (`Writer.cs:895`).

**12. A script makes a vault of a hero.** JavaScript's bridge asks the prototype which class an object is, and a script can change that:

```js
const h = game.find();
Object.setPrototypeOf(h, Object.getPrototypeOf(game.vault()));
h.coins   // 7, the hero's hp
```

The script reaches only what `Hero` offers anyway, under a wrong name. The check in `quickjs.c:254` is there to prevent it.

**13. A method `Then` breaks `await`.** `[Guest] class Quest { public int Then() }` is an object with `then` in JavaScript, so a promise calls it. An async function that returns a quest fails with "a function cannot go to the game". The generator could refuse the name.

**14. A `Map` or a `Set` for a list is an empty list,** without a word: `game.paint(new Set([cell]))` paints nothing.

**15. Two names in one text are the first of them.** `game.play("easy hard")` plays `Easy`, and a field `"x y"` is `x` (`Packed.cs:311`).

**16. The generator often says what is wrong and not what to do.** Flags and indexers have a way out in their line. These have none: a dictionary, a set, a tuple, `char`, `decimal`, `DateTime`, `IReadOnlyList`, `IEnumerable`, an event, a delegate, a coroutine, a static class. Two lines lead nowhere: "which has no [Guest]" for an interface, where C# refuses the mark, and for a generic base class, where the mark is `GUEST001 it is generic`.

**Smaller**

- An exception costs no fuel. A plugin whose method throws each time takes 9 times as long for the same fuel with .NET and 20 to 30 times with IL2CPP; scripts take 3 times as long.
- While a script in Lua keeps 9,990 of 10,000 objects, 20,000 new ones cost more than 2 billion steps: each few of them start two whole collections. In JavaScript it is 0.2 seconds.
- All scripts in Lua get one coroutine in turn. What a library keeps by `coroutine.running()` belongs to the next script too.
- The time of one answer grows with the number of those that wait: 60,000 answers for JavaScript in one `Update` took 24 seconds (`quickjs.c` looks through all for each), 150,000 for Lua 5 seconds (`RemoveAt`). 1,000 are no matter.
- A question of a call that was stopped stays in the list until its task ends.
- An enum that a script reads makes a text of 32 bytes each time. The table in the first research page says 0 bytes for a property, and that is right for numbers and for texts that are there.
- A plugin can drop a vault as a hero. It hurts only itself.

## What held

- **100 scripts at once** in one engine, each with awaits, objects, calls back into the engine and errors, answers in any order: 12 rounds for each language, and each line is the one of the same script alone.
- **40 scripts that waited** when the game called `Remember`, and another one that ran for ever later: all 40 came to their right end.
- **100 calls of one plugin,** in C and in Rust, in slices of 1 to 3,000 steps, with traps and `Stop`, as long as `Update` comes while nobody stands in the middle: 30 rounds without a difference.
- **Numbers:** let go twice, made up, of another plugin, of another class.
- **Hidden members** by any name, and `__proto__`, `constructor`, `__index` and `toString` as names of members.
- **73,000 pieces of scripts in any order,** up to five calls deep, with coroutines that are closed, functions of the collectors, `WeakRef`, proxies, errors that are objects, and states that come back: at the end no object and no question is left, and the number of objects is right after each return.
- **IL2CPP with High stripping and no `link.xml`.** `bench/common.sh` keeps the whole assembly of a test program, so here the game is a DLL of its own that the linker cuts. Every member is there. `CHECKS=off`, as for WebGL, changes nothing.
- **Two assemblies:** classes that extend one of the other assembly, structs, enums and lists that both have, in both engines.
- **`await`** when C# throws at once, in the task, with two errors, by ending the task, and with no task. C# that calls the same script while it waits, or calls `Update` in the middle of it.
- **Large things:** texts of 1 GB both ways, lines and errors of 60 to 100 MB, a list in itself, a struct with a million items. Each ends in an error or in its value, C# makes less than 1 GB for each, and the next script runs.
- **1,000 scripts that wait:** no garbage in a frame, all answered in one `Update`.
- **Garbage of a frame:** none beyond the results themselves, except for enums, for plugins and both engines.
- **Forgetting:** 70,000 objects made and forgotten, and neither the engine nor C# grew.
- **The generator:** 38 pieces of C# as games have it, with structs in structs, defaults of all kinds, records, C# 12 and 13. TypeScript, LuaLS, clang and rustc take the files.

## What I tried

| Part | Checks | .NET 10 | IL2CPP | Mono |
|---|---:|---|---|---|
| `names`, `ways`, `files`: the generator and its files | 242 | yes | | |
| `plug`: plugins in C and Rust, wit-bindgen 0.58 | 34 | yes | also with `CHECKS=off` | yes |
| `js` | 112 | yes | also with `CHECKS=off` | yes |
| `lua` | 97 | yes | yes | yes |
| `crowd`: 100 scripts at once | 6 | yes | yes | yes |
| `chaos` | 4 | yes | also with `CHECKS=off` | yes |
| `two`: another assembly | 11 | yes | | |
| `many`: 300 classes | 2 | yes | | |

IL2CPP is Unity 6000.0.85f1 for Linux x64. The times are of a machine with 4 cores that did other work beside, so take them as sizes and not as exact numbers.

A `ScriptHost` runs its scripts in whole calls, so "in slices of random length" was only possible for the plugin. Scripts took turns where they wait.

**Not tried:** plugins in Go, ARM64 and WebGL itself, Unity with its editor, and an engine other than the two.

## How each was repaired

By who wrote the bindings.

| | |
|---|---|
| 1 | `GuestHost.Update` keeps an answer while a call of the store stands in the middle of its work |
| 2 | C# puts `__stack_pointer` back when no call is open, for plugins that export it. [The page](../guests.md#give-it-to-a-compiled-plugin) has the flags. Without the export the instance is used up, and the page says so. Nothing in a module says which of its numbers is the stack, and a wrong guess would destroy its memory |
| 3 | scripts may wait for 10,000 answers, `MostQuestions`, and Lua tells C# when a script gives a question up |
| 4 | Lua looks whether it can wait before it calls C#. So a method with a `Task` is an error in a comparison also when its answer is there already |
| 5 | `load` takes text only |
| 6 | a type of the game has letters of its own in the names of the generated functions |
| 7 | an array whose type is not `object[]` is one argument, and the page says it |
| 8 | the assembly that gives a struct decides for its own file. A public struct with an object in it has two readers for that, one that borrows and one that takes. One case stays: when a class of the other assembly takes such a struct too, its code borrows, and an object that the plugin gives there stays in the table until the instance ends |
| 9 | the generator looks through the types of a class once. 300 classes with an enum each take less than 2 seconds, and the check is in `run.sh` |
| 10 | when the answers of one `Update` have used the steps of one call, the others wait for the next. An answer that begins gets a whole call, for a script that is cut off in the middle would end the engine |
| 11 | null is a value where the type has one; elsewhere it still gives the default |
| 12 | the bridge keeps the class beside the number of an object, and asks no prototype |
| 13 | the generator refuses `then` as the name of a method |
| 14 | a `Map` or a `Set` is an error that says to write `[...it]` |
| 15 | a text with a blank is no name |
| 16 | each line says what to take. An interface and a generic base class have lines of their own |
| Smaller | an exception costs 5,000 steps: a plugin whose method throws each time then takes 0.8 times as long as a plain loop of the same fuel, with IL2CPP on Linux x64. The table takes a quarter more before the engine collects. A coroutine that a script has asked for by `coroutine.running` does not serve again. One answer among 60,000 takes as long as one among 3,000, 7 to 13 µs with .NET. Questions of stopped calls go. The name of an enum is written without a text of its own. A plugin names the class of what it drops, and C# compares it |

`test/Faults/faults-guests.txt` has 135 planted faults now, and many take one of these repairs out again. The first whole run noticed 128. One did not compile, and for the others the tests looked in the wrong place: a stack that ran 94 KB over wrote into the data of the plugin, and no check compared either. All 135 are noticed since.
