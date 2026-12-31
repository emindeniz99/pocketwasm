# A demo that a producer understands in ten seconds

2026-12-31. The page to try PocketWasm shows scripts and small games. It does not show what the engine is for: **a game that is in the store gets a new offer, new rewards and new rules, and nobody installs a new version.** The first part of this page says what a visitor of the new demo sees and does. It was written before the code. [The second part](#what-is-there-now) says what is there now.

![The page on a computer: a form, what goes to the players, and the game](2026-12-31-a-demo-of-events/computer.jpg)

**The game in all pictures here is drawn by a stand-in for Unity.** The C#, the script and the page are the real ones, and nobody has seen them in Unity yet.

## The first 10 seconds: it happens by itself

1. The page says one sentence: *Change a game that is already in the store.* On a computer a form is on the left and a game on the right, on a phone the game is above and stays there.
2. The game is a small garden with coins above and buttons for events. After two seconds **an offer flies in:** three tulips, a price, a clock that runs down.
3. The form has the same words and numbers as the window. The first field is the price.

What they know then: the window in the game is what stands in the form.

## Until 30 seconds: they change something

4. They pull the price. **The window in the game changes while they pull,** and in a box called *What goes to the players* the same number is marked, in about 450 bytes of text.
5. Below it: how many bytes went, how long it took until the player saw it, and *The app did not change.*
6. They choose another player, *Big spender*. The same bytes, and another offer: the rule for it is in the script.

What they know then: a few hundred bytes go to all, and each player gets what is meant for them.

## Until 120 seconds: they ask "and what about ..."

| They think | They do | They see |
|---|---|---|
| does the offer end? | *10 seconds* | the clock runs out, the window goes, and so does its button |
| what about daily rewards? | *Daily rewards*, change day 3, *Next day* | the new reward is there, and the days before it have a tick. *Two days later*: begins again or goes on, as the form says |
| is the wheel fair? | *Lucky wheel*, change a chance | the piece of the wheel grows. *Spin 1,000 times* shows how often each prize came, beside its chance |
| can we check what a player won? | the same seed once more | the same spins in the same order |
| what if somebody writes nonsense? | *How it is made*, *Write an endless loop* | the game plays on, and the page says what was stopped |
| what does my programmer have to do? | the same part, the script | one file of 223 lines, that they can change |

## What it must not do

- **No real money.** The coins are those of the demo, and the page says so.
- **No claim that is not true here.** The time on the page is that of this browser, without the way from a server, and it says that too. The three windows are in the app from its first day; only what is in them and when they come is from outside. That a window itself can come from a server stands in [windows.md](../../unity/windows.md).
- **No waiting.** Nobody waits a day or an hour: the clock of the game has buttons.
- **Nothing to read first.** Whoever reads nothing sees the offer come and the price change.

## What is there now

**The sample [Event demo](../../unity/windows.md#a-small-game-that-does-it):** a garden with coins and buttons for events, 1,090 lines of C# with code in them, of which 357 are for looks alone: pictures, boxes and the three windows. It uses the sample *Windows* through its public members. **The three events are one script,** 223 lines in JavaScript, 9.7 KB and 3.5 zipped, and the values that change are 434 bytes.

![The four windows: too late, seven days, the wheel, a big spender](2026-12-31-a-demo-of-events/windows.jpg)

**[The page](../../tools/page/README.md#change-a-game-that-is-in-the-store)** has a form, the text that goes, and the game. Beside Unity's files a first visit loads 16 KB, zipped. The editor for the script, 170 KB, comes when somebody opens that part.

![The page on a phone](2026-12-31-a-demo-of-events/phone.jpg)

### Decided on the way

- **The player is a switch and not a field of the offer.** Both offers go to all, and the script says `garden.spent >= 5000`. So the rule is something that a server can change as well.
- **The wheel's pieces are as large as their chances.** A wheel with six equal pieces and a list of chances below it says two different things.
- **The spins come from the seed and the number of the spin,** and the script of a server can work out the same ones. *Spin 1,000 times* runs in the script of the game.
- **On a phone the price stands before the choice of the player,** for the game and the first thing to pull have to be in sight together. The game stays above while the form goes, and gets smaller when the keyboard is there.
- **A new script has to show its window before the old one goes.** A mistake or an endless loop in it changes nothing on the screen. One that stops later, at a touch, gives way to the one before.
- **The time on the page is that of the browser,** from the key to the picture. It says that the way from a server comes on top.

### One build for two pages

| | Goes over the network |
|---|---:|
| an empty game for WebGL, [measured before](2026-12-31-the-games-in-a-real-unity.md#the-size) | 5.4 MB |
| the games made of scripts, online today | 6.5 MB |
| two builds, for who looks at both | more than 12 MB, an estimate |
| one build with both | some 7 MB, an estimate: what is above and Unity UI |

**So it is one build.** A visitor of the second page has all of it already. Who sees only the event demo loads up to 1 MB of games that they never see, and that is less than what a second build would cost anybody who goes on. An object in the first scene looks at the address of the page and switches one of the two on, so the other one costs no time at the start. The two estimates are for [the Mac](../../unity/MAC.md#the-build-for-the-demo-page) to replace.

### What the script costs

Steps of one call, `test/EventDemo/run.sh cost`:

| | Steps |
|---|---:|
| the values, the first time | 156,000 |
| another price while the window is open | 134,000 |
| the seven days, or the wheel, with their window | 124,000 and 169,000 |
| 1,000 spins | 5,800,000 |

A cheap phone does [20 million in about half a second](../../unity/windows.md#what-it-costs), so a new price is some 3 ms there. The demo gives a call 20 million steps, and an endless loop holds the game up for as long as these take.

### What the sample Windows lacks

| | |
|---|---|
| **A whole row did not know its place.** A second movement of `days/3` began where the first one had left it, and the cards flew out of the window | repaired, 5 lines |
| No colour for a part. The six colours of the wheel are in the window, and a script cannot say another one | left |
| Nothing flies out of a window: `to` finds only parts of the same one. The coins that fly to the purse are C# of the game | left |
| A grid of rows. Unity's own leaves the last row at the left, so the script puts four and three cards to their places itself | left, and one line in the script |

### Tried, and not tried

- **`test/EventDemo/run.sh`, 357 checks, a few seconds:** a finger buys, takes and spins, finds each button on four sizes of screen, and nothing lies above one. Texts have room. The app closes and starts again. Values and scripts fail, and end in the middle.
- **`tools/page/test-events.mjs`, 71 checks:** the page in Chromium with the C# of the sample in .NET. The keyboard of a phone is played by the test.
- **26 faults planted** into the C# and the script, one after the other. Four were not noticed at first: two have a check now, one line was not needed and is gone, and one is left, a coin in flight that takes a touch for half a second. **8 more in the page:** one was not noticed, for the same thing was looked at twice. The second look is gone, and the test sees the fault now.
- **Compiled** with the compiler and the DLLs of Unity 6000.0 against the sources of Unity UI 3.0.0-exp.4, as two assemblies as Unity makes them, for WebGL too. [The script that builds it](../../tools/page/unity/Editor/DemoBuild.cs) as well.
- **Not tried:** Unity itself, and all that only it shows: how its letters, edges and turned pieces look, the size, the start, whether the settings of the build script are right. Safari, Firefox, a real phone, a real keyboard. Nobody from outside has looked at the page, and whether a producer gets it in ten seconds is a guess.
