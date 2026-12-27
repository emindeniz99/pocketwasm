# When your game is with players

For the one who has the phone at night, the one who answers players, and the two who publish. It is for a game that runs its events with [`UnityEvents`](programmer.md#many-events-at-a-time).

## A bad event, at night

**End all events now, from a phone.** Open the page of your server or CDN where files are changed, and make this the whole text of `all.json`:

```json
{"stop":true}
```

It needs no key and no computer. Keep the text of before: put it back, and the events go on.

**End one event,** at a computer with the key:

```sh
node tools/scripts/mcp/approve.mjs EVENTS weekend --stop --key key.pem
```

Then put `live/all.json` and `live/weekend.json` on the server. This also brings the others back after a stop.

| Who | is rid of it after |
|---|---|
| somebody who starts the game | one minute: the CDN keeps `all.json` for that long |
| somebody who plays | six minutes at most: the game asks every five |
| somebody without a network | at once at the next start, for no event begins without the server. A game that is open goes on until it has a network, or until the end that the event had |

- **This holds only when your server sends `all.json` with `Cache-Control: max-age=60`.** Try it before the first release, with an event of your own. A CDN that keeps files for a day keeps the bad event for a day; most have a button that empties the cache.
- **The module on the phone does no harm.** No game begins it without an order.
- **Do not take the line out of `all.json` by hand.** Who starts the game is rid of the event, and who plays keeps it.
- **What players got stays with them.** Only your server can take it back.
- **A script or a plugin of your own, without `UnityEvents`, has no such switch.** The component runs the file that it kept and does not ask the server. Read a word such as `events: off` from your own configuration, at the start and every few minutes, and destroy the object with the component.

## "My reward is gone"

The game notes the last 20 givings of each event: when, which version, the name, and what. Let your button **Write to us** send that with the message, for the names of your last events:

```csharp
string Given(UnityGame game, string eventName)
{
	string kept = game.Load(eventName + "/given");
	return eventName + ":\n" + (kept == null ? "nothing" : string.Join("\n", game.Read<Given>(kept).last));
}
```

```text
weekend:
2027-01-04T12:00:00Z v3 reward/chest 5 gem
```

| You see | It was |
|---|---|
| the reward | It was given on this phone. Look into the bag on your server, by the name `weekend/reward/chest` |
| other rewards of the event, and not this one | The event did not give it. Look into `failed.txt` for this version: `node tools/scripts/reports.mjs failed.txt --events EVENTS` |
| `nothing` | The event never gave anything here: it had ended, the player did not fit its conditions, or they have another phone |

- **It is no proof.** A player can change every file on their phone. When a reward is worth money, only [your server](your-server.md) can say who got it, so let it keep each giving with its time.
- **An event that refuses says so in the Console only.** Players have none. The report on your server has the class of the error, without the player.
- The time is that of your server, when it sends `Date`.

## What stays on a phone

| | After a year with a new event each week |
|---|---|
| modules | those of the events that are on. The others go when the game has read `all.json` |
| what players got and saved | 290 KB, for somebody who plays each event. It stays, because an event can come again, and nobody may get its reward twice |
| the saved start of a script engine | two files at most, and the device may delete them |
| [modules of the component](../../../docs/new-version.md#a-new-version-of-the-app) | two for each *Signed Name*. They stay when you change the name |

Take a new name for each event, such as `weekend-2027-01`. The name of an old one is noted, and its reward is not given again.

## You update the app or the package

- **A new app needs no new events.** An event names the functions that it needs. A game without one of them does not begin it, so an event for the new app does no harm in the old one. [New building blocks, and older games](building-blocks.md)
- **A new package:** events that are on the server go on, and the phone keeps its notes, so nobody gets a reward twice. Copy the C# files of step 3 of [the way to a phone](idea-to-phone.md#once-with-a-programmer-1-to-5) anew from the same version. [All that a team has to do](../../../docs/new-version.md#you-update-this-package).
- **Events made with new tools** can need a function that the old app has not. It does not begin them. When players of the old app shall have them too, make them with the tools of the old package.

## Two people publish

**In one folder** nothing is lost: each order has its own number, and the higher one stays.

**With a copy for each,** such as with Git, the second upload takes the event of the first away, for `all.json` is one file. So before each upload:

```sh
git pull
node tools/scripts/gather.mjs EVENTS/live
node tools/scripts/gather.mjs EVENTS/live https://example.com/events/all.json
```

Leave `live/all.json` out of Git: the second line makes it. The last line says what players have and your folder has not, or `Nobody else has published: upload it.` It ends with 1 when something is missing, so a script for the upload can stop there. It also says when somebody has stopped all events.

- **The same event from both** has one number twice. Phones take the one that they saw first, and no other with this number. Git stops with a conflict in such a file: take theirs, and approve yours again. It gets the next number.
- **Upload the modules first,** `all.json` last. Never write over a `NAME.VERSION.wasm` that is on the server: a CDN keeps the old one for a year.
- The upload itself is one step after the question. When two of you upload every day, let one place do it, such as a job of your build server that does one after the other.

[The tests behind this page](../../../docs/research/2026-12-27-the-team-ships.md).
