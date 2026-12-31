# The bindings, a third look: by accident

2026-12-27, on the core at `2abf2b3c8`. First all attacks of this series again, now that the repairs are in. Then what is new: the class for Kotlin, a saved state from before the class of the game changed, a whole number that does not fit, and a hero that is gone while a script still has it. This time I asked what the game's own programmer meets without wanting it.

The tests are [test/AttackGuests2](../../test/AttackGuests2/README.md), and the new part is `accident`: 207 checks, 9 fail, with 5 causes. .NET 10 only, on Linux. I changed nothing in `src`, `plugins` or `unity`.

## The rerun

| | Tests | Wrong | Known faults |
|---|---:|---:|---:|
| all parts at `07237544d`, without the new one and Python | 984 | 1 | 23 |
| all parts at `2abf2b3c8`, with both | 1,353 | 0 | 21: 12 from before, 9 new |

The one that was wrong had been repaired, and its line still stood. I took the second state because the repairs of the events came after the first.

Repaired since the first run: all faults of the update, the component, the life of a scene, and money and cheating. Python's part ran too, with an engine built for it.

**What is left from before are 12 lines, and they are one thing:** partners who share a store. They share its memory, its steps and its row of paused calls. That is what a store is, and [stores.md](../stores.md) tells everybody to give each partner one of their own. With a store each, all 51 checks pass. A thirteenth line went out: which partner finds no memory beside a full Kotlin hung on some KB, and stores begin smaller now.

## What breaks by accident, the worst first

