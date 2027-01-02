# One class for every guest

You write a class of the game once and mark it with `[Guest]`. Your plugins in Rust, C, C++, C#, Go and Kotlin can use it, and so can your scripts in TypeScript, JavaScript, Lua and Python. These pages call each of them a guest. A source generator writes the code while the game compiles, so nothing here uses reflection.

```csharp
[Guest("game")]
public sealed partial class Game
{
    public int Gold { get; private set; } = 100;
    public void Pay(int price) { Gold -= price; }
}
```

In TypeScript that is `game.pay(30)` and `game.gold`, in Rust `game::pay(30)` and `game::gold()`.

| You want | Read |
|---|---|
| your class in TypeScript, JavaScript or Lua, in Unity | [Your first script](../unity/first-script.md): five minutes |
| the same in a .NET program | [Scripts as text](scripts.md#classes-of-the-game-in-typescript-and-lua) |
| all about scripts: numbers, errors, answers that come later, an editor that knows your class, Python | [Scripts in full](script-host.md) |
| your class in Rust, C, C++, Go or Kotlin, and functions of the plugin in C# | [Your class in a compiled plugin](compiled-plugins.md) |
| the classes of the game by their names, for what nobody foresaw, and for plugins of your own team alone | [The open door](open-door.md) |
| **plugins of others:** partners, or players who write their own | [Plugins of others](plugins-of-others.md) |

This page is about the class itself. [samples/one-game](../samples/one-game) has one with seven guests, which all print the same lines, and [the research page](research/2026-12-26-one-binding-for-all.md) says why it is built this way and what it costs.

## Turn it on

- **Unity:** tick *One class for all guests* in *Project Settings > WebAssembly*. The generator is in the package.
- **.NET:** reference `src/PocketWasm.Guests` in place of `src/PocketWasm`, and the generator as `samples/one-game/one-game.csproj` does.

Both set the define `WASM_GUESTS`. A game without it has nothing of this. With `WASM_NO_GUEST_PLUGINS` a game leaves out the half for compiled plugins, and with `WASM_NO_GUEST_SCRIPTS` the half for scripts. Plugins alone cost 24 KB zipped, scripts alone 36, both 58, and each further class with eight members about 1 KB.

## Write the class

```csharp
[Guest("game")] // what guests begin with
public sealed partial class Game
{
    readonly Hero ada = new Hero();
    public readonly TaskCompletionSource<int?> Window = new TaskCompletionSource<int?>();

    public int Gold { get; private set; } = 100;

    [GuestCanFail]
    public void Pay(int price)
    {
        if (price < 0 || price > Gold)
            throw new InvalidOperationException("not enough gold");
        Gold -= price;
    }

    public Offer[] Offers() => new[] { new Offer { Name = "sword", Price = 30 } };

    public Hero Find(string name) => ada;

    // The answer comes later.
    public Task<int?> Ask(string text, string[] buttons) => Window.Task;
}

// A struct is copied.
[Guest]
public partial struct Offer
{
    public string Name;
    public int Price;
}

// A class stays in C#.
[Guest]
public sealed partial class Hero
{
    public int Hp { get; private set; } = 40;

    public int Heal(int points) => Hp += points;
}
```

| Attribute | |
|---|---|
| `[Guest("game")]` on a class | guests begin with an object of it, under this name |
| `[Guest]` on a class or struct | guests get it from members of others |
| `[Guest("name")]` on a member | another name. Without it `HpMax` is `hpMax` in scripts and `hp-max` in the `.wit` file |
| `[GuestHidden]` on a member, or on `get` or `set` alone | no guest sees it. Members that are not public are hidden anyway |
| `[GuestExports("market")]` on a class | [the functions that a plugin offers](compiled-plugins.md#call-what-a-plugin-offers) to the game |
| `[GuestCanFail]` on a method | an exception is an answer for compiled guests: `Result` in Rust. Scripts always get an error |

A type with `[Guest]` is `partial`, stands in no other type and is not generic. When a member cannot be given, the compiler warns with `GUEST002` and says why, and the other members work. `GUEST001` is an error, and its text says what to change.

**Classes that extend each other.** A guest that has a `Boss` can use what `Hero` offers, when both have `[Guest]`. A class between them without the mark is passed over, with a `GUEST002` for each public member of it. To hide a member, hide it where it first stands: the mark on an override alone is an error, because guests would still reach it through the class above. A member that a lower class puts in front of it, with `new` or with other parameters, changes nothing for guests: they go on with that of the class above, and a private one or one with `[GuestHidden]` stays hidden.

## The types

| C# | Compiled guests (WIT) | TypeScript, JavaScript | Lua | Python |
|---|---|---|---|---|
| `bool` | `bool` | boolean | boolean | bool |
| `sbyte` to `uint` | `s8` to `u32` | number | integer | int |
| `long`, `ulong` (for scripts up to the largest `long`) | `s64`, `u64` | number up to 2^53, above that bigint | integer | int |
| `float`, `double` | `f32`, `f64` | number | number | float |
| `string` | `string` | string | string | str |
| `byte[]` | `list<u8>` | Uint8Array | string | bytes |
| `T[]`, `List<T>` | `list<T>` | array | table from 1 on | list |
| `int?`, and `string?` with `#nullable enable` | `option<T>` | null | nil | None |
| an enum | `enum` | its name: `"veryRare"` | its name | its name |
| a struct with `[Guest]` | `record` | object, a copy | table, a copy | an object with fields, a copy. For C# a dict or a dataclass does too |
| a class with `[Guest]` | `resource` | object of the game | userdata of the game | object of the game |
| `Task<T>`, `ValueTask<T>` | the plain `T`, and the plugin waits | promise | the line waits | `await` |

**In a WebGL build `Task.Delay` and `Task.Run` never end,** for a page has no second thread, and the guest waits for ever. Answer with a `TaskCompletionSource` from a frame, as `Window` above.

**An object in a struct.** `Hit { Hero Who; int Points; }` works. When only guests give the struct, they lend the hero, `borrow<hero>` in the `.wit` file. When C# gives it too, the hero in it belongs to the guest, and a guest that gives such a struct back gives its hero away. Scripts notice nothing of this.

**Defaults.** `Level(int? level = 5)` is 5 for a script that leaves the argument out, and null for one that writes `null` or `nil`. Where the type has no null, both give the default.

**An object that Unity destroyed** is null for guests, as `hero == null` says in C#: a method that gives it gives null, also in a list or a struct. A guest that has it from before gets the error `the game has destroyed this Hero` with each use, and your method does not run. This holds for each class that has an `==` of its own, as `MonoBehaviour` and `ScriptableObject` have. A compiled plugin has no null: write `Hero?` where the hero can be gone, in a file with `#nullable enable`. Otherwise its call ends with an exception that says so.

**A method called `Then`** needs another name for guests, `[Guest("next")]`: `await` in JavaScript asks each object for `then` and calls it.

**Not there:** delegates and events, dictionaries, `Span`, static members, generics, `ref` and `out`, indexers, and enums with `[Flags]`. For an event, give guests a method that asks, or let scripts give [a number for a function](script-host.md#one-function-for-all-that-happens).

## Leave room for later

A game in the store does not change, and its guests do. So a class offers more than the first guest needs, and guests ask before they use it.

The [blocks for events](../tools/scripts/docs/building-blocks.md) are a list of what is worth offering. Each group is a small interface that the game implements or not, and `[Guest]` makes one binding of them for all languages. The interfaces are the game's side, and one class with `[Guest]` is the side of the guests:

```csharp
[Guest("events")]
public sealed partial class Events
{
    readonly IEventScreens screens;
    readonly IEventFacts facts;

    // game: implements the groups that it wants.
    public Events(object game)
    {
        screens = game as IEventScreens;
        facts = game as IEventFacts;
    }

    public bool Has(string what) =>
        what == "openScreen" ? screens != null
        : what == "language" && facts != null;

    [GuestCanFail]
    public bool OpenScreen(string name, string data) => Need(screens).OpenScreen(name, data);

    [GuestCanFail]
    public string Language() => Need(facts).Facts.language;

    static T Need<T>(T group)
        where T : class => group ?? throw new NotSupportedException("this game does not have it");
}
```

- **Do not put `[Guest]` on the class that implements `IEventViews`.** Its `ShowView` takes a delegate, which no guest can give, and it trusts what it gets: the limits stand in the host before it. Put those checks into your class for guests.
- **Never change a struct or an enum that players have.** A compiled plugin counts bytes, so a new field in `Offer` moves everything behind it, and an old plugin that uses `Offer` [does not start any more](new-version.md#a-new-version-of-the-app). It has a number for each name of an enum too; a new name at the end is fine. Add a method with a new struct, `OffersWithPictures()`. For things that will grow for sure, give a list of a struct with two texts, name and value. Scripts read a struct and an enum by their names, so a new one does not disturb them.
- **`plugins/guests/grown.sh OLD.wit NEW.wit` finds this mistake** before your players do. Unity keeps the `game.wit` of each version, in [`apps/2.1`](new-version.md#unity-writes-down-what-each-app-has) beside your scripts; let your build compare them. It asks `wasm-tools` whether a plugin for the old file runs on the new one.
- **A list of parts is an array of a struct** with `[Guest]`, and the part says in which other one it stands. A struct cannot contain itself.
- **All members are always there, and `Has` says which of them work,** for this class serves games that implement other groups. Whether an app has a member at all, guests ask without a line of yours: `if (game.gift)` in a script, and `if game::has_gift()` in a compiled plugin. [All languages, and who reminds you](new-version.md#ask-first)
- `EventHost` of the sample does not use `[Guest]` yet. It gives its functions to scripts by name.
