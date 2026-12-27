# Money and cheating

2026-12-27, on the core at `986fc869`. A player with a rooted phone or a proxy, and an honest one with two phones, a sister, or a wrong clock. I held them against [security-check.md](../security-check.md), [net.md](../net.md), [guests.md](../guests.md), [the page for programmers](../../tools/scripts/docs/programmer.md) and the sample's host.

The tests are the part `money` of [test/AttackGuests2](../../test/AttackGuests2/README.md): 171 checks, 11 fail, from the 6 faults below. They ran on .NET 10 with a stand-in for Unity. The signed orders of events have [tests of their own](../../test/AttackOrder/README.md), which I ran again: 73, none wrong. I changed nothing in `src`, `plugins`, `samples` or `tools`.

**Repaired on the same day, all six:** the tests pass now, with four more. A gift without a name has a random name of its own, and not a number of the device with a count: two phones that share `Load` and `Save` would make the same one. The table and the text below are as I found it. [What your server has to do](../../tools/scripts/docs/your-server.md) is a page.

**In short:** the engine lets no number and no file out of its limits, and the host of the sample refuses every wrong amount from a script. What stands in files of the phone is the player's, and only comments in the code say so. **The worst faults hit honest players and not cheats.**

## What broke, the worst first

**1. The second phone of a player loses rewards.** The host names each giving by a count, `weekend/1`, `weekend/2`, and keeps the count in a file of the phone. The game has to give nothing for a name that it knows. Two phones count for themselves:

| | Phone 1 | Phone 2 |
|---|---|---|
| script | `giveReward("a", 5 gems)` gives true | `giveReward("b", 7 gems)` gives true |
| name of the giving | `weekend/1` | `weekend/1` |
| bag on the server | 5 gems | known already, so nothing |

The script saves that the player has it. A new phone does the same. It happens when `Give` goes to a server and `Load` and `Save` stay as `UnityGame` has them. With `Load` and `Save` on the server too, all was right (test `two phones whose Load and Save go to the server`). Only a comment of `IEventGame.Load` says that they belong there.

*Repair:* name the giving after the reward, `weekend/reward/a`, which is the same on each phone. A gift without a name needs a name that no other phone makes. Until then, a line on the page: whoever keeps the bag on a server keeps `Load` and `Save` there.

**2. One start with a wrong clock ends the daily events for a year.** A phone or a server says a date a year ahead, once. `daily`, `wheel` and `hunt` save that day, and return as long as `kept.day >= today`. The player gets nothing for a year, and the hunt shows a badge that counts down from 31 million seconds. `giveItems` does the same in the host (`day > kept.day`), so there one wrong hour of the server hits everybody who played in it.

*Repair, tried in a copy:* `kept.day >= today && kept.day - today < 2` in the three templates, and `day > kept.day || day < kept.day - 1` in `Give`. All four checks pass then, and an hour back still gives nothing. A cheat gains little: who can set the clock back can set it forward, which gives one reward for each day today.

**3. Two players on one phone share their files.** `UnityGame` keeps `weekend/given` without the player, although it has `Player`. Ada takes `welcome`; when Bob logs in on the same phone, he gets false.

*Repair:* put the player into the name of the folder.

**4. A file of the phone gives a million gems, past all rules.** `weekend/given` has what was on its way when the game ended, and `Begin` gives that without a look at `MostOfKind`:

```json
{"day":20000,"inDay":1,"giving":7,"ids":[],"open":[{"kind":"gem","count":1000000}]}
```

A sum guards the file against damage and not against a person: the code that computes it is open. The same file with `"inDay":-1000000` gave 189 rewards in a day, where the rule says 10. A player who has the bag in the phone too can write a million there at once. When the bag is on a server, this file is the way in.

*Repair:* `Check(kept.open)` before `Finish`, and take `inDay` only from 0 on. The server still has to count for itself.

**5. Yesterday's file of the event gives again and again.** `DemoGame.Give` remembers only the last giving of an event. With `weekend/given` put back 20 times, the same two rewards came 20 times: 205 gems and not 15. `DemoGame` says that it is for a try, and also "Make a class like it for your game".

*Repair:* with the names of fault 1, keep all of them.

**6. A game cannot say who asks.** `UnityGame.Request` sends an address and a body. It has no header and is not virtual. A server that gets `/events/taken` cannot tell one player from another, so it can check nothing. `docs/components.md` has such a place for programs, `UnityHttp.Before`.

*Repair:* a virtual method that gets the request before it is sent.

## Who stops what

*Engine*: by itself. *Host*: `EventHost`, `UnityGame` or `DemoGame` of the sample. *Page*: nothing stops it, and a page says so. *Comment*: only the code says so. **Nothing**: nobody.

### Files on the device

