# The team ships

2026-12-27, on the core at `76bb2ee4e`. A game with events, scripts and plugins from a server is with players. Version 2 of the app comes, an event goes wrong at night, a player misses a reward, a year goes by, and two people publish at once.

The tests are the parts `release`, `component` and `update` of [test/AttackGuests2](../../test/AttackGuests2/README.md), on .NET 10 with stand-ins for Unity. **No phone, no real CDN and no editor has run them.** What a team has to do stands in [A new version of the app](../new-version.md#a-new-version-of-the-app) and [When your game is with players](../../tools/scripts/docs/after-release.md).

## What broke, the worst first

**1. A compiled plugin takes the price for the count.** Version 2 of the app has the fields of a `[Guest]` struct in another order. A plugin made for version 1 still starts, and the game reads "30 for 2" where the plugin gave 2 for 30. With one field more, a list of three coins worth 7 reads as 5. Nobody gets an error. A plugin has the fields by their place, and its import says only that they are numbers. Scripts write the names, and are right or get an error. *Stands:* four lines in `known.txt`. The page now says never to change a struct. A repair is more than ten lines: the generator has a sum over all types for saved states, and the files for plugins could ask the game for the sum of each struct that they use.

*What became of it, the same day:* such a plugin does not start, and the error says "the struct bag has count:s32 price:s32 there, and here price:s32 count:s32". The plugins of this test are refused as they are, for `wit-bindgen` had always written the structs into them. Kotlin's build and our converter of components write them too now, and Go needs one command more. Where nobody wrote them, the game still cannot tell. The game reads them once, when the plugin starts, and looks only at the functions that the plugin imports or offers. That takes 0.12 ms for a plugin with two interfaces, five types and some forty functions, and no time in a call (IL2CPP, x64, `test/Guests/Shapes.cs`). It takes 5.0 KB of code and 1.9 KB of metadata in a game with compiled plugins, together 4.7 KB zipped, and nothing in any other game (IL2CPP, managed stripping Minimal).

**2. The page for a new version had no way to serve two apps.** Its last part spoke of saved starts only. Whoever followed it put the plugin for app 2 at the one address, and a new player with app 1 got `unknown import: game.gift` and no plugin. *Repaired:* the page has a folder and a *Signed Name* for each app, and the test follows it for a player who stays, one who updates, one who goes back, a new one, and a file in the wrong folder.

**3. No switch ended all events, and the obvious ways did half of it.** An empty `all.json`, or one without the bad event, stops it for who starts the game. Who plays keeps it until the app closes. To take one back needed a terminal and the key. *Repaired:* `{"stop":true}` in the place of the file ends all, also those that are open, and one whose module is still on its way.

**4. Two people with a copy each: the second upload takes the event of the first away.** `all.json` is one file. The event was gone for players, and neither of them heard of it. *Repaired:* `gather.mjs FOLDER ADDRESS` compares with what players have, and ends with 1.

**5. In one folder it could happen too.** Each one writes an order and then the list of all, and the slower one could write an older list. With four people in the same millisecond an event was missing in 23 of 300 rounds. *Repaired:* it looks again after it has written; 0 of 300.

**6. The second Play in the editor had no events.** `UnityGame` forgets its files at each Play, as I had built it a day before. Since then `Services` takes its folder for itself, and it was not let go: "being used by another process". That is for projects that keep static fields from one Play to the next, the default of Unity 6.6. The part `week` of the tests failed on the joined core because of it. *Repaired:* it closes them.

**7. Support could see that something was given last, and not when or what.** The file of an event had the last name and the names of all, without a time, a version or things. *Repaired:* it has the last 20 givings, as `2027-01-04T12:00:00Z v3 reward/chest 5 gem`. A game that shows this to support needs seven lines, which the page has.

**8. Modules stayed on the phone for ever, for players who come now and then.** An event that ended while they were away left its file: 18 files with 1.5 MB after a year. *Repaired:* the modules have a folder of their own, `event-modules`, and only those of events that are on stay.

## The five questions

| | |
|---|---|
| Which files does each player get? | Those in the folder of their app. After an update the first start needs a network |
| How long does a bad event stay? | One minute for who starts the game, six for who plays, when the CDN keeps `all.json` for 60 seconds. The kept module and a saved start change nothing: no event begins without an order from the server |
| Is the log enough for support? | For "was it given here, when, and what", now yes. For "why not", in part: the report on the server has the class of the error and the line, and never the player. A reward that the event did not offer leaves no trace |
| What stays after a year of weekly events? | 34 KB of modules, and 286 KB of notes for somebody who plays each event on three days, 135 KB for one week of three |
| Two who publish at once? | Safe in one folder. With two copies they have to ask before the upload |

## Seen, and left as it is

- **The notes are never cleared.** They keep a reward from coming twice when an event comes again. At this pace the 64 MB that `Services` allows last for two hundred years.
- **`{"stop":true}` is not signed.** Whoever can write on the server can keep events from players in any case, by taking the file away.
- **Between the question and the upload** somebody else can still publish. Only one place that uploads for all prevents that.
- **A component with a kept module asks no server,** so a plugin of your own has no switch but one that your game reads from its configuration. The page says so.
- **The files for the old app stay** when *Signed Name* changes, two for each name. The page has the line that takes them away.

## The mistake that I made on the way

`gather.mjs` got an `await` at its top level. `sign.mjs` loads it with `require`, which Node refuses then: the order was signed, `all.json` was not written, and the signer saw an error of Node. [The month of a studio](2026-12-27-a-month-of-a-studio.md) found it with 44 wrong lines; none of my own tests did.

## For the Mac session

1. How long iOS and Android keep `all.json` by themselves, with `max-age=60` and without any header.
2. `File.Delete` of a module that runs, on a phone and on Windows.
3. Play twice with *Reload Scene only*, with an event that saves.
