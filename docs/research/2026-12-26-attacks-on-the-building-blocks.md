# Attacks on the building blocks for events

**All of it is repaired since:** [what was done, and what was decided](2026-12-26-repairs-of-the-building-blocks.md). The text below is the state before.

2026-12-26, against `EventHost.cs`, `EventBlocks.cs`, the preview and the rules at `f9af4062a`, on .NET 10. The code is in [test/AttackBlocks](../../test/AttackBlocks). 63 checks, 32 fail, and each has a line in [known.txt](../../test/AttackBlocks/known.txt) with its place. I changed nothing in the samples or the tools.

## What broke, worst first

**1. The Play button of the race template ends in an error.** `openScreen("levels", null)` is refused with "a text has 1000 letters at most". `Text` compares `null` with 1000, and that is false in C# (`EventHost.cs:854`). `game.d.ts` allows `null`. The template's own test presses Play and is right, because the check and the panel never ask the C# host.

**2. Two quick touches pay twice.** The host keeps up to 20 touches for the next frame and hands each to the script, also when the first one took the window away. A button that buys for 100 took 200. When the first touch turns "Look" into "Buy for 100", the second one pays. A window of version 1 answers once.

**3. A window that nobody can close.** When a script calls `hideView`, or the player closes the window, and the event ends before the next frame, the host never tells the game (`EventHost.cs:501`). The window stays, and its buttons do nothing, also the one that closes it. A script that fails while it hears `close` is the likely way there.

**4. A script can keep the player.** Nothing limits three things:

- it answers `close` with the same window: 100 times of 100;
- it calls `openScreen("shop")` 9,600 times in ten seconds;
- it opens the store again at each "no": 600 times in a minute.

**5. Gifts without an end.** The host counts ten gifts a day, and any other day is a new one. Whoever puts the clock of the phone to yesterday and back gets ten more each time. `giveReward` holds, because it has a name. `giveItems` has none.

**6. The preview and the check say yes, and the phone says no.** They do not look at names. `track("Level Done")`, `openScreen("Shop")`, `group("Big Test", 2)` and 101 groups work in the panel and end in an error on the phone. Two parts with one id in `showView` are the reverse: the preview refuses them, and on the phone the first one is missing without a word.

**7. The number of an account can be found.** The page says that `Player` does not go to the script. 40 calls of `group` name one account among a million, by trying them all in about a second. The numbers can go out with `track`. A secret of the game in the mix would end that.

**8. An event that is over still takes and gives**, when the game calls its script. The next version of an event can also open the store while the old one waits for it.

**9. Groups change at the login.** When the account comes after the first start, 91 of 200 players came into the other group of a test with two. A test of prices shows them both.

**10. Two events at a time share one window.** `ShowView` does not say whose it is, so the end of one closes the window of the other.

**Smaller:** `DemoGame` draws the button that closes below all parts, and 15 buttons push it off a phone; I counted heights and saw no screen. Counting allows 43,200 facts a day from one phone, each with another name. A field that reports the text that a script gave it makes the script answer itself in each frame.

## What a studio has to know

These are decisions and no slips, and the pages do not say them loud enough:

- **`pay` has no limit and asks nobody.** One wrong line takes all coins of each player at the start. `EventRules` limits only what is given.
- **What a player writes can leave the phone.** A field, `playerName` and `track` or `request` are enough. `May` without the two is the only no.
- **`openScreen` opens each name that the game takes into its list**, with 1,000 letters of the script's choice. The page advises to list every screen. A screen for testers or for web addresses does not belong there.

## What held

- One reward for four that ask for it: twice in one event, in a second one beside it, and after a new start. A gift that was cut off by the end of the game came once.
- A window closes and the script hears of it, also behind 500 happenings.
- Wrong views without a pause, with texts of up to a megabyte: the steps end after 70 to 150 ms, and the game goes on without the event.
- `has` says no to ten questions that make no sense, such as `constructor` and `showView.`.
- Two tests do not know of each other: 20,000 accounts that count up, five pairs of names, 2 to 100 groups.
- Beyond what stands in point 6, preview and game are alike. I asked both 3,974 random calls, and 3,001 agreed on the answer and the tree of parts. All others fall under the eight kinds of differences in known.txt.

## What I did not try

- Unity itself, a phone, and `JsonUtility`, which reads some texts in another way than .NET.
- Marks such as `<size=0>` in the texts of parts, which Unity's labels take as orders.
- The functions of groups 7 and 8, which exist on paper only.
