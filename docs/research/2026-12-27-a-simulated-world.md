# A simulated world

2026-12-27, on .NET 10, Linux x64, four cores. [test/World](../../test/World/README.md) makes studios, servers and phones from one number, as FoundationDB and TigerBeetle test their databases. The C# of the core and of the sample is the real one. The clock, chance, the disk, the network, the player and the end of the app are made, and follow from the number.

**403,200 player days in 448 worlds, and no promise broke at the end.** The last long run, 302,400 days, had 266,463 starts of the game, 150,751 gifts and 13,497 purchases. The app was killed 16,548 times in the middle of a write, 39,700 starts ended without power, and 11,718 files were damaged. The other 100,800 days are what `run.sh` plays without a number.

## Found, and repaired

1. **A player could pay for nothing.** The offer of the template gets cheaper after half of its time. When that happened while the player looked at the window, the player paid the price of the window, the host had the new one, and did not count the offer as bought. It came again at the next start. Whoever bought it a second time paid and got nothing, for the reward had been given. The host knows the price of before now, and the template says the paid price again, so old modules and old apps are both right as soon as one of the two is new.
2. **One bad order kept all others away.** An end that is no date threw out of the loop over `all.json`, and no event behind it began, at each start of each player, until somebody changed the server. The tools refuse such an order. One written by hand, or by a tool of the team, gets there.
3. **The same for a file that another program had** at the moment when the order was read.
4. **An event could begin after its end, or before its begin, for one frame:** when the module took longer than the event, and when the first answer of the server had no `Date` and the clock of the phone was wrong. It could give something in this frame.

A fifth one came from reading while the phone of the test was written: `DemoGame` went on with an empty bag when it could not read the player's file, and the first gift saved it over the real one.

**What each fault says about the tests of before:** the month of a studio has offers whose price falls, and did not see the first one.

## Whether it finds faults

[`faults.py`](../../test/World/faults.py) plants 14, in `KeptFile`, `TwoPlaces`, `EventOrder`, `EventHost`, `UnityGame` and `UnityEvents`. All are found: eleven in the first world, the others in the second, third and fifth. A world takes some five seconds. Faults 2 and 4 of the list above are among them.

The test had faults of its own, and more of them than the code: about ten promises were unfair or badly kept at first. Among them was a disk that lost what was flushed, and one that ran out of room when it had plenty. Each looked like a fault of the engine until the smaller case was read. Three of them came up only after 100,000 days.

## How fast

100,800 player days took 127 seconds, and 164 with the events and the build. That is 5 ms for a day on one core. Nearly all of it is the engine: of 14.5 seconds of three worlds, 6.2 went into the first call of each event, 3.3 into checking modules that came new, 1.4 into finding kept ones, and 1.3 into the frames. The made outside is too cheap to see.

## Smaller cases

A case is a list: what the studio did, and each start with what goes wrong in it. `run.sh smaller` takes out halves, then single starts and steps, then each thing that goes wrong, as long as the same promise breaks. A phone with some 30 starts and a studio with 20 steps became one to three starts and one to five steps in most cases, after 30 to 140 tries.

## Can a studio switch everything off at once?

Yes, with two files, because events and plugins are two things:

| | One | All | Somebody who plays | Without a network |
|---|---|---|---|---|
| Events (`UnityEvents`) | `approve.mjs EVENTS NAME --stop` | `{"stop":true}` in place of `all.json` | is rid of it at the next look: five minutes, and what the CDN keeps | no event begins without the server. An open one goes on until its end or until the network is back |
| Plugins (`LivePlugins`) | `publish.mjs LIVE NAME --off` | `{"off":true}` in place of `live.json` | the same | the phone remembers *off*. One that has not heard of it runs what it knows |

The world tries the first line: after each stop that a phone has heard no event is open, and no event begins without the server. The second line has its own test in `samples/live-game`.

What is not there:

- **One switch for both.** It takes a value that the game reads from its own settings before it makes `UnityEvents` and turns `LivePlugins` on: a few lines of the game, and no change of the engine.
- **Anything for modules that a game starts by itself,** with `WasmBehaviour` or `ScriptHost`. The same value has to stand before these too.
- **A stop that stays.** `{"stop":true}` is not remembered. A CDN that hands out an older `all.json` after it brings the events back until the next look. Orders that were taken back one by one stay so, for a phone goes to no older number.
- **A way to reach a phone that stays without a network.** An open event has it until its end. So give each event an end.

## Not tried

- The models of the same promises, which another session writes, were not in the repository yet. The words here are those of this test.
- Two phones of one player, a bag on a server, an app with an older engine, plugins of `LivePlugins`: [the page of the test](../../test/World/README.md#what-is-not-in-it) says what has them.
- A phone. Everything here ran on .NET.
