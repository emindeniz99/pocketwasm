# What cannot come later

2026-12-31, before 0.1.0. A game ships this engine once, and players keep that app for years. Modules come from a server later. What only C# in the app can do does not. So: what does an app need from its first day that we do not have?

**Five things, all small, and none of them in the core.** Four are in files that a game copies, one is a line in `ScriptHost`. Each lack was tried with [a small program](2026-12-31-what-cannot-come-later/Gaps.cs) or read in the code. Nothing is built into the repository; [a patch](2026-12-31-what-cannot-come-later/kit.patch) has 2 and 4 as they were tried.

| | What an app of today can never do | Closes it |
|---|---|---|
| [1](#1-the-players-time-zone) | tell a plugin, a script or an event what time it is where the player is | one method in `Phone.cs`, one field in `Facts` |
| [2](#2-a-plan-that-can-name-an-app) | give one version of the app, or one system, another version of a plugin, as the report says it should | a field and some ten lines in `LivePlugins.cs` |
| [3](#3-events-that-a-server-can-play-again) | play again on a server what an event did with random numbers | one field in `UnityEvents.cs`, and a wrong sentence to repair |
| [4](#4-limits-in-the-plan) | give a later plugin more memory or steps | two fields in `LivePlan.cs`, two lines in `LivePlugins.cs` |
| [5](#5-an-engine-that-asks-for-more) | run a later script engine that asks `ScriptHost` for something new | one line in `ScriptHost.cs` |

**All five were built the same evening**, with the three lines for the check list and the text of `0/0` in Lua. In the plan the limits have no ceiling, the owner's choice: [the decisions](../decisions.md). The rest of this page is as it was before that.

And [three lines for the check list](#three-lines-for-the-check-list), without code.

## Before 0.1.0

### 1. The player's time zone

**Without it.** "Happy hour from 20 to 22", "your gift at midnight" and "come back tomorrow" cannot be right for a player far from Greenwich. In a summer evening of New York, at 20:00, `getHours()` says 0 and `getTimezoneOffset()` says 0. Lua has no `os`. `facts()` has language, country, platform, app and days. A server can guess the zone from the address of the phone, and is wrong with a VPN, and in countries with several zones.

Our own templates suffer from it already: [a row of days forgives one day](../../tools/scripts/docs/five-events.md#what-each-one-needs-from-your-game), because "whoever lives far from Greenwich and comes once on each day of their own can miss one of ours".

Others have it. [Metaplay](https://docs.metaplay.io/feature-cookbooks/in-game-events/configuring-liveops-events) lets each event run by UTC or by the time of the player. WASI has [`utc-offset` for a moment](https://github.com/WebAssembly/wasi-clocks/blob/main/wit-0.3.0-draft/timezone.wit), still marked as unstable. MoonSharp takes the zone of the device, and somebody [asked for a way to set it](https://github.com/moonsharp-devs/moonsharp/pull/191).

**The smallest thing.** A method in `unity/Samples/JavaScript/Phone.cs`, which takes a moment because of summer time:

```csharp
/// <summary>So many minutes the player's clock is ahead of UTC at this moment, in milliseconds since 1970. -240 in New York in summer.</summary>
public int MinutesFromUtc(double at) =>
    (int)TimeZoneInfo.Local.GetUtcOffset(new DateTime(621355968000000000 + (long)(at * 10000), DateTimeKind.Utc)).TotalMinutes;
```

For events `public int minutesFromUtc` in `Facts` of `EventBlocks.cs`, filled in `UnityGame.Facts`, with its line in `game.d.ts` and in the stand-ins. And "time zone" in the line **The phone** of [the functions to give before the release](../live-game.md#functions-to-give-before-the-release).

**Leave `Date` in UTC.** Then a script does the same on a phone and on a server, and the zone is one more answer of the game. A player can turn the zone as they can turn the clock: the server still decides which day it is, and the zone moves that by 14 hours at most.

**Costs** 0.4 to 1.2 KB zipped in a game that copies the file, nothing in others (ARM64, `-Os`, Minimal and High, [zone.sh](2026-12-31-what-cannot-come-later/zone.sh)).

**Test.** `TZ=America/New_York`, a day in July and one in December: -240 and -300. As IL2CPP code for ARM64 on Linux it says so. **Not tried on a phone:** Android and iOS keep their zones elsewhere, so look at it once on both, and in a browser.

### 2. A plan that can name an app

**Without it.** The report of a failure says `apps: 2.1 (38), 2.0 (3)` and the phones, and then nobody can act on it. A plugin that breaks in app 2.1 alone, or on iOS alone, goes off for everybody. A line of `live.json` is chosen by the parts of the engine, by the functions of the game and by percent. App 2.0, 2.1 and 2.2 have the same of all of these, so no plan can tell them apart, whatever the tools learn later.

[A folder for each app](../live-game.md#apps-of-different-ages) would do for versions, but a team has to choose it before it builds that app, and our page advises one folder for most. The address is the same on iOS and Android. [Firebase Remote Config](https://firebase.google.com/docs/remote-config/parameters) has conditions for the version of the app and for the system.

**The smallest thing.** `Lacks` takes the words as an argument already. So `LivePlugins.cs` only has to give it more of them:

```csharp
// What else is true of this phone, in words of yours, such as slow or tester.
public string Words = "";

string lacks = one.Line.Lacks(Module.Parts + Known(), …

// SystemWord: " ios", " android", " web" or " other", by the defines of Unity.
string Known() =>
    " app-" + Application.version.Replace(' ', '-') + SystemWord + (Words == "" ? "" : " " + Words);
```

The first line that fits wins, so no "not" is needed: a line for `app-2.1` above the others gives that app the version before.

| Shop 5 breaks in app 2.1 | 2.0 Android | 2.1 Android | 2.1 iOS | 2.2 iOS, "slow" |
|---|---|---|---|---|
| today, a line that needs `app-2.1` | 5 | **5** | **5** | 5 |
| with the words | 5 | 6 | 6 | 5 |
| the line needs `app-2.1` and `ios` | 5 | 5 | 6 | 5 |
| the line needs `slow` | 5 | 5 | 5 | 6 |

6 is the code of version 4 under a number of its own, for the kit remembers by number which lines it passed over. `publish.mjs` can learn to write such a line at any time. The decision *one list of words and no fields* stays as it is. To give one app no plugin at all needs two lines more: `off` counts for all today, before anybody looks at `needs`.

**Played** on the kit's own stand-in for Unity, with the patch: a line that needs `app-2.1` or `other` is taken there, and one that needs `app-0.0`, `ios` or `slow` is passed over. All 125 checks of the kit hold. The first sketch put a blank behind the last word, and two of them failed: an empty word in the list makes a need of `""` true.

**Costs** a few hundred bytes in a game that takes the kit, not measured. **Test:** the lines of the patch, in `samples/live-game/test`.

### 3. Events that a server can play again

`Seed` and `Clock` are on their way into `ScriptHost` and `Script`. Two places are still open.

**`UnityEvents.cs` makes the script itself,** in a private method of a sealed class, and neither sets the seed nor tells it. A game that copies it as our page says gets another start of `Math.random()` each time, and nobody can say which. The same with `EventHost.Draw`, which chooses the prizes and which a game may replace: behind `UnityEvents` nobody reaches it. One field closes both:

```csharp
/// <summary>Gets each event before it begins: for script.Seed, which your server needs to play the event again, and for host.Draw.</summary>
public Action<string, EventHost, JzScript> Prepare;
```

called in `Begin`, in front of `one.Host.Begin(one.Script)`.

**A sentence is wrong for plugins in Unity.** The new text of `docs/script-host.md` says that a plugin without a script engine does the same each time, unless you give it the time or random numbers. But the component gives each module both, `app.time` and `app.random` (`WasmBehaviour`, its constructor). The same plugin asked twice said 1793218590 and 481615001. A HashMap of Rust or Go begins with such bytes. The way out exists: functions of the game under the same names take the place of ours. So it needs a sentence and two lines, and no code:

```csharp
plugin.Imports.Add("app", "time", "i:l", c => nanosecondsOfYours);
plugin.Imports.Add("app", "random", "ii:", c => { … });   // place and length, from your seed
```

With them the plugin gave the same twice.

**Costs** some 100 bytes, not measured. **Test:** two events with one seed in the stand-in for Unity, as `samples/scripts/host/Tests.cs` has it without Unity.

### 4. Limits in the plan

**Without it.** The page of settings says: read *Million Steps* and *Memory Megabytes* from a file of your server. The kit has such a file and does not look. The class on its page says `MemoryMegabytes = 4`. A plugin of next year begins with 6: `could not start it: Limit: memory too large: it begins with 6 MB, above Limits.Bytes`. That counts as a failure, twice on each phone, sends a report, and no server can ever change it. The other way round, a plugin that holds cheap phones up cannot be given fewer steps. [Extism](https://extism.org/docs/concepts/manifest/) has the most memory in the manifest beside the plugin. Events need nothing: 16 MB and 20 million steps are enough for what JZ makes.

**The smallest thing.** Two fields in `Line`, and two lines behind `one.Prepare(plugin)`:

```csharp
if (one.Line.millionSteps > 0) plugin.MillionSteps = one.Line.millionSteps;
if (one.Line.megabytes > 0) plugin.MemoryMegabytes = one.Line.megabytes;
```

0, or a plan of before, is what `Prepare` says. `live.json` has no signature, so who holds the server can raise the limits of a plugin that you signed. They could switch it off before; now they can also let it hold the game up.

**Played** with the patch: a plugin of 6 MB runs with `"megabytes": 8` and not with 5 or without the field. The steps were not played.

**Costs** a few hundred bytes in a game that takes the kit, not measured. **Test:** the same, and an endless plugin that ends sooner with fewer steps.

### 5. An engine that asks for more

**Without it.** `app` and `http` answer a function that they do not have with -52, so a plugin of 2030 can ask and take another way. `guest`, which carries the script engines, does not: an engine with one new import, such as `guest.zone`, is refused by each app of today with `unknown import: guest.zone`. So each new wish of an engine makes a second file of it, and a server that knows which app gets which one.

**The smallest thing.** `.AddUnknown(Bridge)` in `ScriptHost.AddTo`. The engine then starts and gets -52. A form that changes its meaning is still called `guest-2` and still refused, as decided.

**It is an insurance and no need of today,** the lightest of the five. The plan of the kit then takes each function of `guest` for one that is there, as it does for `app`: the engine has to ask by itself. In Unity an engine could ask under `app`, where the answer is there; a program that follows `docs/scripts.md` has no `app`. **Costs** one entry in a table. `tools/forms.py` will ask for a look. **Test:** [three lines](2026-12-31-what-cannot-come-later/Gaps.cs), `NewEngine`.

### Three lines for the check list

They belong into [the week before the release](../live-game.md#the-week-before-the-release), for they are C# of the game that no download brings:

- **Tell your crash reporter which plugins run.** In `Prepare`: `shop.LowestVersion` is the version. When a phone ends the app because its memory is full, no line of C# runs any more. The kit sees that at the start of a new version only, up to its first frame.
- **Scripts as text have no switch, no way back and no first ten percent,** unless you write them. The kit says that it does not take them; `unity/first-script.md` says "load it with `UnityWebRequest` and give it to `Run`", and not this.
- **What a server shall play again, the game has to send:** the version of the engine and of the script, the seed, each call with its time, each answer. The engine has all that a game needs to write it down (`Imports.Each`, `TypeOf`, `Seed`, `Clock`).

## Can come later

| | Why |
|---|---|
| **The same NaN on all devices** | A tool can put it into the module: one comparison behind each operation. Tried by hand: `0/0` has the bits `fff8…` on x64 and `7ff8…` on ARM64, and the cleaned one `7ff8…` on both. So the decision *only when a game asks* holds, with a better reason than before |
| **Lua writes `0/0` as `-nan` on a server and as `nan` on a phone** | Found here. A text that differs is worse than a bit that does: it can go into a save or a sum. JavaScript says `NaN` everywhere, and its numbers have the same bits. The repair belongs into `lua.wasm`, some lines where it writes a number, and an engine comes from a server. Do it before a server compares |
| Time and memory of a plugin on a phone | The plugin asks `app.time` itself, a script `performance.now()`. Its function of each frame hears how many seconds passed, so it knows when it was cut in pieces. The numbers go home through the game's own statistics |
| A profiler and a debugger for scripts | For the team's own builds, which get the new package. Not for the phones of players |
| Playing a failure again on a computer | What was said [on 2026-12-28](2026-12-28-design-skip-and-sql.md) holds: `Imports.Each` is the hook, and a recorder is C# for test phones |
| `require`, `import`, `Intl`, date and clock for Lua | All in the engine. `guest.time` is there for Lua too, it only does not ask |
| Sine and power from C# | Only `Dart.cs` takes them from C#, where each system has its own last digit. `alone.mjs` puts them into the plugin. The core has the square root alone, which IEEE 754 fixes. [Factorio](https://forums.factorio.com/viewtopic.php?p=380343) had this fault with `math.sin` between Windows and Linux |
| Answers by the version of the app from a server that thinks | `Place` and `Address` are fields, and the game can put `?app=` behind the first one |

## Not for us

| | Why |
|---|---|
| A second public key in the app | A second copy of the one key does the same when it is lost. When it is stolen, an app of before still trusts it, with one key or two, and the thief needs the server as well |
| A clock or a zone inside of the core | It would make two phones differ without anybody asking for it |
| Threads, sockets, a camera | [Decided on 2026-12-28](2026-12-28-what-others-give.md), and nothing new speaks for them |
| Any delegate of the game for a script, or repairs without a line in the code | xLua and ILRuntime need both prepared before the release as well: [CSharpCallLua](https://github.com/Tencent/xLua/issues/24), [adapters for delegates](https://ourpalm.github.io/ILRuntime/public/v1/guide/delegate.html). [The open door](../open-door.md) and [the line for a repair](../repairs.md) are our answers |
| A place for a key and an end date in each file, as sqlitehost has them | Events have an end and a serial number; plugins have a version and the switch |

## The life of a live game, step by step

Where nothing stands behind it, we have it and looked at the code.

| Step | |
|---|---|
| the first start, and no network at it | *Comes With*, and the game without the plugin |
| an event starts | by the time of the server. By that of the player: **gap 1** |
| a bug in the script of a million phones | the switch, `--back`, the version before by itself. In one app only: **gap 2** |
| a player who cheats | [the page for the server](../../tools/scripts/docs/your-server.md) |
| "I lost my reward" | the last 20 givings, with version and time |
| a server repeats what a player did | `Seed` and `Clock`, and **gap 3** |
| a slow phone | 2 ms a frame, the start over many frames. Fewer steps from a server: **gap 4**, a word `slow`: **gap 2** |
| an app that was updated, with old states | refused and begun anew |
| a rollback; two versions at a time | `--back`; a store for each |
| the wrong clock | the header `Date` |
| a crash that says nothing | the start of a version only: a line for the check list |
| names and versions of functions | `needs`, `has`, `hostVersion`, -52. For engines: **gap 5** |

## What was not looked at

A phone, an iPad, Unity's editor. Wasmer, wasm3, WAMR, Wasmi, NLua, Jint, Luau and Figma's plugins: nothing is said about them here. Of Wasmtime only [its page about the same result twice](https://docs.wasmtime.dev/examples-deterministic-wasm-execution.html), whose five points we have or have decided. The issues of MoonSharp were read as a list, those of xLua by a search. Of puerts and HybridCLR only what other projects of the maintainer noted. The numbers of cost for 2, 3 and 4 are guesses.

## Run it again

```sh
docs/research/2026-12-31-what-cannot-come-later/run.sh OUT      # .NET 10 and wasm-tools
docs/research/2026-12-31-what-cannot-come-later/zone.sh         # what bench/size.sh needs, some minutes
git apply docs/research/2026-12-31-what-cannot-come-later/kit.patch && samples/live-game/run.sh
```

With `ARM=` a folder with .NET 10.0.16 for ARM64, `QEMU=` and `ROOT=` those of `bench/arm64.sh`, `run.sh` also asks for `0/0` there. All ran on 2026-12-31 on x64, ARM64 in the emulator.
