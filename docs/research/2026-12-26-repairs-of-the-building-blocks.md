# Repairs of the building blocks after the ninth round of attacks

2026-12-26. [The attacks](2026-12-26-attacks-on-the-building-blocks.md) had 63 checks, and 32 failed. All are repaired, and `known.txt` of [test/AttackBlocks](../../test/AttackBlocks) is empty. The numbers are those of that report.

| | Now |
|---|---|
| 1. `openScreen(name, null)` ended in an error | `null` is allowed where `game.d.ts` allows it. The button Play of the template works |
| 2. Two quick touches paid twice | A touch belongs to the view that the player saw. One touch waits at a time, and it is dropped when the script changed the view meanwhile |
| 3. A window that nobody could close | `End` takes away what the game draws, also when the script or the player closed it in that frame |
| 4. A script that kept the player | Five seconds of peace after a close, `SecondsAfterClose`. A touch ends them. The store opens after a no only for a touch, and `openScreen` works ten times a minute |
| 5. Gifts without an end | `giveItems` is there only with the clock of a server. `Begin` refuses to start without that clock |
| 6. Preview, check and phone said different things | One list, `EventRules.Takes`, says which arguments are names, texts and numbers. All three read it |
| 7. The number of an account could be found | `IEventFacts.Secret` goes into the mix, which is SipHash-2-4 now |
| 8. An event that was over still took and gave | Each function throws. One store is open for a game, also across events |
| 9. Groups changed at the login | The first number is saved and stays |
| 10. Two events shared a window | `ShowView` says whose it is |

The smaller ones: `DemoGame` has its button to close above the parts; 300 countings a day, saved ten at a time; a field that repeats its text is not heard; no letter is cut in half; `has` knows `gone`.

## A price belongs to the button that says it

`pay` had no limit and asked nobody. Now a button of a view, and the first button of `showWindow`, can have a `price`. The game draws it. `pay` goes through without a question only after a touch on a button with that price, once, within 30 seconds. Else the script stands still in its line and the game asks, through `IEventGame.AskToPay`.

- **A no is an error in the line with `pay`,** and no `false`. An author who forgets to look at `false` gives things for nothing. Nothing behind a line that throws runs.
- **It does not go home as a failure:** a player who does not pay is none.
- **`CoinsWithoutAsking` counts for one start of the event,** not for a day. It is 0.
- **`buy` got the same idea in a weaker form.** The store asks by itself, so the first time needs no touch. After a no it does.
- **`openScreen` got no price.** The game knows what a screen can spend, and the script does not. The pages say to keep such screens out of the list.

## What changed for whoever wrote an event before

- `giveItems` is missing in a game without `ServerClock`. The templates use `giveReward`. The template *Message* with a gift that repeats gives once a day now, and not at each start.
- A window that comes just after a close waits. The panel says so in its log.
- A text in a fact of `track` is a name, with no spaces and no capitals.

## What it cost

17 to 23 KB in a game, 10 to 15 before: [the table](2026-12-26-building-blocks.md#in-the-download-of-a-game). Most of it is the new checks. `Dictionary.Keys`, used once, had brought some more, and went out.

## What the tests found besides

- **`used(id)` with one parameter ended the event**, because the game gives two values and `Script.Call` refuses more than a function takes. Each author who leaves out what is not needed would have met it. `Script.Takes` says how many it takes now, and the host gives no more.
- **The preview gave a silent no for a wrong draw under a name that was used before.** The random calls found it: they cover 24 functions now, and not only those of version 2.

7,200 random calls with each of six seeds: preview and game gave the same answer and the same view each time.

## What was not tried

- A phone, a running Unity, the UI of a real game.
- Whether five seconds and thirty seconds feel right. Nobody has played with them.
- A person who reads Turkish in the preview's own question for coins: it is English there, as the store of the preview is.

## What stays

- A touch is lost when something in the game changes the view in the same frame, such as a level that is won. The player touches again.
- A hostile author can put a sentence into the *name* of a fact, with `-` for spaces. `track` guards against a slip and not against intent.
- Two events at a time still share the badge, the offer and the windows of version 1. A game that wants that gives each event an `IEventGame` of its own.
