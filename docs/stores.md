# One store or many

A `Store` has the memory and the limits of what runs in it. Your game has a shop, a quiz and some scripts: do they share one?

**Give each plugin a store of its own.** It costs 55 KB and no time, and a mistake in the quiz does not stop the shop. Only the parts of one plugin share a store, such as a program and its libraries. In Unity each component *WebAssembly* has one of its own already.

| | One store for all | A store each |
|---|---|---|
| One takes all its memory | The others get no more | The others play on |
| One ends in an error while another one asks it something | A plugin in C or Rust that asked ends too | Who asked gets the message and goes on |
| One never ends while another one asks it | Both end | Who asked goes on |
| One waits for the player | An earlier call of another one waits too, though its answer is there | Each has its own answer |
| One stands in the middle of a long call | A call of another one is an error | The others play on |
| The game lets go of one | It stays until the store goes | Its memory is free |
| One is hostile, and was made by `tools/lower` or says so | It can find out numbers that others hold in their variables: secrets, scores, places in their memory. It cannot change them, and gets no object | It sees only itself |

A frame takes as long either way: 1.35 ms with a store each and 1.32 in one, for five partners in C, Rust, JavaScript, Lua and Kotlin, as an IL2CPP program on a server's processor.

## Make one for each

```csharp
Instance Add(Module module, int megabytes)
{
    var limits = new Limits { Fuel = 5_000_000, Bytes = megabytes << 20 };
    var host = new GuestHost();    // also one for each
    return new Instance(module, game.AddTo(new Imports(), host), new Store(limits));
}
```

- **`Fuel`** is what one call may take. Give each partner a part of a frame: the slowest frame is the sum of all of them, and `Limits` begins with ten billion steps.
- **`Bytes`** is what you promised this partner. Nobody else can take it.
- **A start that fails wants a new store for the next try.** What it had made stays in the old one and counts, because another module may hold it. The component in Unity does that by itself.

**A store costs little:** 55 KB, and more when a plugin needs it, which counts against `Bytes`. Twenty partners with a store each took 17.7 MB in C#, and 14.8 in one store for all, measured with .NET.

## Partners that ask each other

Two stores share nothing, so partners meet in the game:

- **An object of the game** is the same one for all. When one partner changes `Hero.Name`, all see it. Give a partner that may only look a class without the setter.
- **A question** goes through a function of your class, which calls the other partner. Mark it with [`[GuestCanFail]`](guests.md), so that the error of the one that was asked is a message for the one that asks.
- **The one that is asked lives on the steps of the one that asks.** It gets what that one has left, less a 64th, or its own `Fuel` when that is smaller. So a frame takes no longer than its first call may, however many partners it asks.
- **One that never ends takes all of that.** Who asked gets the message and has the last 64th: enough to go on for a moment, not for much work. Give a partner that others ask a small `Fuel`. To give more for one question, add to `c.Caller.Store.Fuel` in your function before the call.
- **A ring of partners** that ask each other without end is an error for the last one. `Limits.Nesting` counts for all stores on the thread together, and the smallest one holds.
- **When you let go of a partner,** end the tasks that others still wait for with an exception. They do not end by themselves.

[What was measured, and how](research/2026-12-27-many-plugins.md). **Plugins of others** need more than a store of their own: [Plugins of others](plugins-of-others.md).