*Repaired on the same day: numbers 2, 3 and 5. What stands there is what the core did at `2abf2b3c8`. For 2 and 3 see [the Kotlin report](2026-12-27-kotlin-from-the-class.md#what-somebody-does-by-accident).*

**1. A hero that Unity has destroyed is alive for scripts.** `Find` gives a component that `Destroy` ended. In C# it equals null, because `UnityEngine.Object` has an `==` of its own:

```csharp
public Hero Find() => ada;      // ada was destroyed: game.Find() == null is true
```

```js
const hero = game.find()        // not null
if (hero) hero.heal(1)          // runs. With transform in it: an error; without: it heals a dead hero
```

The generated code writes `(IGuest)hero`, and for an interface C# compares only references (`Generator/Writer.cs`, `case Kind.Object`; a compiled plugin gets the object by `m.Keep` in the same way). JavaScript and Lua behave alike.

*Repair, tried in a copy for scripts:* `(IGuest)(hero == null ? null : hero)`. C# then takes the `==` of the class. All 22 checks of the part pass. Put the value into a local variable first, or a property is read twice. Until then `guests.md` needs a line for classes that are a `MonoBehaviour`: return `ada != null ? ada : null`.

**2. In Kotlin, `game.boss.hp` in each frame ends the plugin after three minutes.** `Boss` is a property in C#, so it is a `val` in `game.kt`. Each read opens an object, and nothing in the line looks like something to close:

```kotlin
@WasmExport fun frame() { if (game.boss.hp < 10) game.log("run!") }
```

Right for 10,000 frames, which no test in the editor reaches. Then: `the guest holds 10000 objects and lets none go`. The page says "close each object of the game", but its examples are functions.

*Repair:* write such a property as a function, `game.boss()`, with "close it" in its comment. A warning in a development build at 1,000 open objects would find all such leaks early, in Rust and C too.

**3. An exception in Kotlin has no words.** Whatever goes wrong inside the plugin, the game reads `WasmTrap: uncaught exception`:

| What happened | What Kotlin knew |
|---|---|
| a hero is used after `close()` | "this object of the game is closed" |
| `game.pay(-1)` without a `catch` | "no price", the game's own words |
| `throw IllegalStateException("my own words")` | those |
| the game forgot `Wasi.Run(plugin)` before `market.Greet` | that `market` was never set |

*Repair:* a function in `guest.kt` that runs a block, gives the words of any exception to the game and throws it on. Today a programmer can put `try { ... } catch (e: Throwable) { game.log(e.toString()); throw e }` around each function that the game calls. I did not try this line. The page should have one that was.

**4. A saved state of a compiled plugin can mean another hero.** The state has the number of the hero, and a new game gives the same numbers again. In a game that gave none yet it is a trap. After the game gave one, `hp` was 1 and not 100, without a word. `guests.md` says to save while `host.Objects` is 0, and that the numbers "mean nothing later". They mean somebody else.

*Repair:* say it like that. Or begin the numbers of each `GuestHost` at another place, so that an old one hits nobody.

**5. `Save` of a plugin in Kotlin says something that is not true.** "a table or global refers to something outside of the module". The reason is that objects with garbage collection are in no state. Who puts a *WebAssembly Saved Start* beside a Kotlin plugin reads this at each start.

*Repair:* "a module with garbage collection cannot be saved".

## Two pages that disagree

`guests.md` and `unity/README.md` say that a changed class refuses an old state by itself. The last part of `new-version.md`, "A new version of the app", still says to raise the number each time, or "these numbers mean other methods". The first is true, see below. The same page, step 6, needs the change too.

## A state from before the class changed

One engine with a library was saved by version 1 of a game. I built 16 next versions, each with one change, and let each go on from it, by hand and through `SavedStart`. QuickJS and Lua gave the same.

| Changed in C# | The state |
|---|---|
| a member is gone, renamed, added, hidden, or stands in another order, in `Game` or in `Hero` | refused with a clear message, and `SavedStart` begins anew |
| a field of a struct is renamed, added, or stands in another order | the same |
| a method answers later now | the same |
| an argument has another type, there is one more, or they are swapped | taken. The old script gets an error that names the method and the argument: `sell: argument 1 should be a text and is a whole number` |
| a method gives another type | taken. The script goes on with it: `game.best().price` is `undefined` in JavaScript, and an error in Lua |
| an enum has another order or other names | taken, and right: scripts write names |
| nothing | taken, and all goes on. A hero that the state held says "the game has let go of this object" |

**No change made a script call the wrong method.** The two rows where a state is taken and the script is old are the same as with the text of an old script, so nothing is worse for the state. Who forgets `scripts.Use` as the last argument hears "the engine has not started: call First or Use".

## Whole numbers

2,147,483,648 and larger for an `int`, an `int?`, a field and an element of a list: each is an error with its place, and the method is not called. A `long` goes there and back whole, in both languages, up to both ends.

What still surprises, and is no fault of ours:

- **A `long` above 2^53 changes its kind in JavaScript.** Up to there it is a number, above it a `BigInt`. So `game.id + 1` and `JSON.stringify({ id: game.id })` work with the ids of a test and throw a `TypeError` with real ones, and `game.id === 9007199254740993` is false. The table of `guests.md` has it in half a line. A sentence would help: *give an id as a `string`*.
- **`(int)scripts.Run("30")`** is an `InvalidCastException` in both languages, as the page says. `(int)(double)` of 3,000,000,000 is 2,147,483,647 without a word. `Convert.ToInt32` throws.
- 1e39 for a `float` arrives as infinity.

## What held

- **The engine lets go of a hero** in JavaScript at once when the script forgets it, in Lua after some 50 frames with a small script in each. 40,000 heroes one after the other: C# kept 2 and 37.
- After an endless script the engine has what it had at `Remember`, heroes too.
- A destroyed hero as an argument equals null in the method, as in all of C#.
- **Kotlin:** 100,000 objects and 60,000 out of lists, closed: none left. Texts with emoji, a zero and 100,000 letters. 500 texts in a list while the game calls the plugin back, five deep. An answer that came after 50 other calls. 30,000 calls after the first 1,000: less than 1 MB more memory. `close` twice does no harm.
- `var count = 10` at the top of a Kotlin file is there without `main` too.

Good to know: `game.find() == game.find()` is false in Kotlin, for each is an object of its own. In scripts it is the same one.

## What became of 1 and 4

Both are repaired, the same day.

**A destroyed hero** is null for guests: alone, in a list, in a struct, from a property that is read once, and as the answer of a task. A guest that has it from before hears `the game has destroyed this Hero`, and the method does not run. A method with `[GuestCanFail]` gives a plugin these words as its error. The generator writes the look for that only for classes with an `==` of their own.

**A number means the object that it was given for, or nobody.** C# counts on for a compiled plugin and gives no number twice. A saved state holds the last number, 4 bytes, and the next game goes on from there. That covers three cases: a number after its object was dropped, two states of one instance that come back by turns, and a chain of games that each go on from the one before. After two thousand million numbers the count begins again and leaves out those that somebody has.

| ARM64, `-Os`, Minimal, raw bytes of code and of metadata | before | after |
|---|---:|---:|
| a game without guests, with saved states | 3,869,212 and 1,280,748 | 100 and 12 more |
| with a class for scripts alone | 3,908,872 and 1,297,980 | 696 and 476 less |
| with guests for plugins alone | 3,886,144 and 1,290,640 | 504 and 488 less |

The two halves got smaller because each has the one table that it needs. A call of a plugin that reads a property takes 36 ns as before: `bench/guests.sh`, IL2CPP on x64, both by turns.

`test/Guests/Gone.cs` has the checks, which run as IL2CPP code too, and ten planted faults go with them. A class with an `==` stands for `UnityEngine.Object` there as well: nobody has tried this in Unity itself.

## Not tried

- IL2CPP, Mono, and a real Unity: the class with its own `==` stands for `UnityEngine.Object`.
- The new part with Python, and Kotlin through `tools/lower`.
- A state from an engine of another version: the sum of the module refuses it before any of this.