| What the player does | Who stops it |
|---|---|
| cuts or damages any file | engine: the sum is wrong, and it counts as none |
| changes a kept module with a signature or SHA-256 | engine: each byte changed with the sum made right, and no changed module was taken |
| puts another module of the same key under its name | engine: the name is signed |
| puts yesterday's signed module back | engine, when the game asks for the newer version: `Find("shop", 2)`. Comment: with a lower number it comes back |
| takes the module of another game with the same key and the same name | **nothing**. The signature has no game in it, as orders have |
| changes a kept module that has no check | page (`use.md`). 6,000 changed files, marked as checked: each was refused, ran or ended in a trap |
| puts more gold into a saved state, or yesterday's back | **nothing** for `Save` and `Restore`. A comment and `unity/README.md` say it for saved starts |
| takes the saved start of another player or game | comment: "take only files that this device wrote". Nothing in the file says whose it is |
| puts an event's older order back | host, on a phone that has followed a newer one. Page |
| writes the files of an event or the bag | comment in `UnityGame.cs`: "when a reward is worth something, keep it on your server" |
| deletes the app and begins again | **nothing** says that all rewards with a name come again |

### Answers of a server, and clocks

| What happens | Who stops it |
|---|---|
| one answer comes twice | host: the second goes nowhere |
| it comes after the end of the event | host: nowhere |
| it comes after an hour | nothing in the host. `UnityGame` gives up after 10 seconds |
| a proxy writes the answer | host: at most `MostOfKind` at a time, and 10 times a day. Within that it comes. **No page** says that a player can be the proxy |
| the answer of another player | **nothing**: fault 6 |
| the proxy sends an unsigned event | host, with a key. Without one it is as good as yours. Page |
| the clock of the phone is turned | host: an event takes the time of the server's answer. Without one it takes the phone's: an event of tomorrow is on |
| a proxy turns the `Date` of the server | page, under "whoever holds your server". The player with a proxy is such a person too. 30 days in a minute: 30 rewards of `daily`, 30 turns of `wheel` |

### Numbers that a guest gives

| | through `EventHost` | through `[Guest]`, JavaScript and Lua | through `[Guest]`, a plugin | plain `Imports` |
|---|---|---|---|---|
| -5 | host | page: "`Pay(-5)` reaches your method" | the same | comes. Page |
| 2.5, 1e308, 2^63, 2^32 + 5 for an `int` | host | engine | cannot be said | cannot be said |
| NaN for a `double` | host | **comes** | **comes** | **comes** |
| a text, `true` or a list for a number | host | engine | cannot be said | cannot be said |
| 300 for a `byte` | none there | engine | becomes 44, as the Component Model says | comes as it is |
| 99 for an enum | none there | engine | engine | comes as it is |
| 10,000 rewards in one call | host: 10, then the steps end | all come, in 0.1 s | all come | all come. Page: `c.Spend` |

**NaN is worth a sentence in `guests.md`.** The check that everybody writes lets it through, because NaN is neither below nor above:

```csharp
if (price < 0 || price > 100) throw new InvalidOperationException("no price");   // NaN passes
if (!(price >= 0 && price <= 100)) throw new InvalidOperationException("no price"); // it does not
```

`EventHost` has the second form. So is a second sentence: *how often* a guest calls a method is not limited by anything but its steps. Count the rewards of a day in the class.

## What a page should say

No page tells a studio what its server has to do. The parts stand in comments, in `programmer.md` and in `use.md`. This is what I would put on one page, and link from `security-check.md`:

> **A player owns the phone.** They can change every file, turn the clock, and put themselves between your game and your server with a proxy. A signature keeps strangers out of your events. It does not keep a player out of their own phone.
>
> If a thing is worth money, or other players see it, your server does this:
>
> 1. **It has the bag.** The game asks for a reward and shows what the server answers.
> 2. **It knows who asks:** a token of the account in each request, over HTTPS.
> 3. **It gives each reward once for an account,** by its name and not by a number of the phone. A second question for the same one gets the same answer. So a bad network can ask again, and two phones cannot take it twice.
> 4. **It decides by its own clock** which day it is and whether the event is on.
> 5. **It checks what the player did as far as it can:** no more levels won than time allows, no price that is not in its list.
> 6. **It draws the prizes,** and checks receipts with the store.
> 7. **It takes no state of a module as proof.** `Save()` gives bytes without a signature. Keep a number that only grows beside a state on your server, and refuse an older one.
>
> For the rest, the phone is enough: a gift of 5 gems that nobody else sees is no reason for a server.

## What held

- **All wrong amounts at the host:** 11 numbers and 12 shapes of a list, as a reward, a price, an offer and the shares of a draw. Nothing reached the bag.
- 1,000 rewards spread over 100 frames: 10 came.
- 3,000 changed saved starts with a right sum: each started all the same, or began anew. No other exception than a trap came out of any module.
- A state of another module is refused.
- A clock that says NaN or Infinity gives no more than the 10 of a day.
- Two phones that take the same two rewards in another order: each came once.

## Not tried

- **Unity's `JsonUtility`.** The tests read with .NET's JSON, which throws at `"count":"5"`. If Unity's gives another number, `Check` still looks at it. The Mac session can try `[{"kind":"gem","count":X}]` with `"5"`, `4294967301`, `1e308` and `null`.
- WebGL. A page gets the `Date` of another server only when that server sends `Access-Control-Expose-Headers: Date`. Without it the event takes the clock of the player. No page says so, and I did not run it.
- A real proxy, a rooted phone, a real store, and IL2CPP. The faults are in the sample's C# and its rules, not in the engine.
- Whether `Time.realtimeSinceStartup` goes on while a phone sleeps, on which the time of the server rests.
