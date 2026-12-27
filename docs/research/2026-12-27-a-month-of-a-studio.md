# A month of a studio

2026-12-27, on .NET 10, Linux x64. [test/Month](../../test/Month/README.md) plays thirty days in two and a half minutes: 31 steps of a team through the real tools, and 678 starts of the game on ten phones, with 1,586 windows, 839 gifts and 21 purchases. The game was killed 51 times in the middle of a save. At the end each phone is held against the calendar of the team.

**Nobody got anything twice, and nobody paid for nothing.** That held from the first run on. What the month found is what no attack on one event sees: events beside each other, and days that are not those of UTC.

## Found, and repaired

The runs showed 4 and 5. The others came up while the phone and the team were written: whoever wants twenty events at a time meets them before the first run.

1. **There was no way to run twenty events.** The sample ran one, and its page said that more need "a list of names on your server". `UnityEvents.cs` runs all of them now, with one file for all orders, `all.json`.
2. **A badge, an offer and a window did not say whose they are.** A game with one object behind all events could not tell which event the player touched. Each call has the name of the event now.
3. **Two events could open a window at the same time.** The second one took the place of the first, whose answer then never came. One window or view is open for a player now, and the others wait. The peace after a closed window counts for all events too.
4. **The daily reward broke rows that were none of the player's fault.** Its days are those of UTC. Somebody in Los Angeles who comes at 15:54 on one day and at 16:39 on the next one skips a day of UTC, and began again at day 1. One missing day of UTC is forgiven now, which is exactly what such a player needs: two visits on days of their own that follow each other are less than 48 hours apart.
5. **A message with a gift for each day asked again on the same day.** The player said yes, and nothing came. It asks once a day now.
6. **An order for testers in the folder of the players took the event from the players.** The phones refuse the channel, and the order before is gone. The tools refuse such an order now.
7. **The days since the first start came from the clock of the phone,** also when the server had said the time. A race with `minimumDays` could begin too early on a phone whose clock is ahead.
8. **A window stayed on the screen when its event ended,** with buttons that did nothing. The host takes it away now, and the badge and the offer with it.

9. **The treasure came again at each start,** and gave nothing the second time. That is the fault of 5 in another template. A reader who played a designer led to it. The month had played it, and its judge did not say so: it asked for a gift after each yes of five events only. It asks for four more now, all of the treasures among them, and finds the old fault when it is put back.

## Seen, and left as it is

- **A row can break when the system kills the game between the gift and the note about it.** The gift comes at the next start, and the row begins again; a treasure asks once more, and brings nothing new. The two saves follow each other at once, so this is rare outside of a test that aims at it.
- **Who writes nonsense over what an event gave** loses that event on that phone. Nobody else notices.
- **A phone behind a slow CDN** has a new event, and also an order to take one back, as late as the CDN. The page says to let a CDN keep an order for a minute.
- **`daily` gives at a start of the game.** Somebody who leaves the game open for two days gets one gift.
- **Two people who publish the same event:** the later number wins, and the signer cannot bring the older one back. The first of the two learns that only when they look.

## Two phones for each player

The month runs three times now: with one phone for each player, and twice with two of them that take turns.

| On the server of the game | Rewards lost, or given twice | What the player notices |
|---|---|---|
| the bag | none | the second phone asks again and brings nothing, and has a row of days, races and reports of its own |
| the bag, and what the events keep | none | nothing |

With the names that givings had before, a count for each phone, the second phone lost rewards, and the month says so. Two phones that play in the same minute were not tried.

## Does the test see anything?

Eight faults were planted, one at a time, and each month with one ends in `WRONG`: two windows at a time, no peace, gifts that are not remembered, an end that a newer order does not change, a beginning that is not looked at, a report at each failure, the clock of the phone in place of the server's, an end that is not looked at. The two about the end were seen only after the phones also wrote down which events are open.

Four other sets of players gave no other fault.

## Not tried

Unity, a phone, a real CDN, players who share an account on two phones, a summer time that changes, and a server whose answers have no `Date`.
