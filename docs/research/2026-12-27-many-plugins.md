# Many plugins in one game

2026-12-27, on the core at `8d200b53`. Five partners of one game: a shop in C, a race in Rust, a quiz in JavaScript, a farm in Lua and a garden in Kotlin that [tools/lower](../../tools/lower/README.md) translated. Each has a class with `[Guest]` of its own, and all share the class `Game`. They live in one `Store`, or in one each.

The tests are the part `partners` of [test/AttackGuests2](../../test/AttackGuests2/README.md). With a store each, 2 of 51 checks fail; with one store, 15 of 47. .NET 10 and Unity's IL2CPP at `-O3` with High stripping agree. I changed nothing in `src` or `plugins`.

**Since then:** a store begins with 55 KB, and its registers grow and count ([why](2026-12-27-registers-that-grow.md)). Twenty partners with a store each take 17.7 MB, and `Registers = 1 << 14` changes nothing any more. Faults 1 and 2 below are repaired in the core. All stores of a thread count `Limits.Nesting` together, and a partner that is asked lives on the steps of the one that asks. The code under "A game can close both today" is needed no more.

**In short: give each partner a store of its own.** A frame takes as long, and memory costs little. In one store the fault of one partner reaches the others in six ways. Today only a comment in `Lowered.cs` says "modules of strangers get a store each, as always". No page does.

**Repaired on the same day: 3 and 4.** An engine that cannot go back yet refuses to run, says why, and tries again in each `Update` and before the next script. The trap of a partner is an error like others for `[GuestCanFail]`, in one store too.

## One store or many

| | One store | A store each |
|---|---|---|
| one takes all its steps in each frame | the others play on | the same |
| one takes all its memory | who needs 2 MB more gets none | the others play on |
| one traps while another one asks it | C and Rust end too, although the method has `[GuestCanFail]`; scripts catch it | who asked gets the message and goes on |
| one never ends while another one asks it | both end | who asked goes on |
| one waits for the player | an earlier call of another partner waits as well, though its answer is there | each has its own answer |
| one stands in the middle at the end of a slice | each call of the others is an error | the others play on |
| the game lets go of one | it stays until the store goes. After 63 new QuickJS engines the store is full | its memory is free |
| one uses the number of another one's hero | refused | refused |
| partners call each other without end | an error, on 512 KB of stack too | **the app can end**, see fault 1 |
| one asks an endless partner 100 times | the steps of one call | **100 times the steps**, see fault 2 |

## What broke with a store each

**1. A ring of partners ends the app.** The game lets partners ask each other: `AskPartner(who, x)` calls a function of another plugin. When each asks the next one without end, `Limits.Nesting` should stop it. Each store counts its own calls, so five stores go five times as deep, and the thread's stack ends first. No `catch` sees that.

| Ring of | .NET 10 | IL2CPP, a store each | IL2CPP, one store |
|---|---|---|---|
| 5 | ends the process on 1.5 MB, holds on 8 MB | ends it on 512 KB, holds on 1 MB | holds on 512 KB |
| 20 | not tried | ends it on 2 MB, holds on 4 MB | holds on 1 MB |

An iPhone gives its main thread 1 MB. `docs/use.md` says that two stores which call each other need twice as much; nobody thinks of that with twenty partners.

**2. `Limits.Fuel` holds for each store and not for a frame.** A shop that asks an endless race 100 times takes 507 ms, where one call without end has 5 ms of steps. Each question gives the race a new `Limits.Fuel`, and the shop pays only for its own steps.

**A game can close both today,** in one place, for `Limits` may change between calls and `Store.Fuel` is public. The test `Purse` does it, and both checks pass then:

```csharp
int AskPartner(Partner from, Partner to, int x)
{
    if (deep == 3) throw new InvalidOperationException("partners ask each other too deep");
    long usual = to.Limits.Fuel, gives = Math.Min(usual, from.Store.Fuel / 2);
    to.Limits.Fuel = gives;
    deep++;
    try { return (int)to.Plugin.Call("answer", x); }
    finally { deep--; to.Limits.Fuel = usual; from.Store.Fuel -= Math.Min(gives, gives - to.Store.Fuel); }
}
```

