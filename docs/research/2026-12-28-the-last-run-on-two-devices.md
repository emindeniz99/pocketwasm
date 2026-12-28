# The last run on two devices

2026-12-28, the core at 33bdc450c, on a Moto G Play 2024 with Android 14 and an iPad Pro 11" with an M5. Unity 6000.3.27f2, IL2CPP, ARM64, Release, stripping level Minimal.

**The engine is right on both devices: every part of the whole trial, and all 52 plugins and programs that come years after an app with *Tiny*.** But a new project cannot run scripts by its own first page: *Tiny* is the default now, and QuickJS and Lua each need a tick that *Tiny* leaves out. [That comes first](#what-has-to-be-repaired).

| Step | Moto | iPad |
|---|---|---|
| 1. The whole trial, with *Full* | 23 of 23 parts right, one of them in a second run, after a repair of the test | **23 of 23 right** |
| 1 and 2. The app of *Tiny*, and what comes later as files | **52 of 52 right** | **52 of 52 right** |
| 3. Speed against [the last round](2026-12-27-the-last-round.md) | QuickJS in half the time, an event that starts again in 0.38, two things slower | QuickJS in half the time, an event that starts again in 0.42, one thing slower |
| 4. The kit for a live game | **right in all 18 steps** | **right in all 18 steps**, in the evening |
| 5. The six functions of `Phone.cs` | **all six work** | five work. An iPad cannot vibrate, and the call does no harm |
| 6. The whole trial as 32-bit code | **23 of 23 right** | |

The devices stayed at 26 to 29 °C (the Moto's battery; the iPad does not say) and reported no heat.

## What has to be repaired

**1. Scripts do not start in a new project.** Repaired the same day in 474793f99, and [tried in a real editor](2026-12-28-a-new-project-in-the-real-editor.md). [first-script.md](../../unity/first-script.md) says: tick *One class for all guests*, *Apply*. With the ticks that a new project has since *Tiny* is the default, both devices said, with a component that has `quickjs.wasm`:

```text
WebAssembly: quickjs: could not start it: Unlinkable: unknown import: wasi_snapshot_preview1.clock_time_get. This is WASI: take the class Wasi or Services
```

- **The smallest way to see it:** a new project, the package, that one tick, and the sample *JavaScript*. The sample itself was not played; the app here starts QuickJS with the same lines.
- With the tick *WASI* as well, the script runs.
- **Lua has the same with *Exceptions*.** The editor says it by itself when the package comes into a new project, for its own `Engines/lua.wasm`: `Malformed: the module needs a part that WASM_NO_EXCEPTIONS took out of this build. It is the tick "Exceptions"`.
- The tick could bring both parts with it, as *Needs* does for others. That is for who knows the part.

**2. The trial could not be built.** `unity/Trial/make.sh` makes a new project, which now gets *Tiny* too, and its tests need all parts: `ReadyCode.cs: 'Function' does not contain a definition for 'Regions'`. Repaired: the project says from the start that its ticks are chosen.

**3. A test expected the wrong error.** WASI 0.1 makes two links to see that a plugin does not follow them. Android's shared storage has none and says so with error 13, and the test knew 1, 38 and 95. Repaired, and run again on the Moto: 1,483 tests, 0 wrong.

## What a server brings later

An app with *Tiny*'s ticks and nothing else, and 52 plugins and programs as files: `test/Later`, with every program that it has. Right: 52, wrong: 0, not tried: 0, on both.

| The slowest | Moto, ms | iPad, ms |
|---|---:|---:|
| `python`, a script | 2,761 | 316 |
| `words-javy`, JavaScript in the program | 793 | 86 |
| `javascript`, QuickJS with a script | 776 | 84 |
| all 52 | 10,700 | 1,300 |

Each time is one run, with reading and checking the module.

## Speed

**Slower than in the last round:**

| | Moto | iPad |
|---|---|---|
| QuickJS from its kept start, with its first script | **25.1 → 31.9 ms**, six starts each | 4.8 → 5.8 ms, one start each |
| Lua `fib` | 34.3 → 36.7 ms (1.07) | 1.01, the starts overlap |

**The kept start is slower because of the new QuickJS, not the core.** The app of now with the engine of the last round needs 25.8 ms, with its own 32.0, three starts each by turns. The kept file is smaller than before (204 KB for 219). The first start takes 113 ms where it took 103, for the same reason: the new engine has 813 KB, the old one 620.

**Faster:**

| | Moto: before | now | | iPad: before | now | |
|---|---:|---:|---:|---:|---:|---:|
| a game in QuickJS, mean of nine, ms | 308 | 173 | **0.56** | 37.1 | 20.0 | **0.54** |
| a call from QuickJS into C#, µs | 26.1 | 20.6 | 0.79 | 2.69 | 1.99 | 0.74 |
| a game in Lua, mean of nine, ms | 104.5 | 104.5 | 1.00 | 12.8 | 12.8 | 1.00 |
| an event that starts again, mean of five | | | **0.38** | | | **0.42** |
| an event for the first time, mean of five | | | 0.86 | | | 0.90 |
| eight programs in C, mean | | | 0.97 | | | 0.99 |

**The second start of the same event takes 0.28 of the first** on both devices, 2.2 to 5.6 ms on the Moto.

**With *Fast JavaScript* and *Fast Lua*,** the same nine games:

| | Moto: without, ms | with | | iPad: without, ms | with | |
|---|---:|---:|---:|---:|---:|---:|
| a game in QuickJS | 173 | 36.4 | **0.21** | 20.0 | 4.2 | **0.21** |
| a call into C#, µs | 20.6 | 7.7 | 0.38 | 1.99 | 0.70 | 0.35 |
| a game in Lua | 104.5 | 19.2 | **0.18** | 12.8 | 2.1 | **0.16** |
| a call into C#, µs | 20.0 | 5.3 | 0.26 | 1.93 | 0.49 | 0.25 |

## The kit for a live game

The app has the kit as [the page](../live-game.md) builds it in, `ShopPrices` out of the page itself, *Tiny* with *Signed modules*, and a small server on a computer in the same network. What the player sees is a price: 10 without a plugin, 100 with version 1, 200 with version 2.

| What happens | The player, on the Moto |
|---|---|
| the first start | version 1, within about a second |
| version 2 is published while the game plays | plays on with version 1. The next start has version 2 |
| version 3 breaks at its start | version 2, in the same start, and a report |
| the start after that, and the third one | breaks again, version 2 goes on. The third start leaves it alone |
| version 4 breaks in a frame | version 2, in the same start. For that one moment the price was that of version 4 |
| version 5 never ends, version 6 takes all memory | version 2, less than half a second later |
| version 7 has a changed byte | version 2, `the signature is wrong`. With the right file: version 7 |
| `--back`, while it plays | nothing to see: version 2 played already |
| `--off`, while it plays, when the player comes back to the app | the price without the plugin, at once |
| `--on` | **one start later than one thinks:** the first start only hears of it, the next one has the plugin |
| no server | version 7, and one warning |
| `{"off":true}` written by hand | the price without the plugin, at once |

Three reports came, for the versions 3, 4 and 5, each with the function. Those of 6 and 7 did not, for a phone sends three a day. The line about `--on` is not on the page yet.

**On the iPad** the same 18 steps came out the same, in the evening of the day. iPadOS asks its owner before an app may talk to the local network; until they allow it, Unity says `No Internet Connection`. An app that asks a server on the internet does not get this question.

**From a real CDN, over https:** the component with *Url* on `mappings.wasm` of the npm package source-map 0.7.4 at cdn.jsdelivr.net, 49 KB, in an app of a new project. Two starts on each device, each with the answer that Node gives for the same input: 0.47 s from the start of the component on the Moto, 0.27 and 0.23 s on the iPad ([Cdn.cs](2026-12-28-the-last-run-on-two-devices/Cdn.cs)).

## The functions of the phone

Called from a script in QuickJS, one after the other:

| | Moto | iPad |
|---|---|---|
| `language` | English | English |
| `battery` | 1 | 0.8 |
| `network` | wifi | wifi |
| `copy` | **pasted into the search field of another app:** `friend-code-4711 äöü` | read back by the app, not pasted by hand |
| `vibrate` | **really vibrates.** The phone's own record says 0.5 s, and its motion sensor swings by 0.4 m/s² in just that time and by 0.03 before | no error, and no motion: an iPad has no motor for it |
| `open("https://example.com")` | the browser shows the page | the call came back without an error; the page was not looked at |
| `open` with `http://` and `tel:` | refused, both | refused, both |

**The APK asks for** `INTERNET`, `ACCESS_NETWORK_STATE` and `VIBRATE`. Android grants all three at the install, and no player is asked. An app of the speed test, without `Phone.cs` and without a server, asks for none of them.

## As 32-bit code

23 of 23 parts right as `armeabi-v7a` on the Moto, the translated modules and the part with links among them. Android 14 shows its notice about old apps once, as [before](2026-12-27-32-bit.md).

## On an iPhone

An iPhone 14 Pro with iOS 27.3.1 had 90 seconds for us in the evening. The parts of the trial that decide whether the engine is right: **12 of 12 right**, in 35 s. They are the official tests in three ways, WASI 0.1, 0.2 and 0.3, components, the five events, the kept start, the speed and the engines for scripts. **What comes later as files: 52 of 52 right**, in 2.0 s. One start each:

| | iPhone 14 Pro | iPad, for comparison |
|---|---:|---:|
| a game in QuickJS, ms | 31.9 | 20.0 |
| with *Fast JavaScript* | 6.3 | 4.2 |
| a game in Lua, ms | 20.9 | 12.8 |
| with *Fast Lua* | 3.4 | 2.1 |

## What did not run

- **The whole trial with *Tiny*'s ticks.** Its tests do not compile without the other parts. For *Tiny* there is the app of step 2, and that is what ran.
- **The sample *JavaScript* and the first page about scripts, by hand in the editor.** What is said about them above comes from the same calls in an app.
- **`Phone.cs` for a player in another language,** and without a network.
- **The rest of the trial on an iPhone,** a phone whose processor has only 32 bits, a phone that gets warm, iOS older than 27.
- **The kit with a real server:** the one here is a page of Python in the local network, and the app was allowed to use http. Only one module came from a real CDN.

---

## How it was measured

- **The whole trial:** `unity/Trial/make.sh` with Python, and `run.sh`. The script asks for the stripping level High; that line was changed to Minimal in the project. The times of the games, of the calls and of the first and the kept start come from its report, as in the last round, whose reports are the column "before" (bd0e92a99).
- **The kept start** was too near to call from one start, so the apps of both rounds ran the parts `first-start` and `second-start` six times by turns.
- **The cores against each other:** bd0e92a99 and 33bdc450c in one app, made by [players.sh](2026-12-27-a-second-switch-from-csharp/players.sh) and [events.py](2026-12-27-the-last-round/events.py). Five starts each by turns, the median of the starts, and `~` where the starts of the two overlap. Both cores run the same modules here, so the new QuickJS is not in these two tables. [two.py](2026-12-28-the-last-run-on-two-devices/two.py) makes them.
- **The kit and the phone:** [Live.cs](2026-12-28-the-last-run-on-two-devices/Live.cs), [make.sh](2026-12-28-the-last-run-on-two-devices/make.sh), [play.sh](2026-12-28-the-last-run-on-two-devices/play.sh) and [server.py](2026-12-28-the-last-run-on-two-devices/server.py).

| | Moto: before, ms | now, ms | now / before | iPad: before, ms | now, ms | now / before |
|---|---:|---:|---:|---:|---:|---:|
| C loop | 70.6 | 69.5 | 0.98 | 11.4 | 11.9 | 1.04 ~ |
| C fib | 7.88 | 7.86 | 1.00 ~ | 1.1 | 1.06 | 0.96 ~ |
| C sieve | 30.8 | 29.9 | 0.97 | 3.46 | 3.43 | 0.99 ~ |
| C planets | 15.7 | 16 | 1.02 | 1.56 | 1.59 | 1.01 ~ |
| C matrix | 17.1 | 16.9 | 0.99 | 2.32 | 2.32 | 1.00 ~ |
| C checksum | 22.2 | 18.6 | 0.84 | 2 | 1.99 | 1.00 ~ |
| C sort | 10.6 | 10 | 0.95 | 1.25 | 1.22 | 0.98 |
| C particles | 11.4 | 11.5 | 1.01 | 1.6 | 1.55 | 0.97 |
| QuickJS starts | 38.9 | 36.5 | 0.94 | 6.31 | 5.85 | 0.93 |
| JS fib(20) | 96.6 | 95.5 | 0.99 ~ | 10.4 | 10.2 | 0.98 |
| JS 20,000 objects | 645 | 643 | 1.00 ~ | 67.2 | 66.3 | 0.99 |
| JS entities | 21.7 | 22 | 1.01 | 2.66 | 2.65 | 1.00 ~ |
| JS vectors | 21.4 | 21.4 | 1.00 ~ | 2.42 | 2.4 | 0.99 ~ |
| JS particles | 10.8 | 11 | 1.02 | 1.33 | 1.34 | 1.01 ~ |
| JS path | 18.8 | 19 | 1.01 ~ | 2.4 | 2.34 | 0.98 ~ |
| JS events | 35.1 | 35.1 | 1.00 ~ | 3.84 | 3.83 | 1.00 ~ |
| JS inventory | 16.7 | 16.7 | 1.00 ~ | 2.05 | 1.99 | 0.97 ~ |
| JS results | 18.7 | 18.6 | 0.99 ~ | 2.08 | 2.07 | 1.00 ~ |
| JS behaviour | 5.31 | 5.29 | 1.00 ~ | 0.646 | 0.634 | 0.98 ~ |
| JS parse | 17.5 | 17.5 | 1.00 ~ | 2.98 | 2.92 | 0.98 ~ |

Three days of an event with its code there, and "first" from the bytes of the module on:

| | Moto: before, ms | now, ms | now / before | iPad: before, ms | now, ms | now / before |
|---|---:|---:|---:|---:|---:|---:|
| event offer | 6.32 | 2.52 | 0.40 | 1.11 | 0.572 | 0.52 |
| first offer | 11 | 9.25 | 0.84 | 1.85 | 1.81 | 0.98 |
| event daily | 6.76 | 2.22 | 0.33 | 0.987 | 0.381 | 0.39 |
| first daily | 11.5 | 9.82 | 0.85 | 1.78 | 1.59 | 0.89 ~ |
| event wheel | 7.76 | 3 | 0.39 | 1.1 | 0.44 | 0.40 |
| first wheel | 11.7 | 10.3 | 0.88 | 1.8 | 1.57 | 0.87 |
| event questions | 7.93 | 2.75 | 0.35 | 1.12 | 0.388 | 0.35 |
| first questions | 12.1 | 10.6 | 0.88 | 1.88 | 1.66 | 0.89 |
| event hunt | 11.7 | 5.62 | 0.48 | 1.65 | 0.792 | 0.48 |
| first hunt | 16.6 | 14.4 | 0.86 | 2.51 | 2.18 | 0.87 |
| Lua start | 17.1 | 14.9 | 0.87 | 2.76 | 2.42 | 0.87 |
| Lua small script | 6.68 | 6.64 | 1.00 ~ | 0.769 | 0.761 | 0.99 ~ |
| Lua fib | 34.3 | 36.7 | 1.07 | 4.72 | 4.78 | 1.01 ~ |
| Lua objects | 325 | 330 | 1.01 | 34.6 | 34.2 | 0.99 ~ |
| Lua texts | 57.5 | 57.5 | 1.00 ~ | 6.22 | 6.15 | 0.99 ~ |