## What broke in one store, beside its design

Most rows of the table are what a store is. Two are faults:

**3. A script engine stays in the middle of a stopped script.** While a partner waits for the player, a script runs into its limit. `Restore` is an error then ("a call into the store is paused"), so the engine does not go back to what `Remember` kept. The game gets an `InvalidOperationException`, and the next script runs in the engine that was cut off, where a script without `Remember` would be refused (`ScriptHost.cs`, `Stopped`).

**4. A trap of another plugin counts as one's own.** `IsOwn` compares the stores and not the instances (`GuestMemory.cs`). So in one store `[GuestCanFail]` does not catch the trap of the partner that was asked.

## Memory after an hour

216,000 frames, all five in each, .NET 10:

| | Shop, C | Race, Rust | Quiz, QuickJS | Farm, Lua | Garden, Kotlin | All in C# |
|---|---:|---:|---:|---:|---:|---:|
| after a minute | 168 KB | 1,236 | 2,499 | 1,278 | 7,715 | 12,568 |
| after an hour | 168 KB | 1,236 | 2,499 | 1,278 | 7,715 | 12,570 |

In one store it is 12,862 KB in the store and 7,709 in C#, also flat. Neither engine nor C# keeps an object of the game that the frames forgot.

**What a store costs:** 1.2 to 1.6 MB, nearly all for `Limits.Registers`. With `Registers = 1 << 14` all five run as before, and it is 0.1 to 0.3 MB. The number counts in no limit. `docs/security-check.md` names this setting, for a page about something else.

| .NET 10, memory in C# | 5 partners | 20 partners |
|---|---:|---:|
| a store each | 12.2 MB | 42.9 MB |
| a store each with `Registers = 1 << 14` | 6.2 MB | 24.9 MB |
| one store | 5.9 MB | 19.1 MB |

## What a frame costs

IL2CPP on one core of a cloud machine, the best of 10 rounds of 100 frames. Each partner moves 50 things and calls the game three to five times.

| | 5 partners | 20 partners |
|---|---:|---:|
| a store each | 1.35 ms | 5.47 ms |
| one store | 1.32 ms | 5.52 ms |

It grows with the number of partners and with nothing else. Of the five, C takes 0.003 ms, Rust 0.02, Kotlin 0.09, Lua 0.33 and JavaScript 0.89. A cheap phone takes five to six times as long by [what was measured there](../languages.md#on-a-cheap-phone), so four partners in JavaScript would fill a frame of 60 a second. The worst frame is the sum of all `Limits.Fuel`: twenty partners with the ten billion steps that `Limits` begins with are minutes.

## What a page has to say

1. **A store and a host for each partner,** with `Limits` that fit: `Fuel` for a part of a frame and not the ten billion, `Bytes` for what the partner was promised, `Registers = 1 << 14`.
2. **One store is for modules that belong together,** such as a program and its libraries. They share memory, steps, waiting and their end.
3. **Partners meet only in the game.** They share an object by its class, so `Hero.Name { get; set; }` is one name for all. A partner that may only look gets a class without the setter.
4. **When partners may ask each other,** count how deep, and take the steps from the one that asks: the code above.
5. **Who lets go of a partner tells those that wait for it.** Their tasks do not end by themselves. End them with an exception, and `[GuestCanFail]` hands it over.
6. **A plugin with two classes needs a world of its own.** Each `.wit` file has a world that imports one class. In C and Rust this works, with `game.wit` and `shop.wit` in the folder `deps`:

   ```wit
   package my:shop;
   world shop { import guest:game/game; import guest:shop/shop; }
   ```

   `Hero` is a type of its own in each file then: `shop::dress(&hero)` does not take the hero of `game::make()`. Scripts do not have this difference.

## Not tried

Mono, ARM64, a real phone, Dart and Java, partners on threads of their own, and `[GuestExports]` between partners.
