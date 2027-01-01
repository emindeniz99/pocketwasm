# The third look before the release

2027-01-01. A reviewer who wrote none of it read what runs inside the app and changed since [the second review](2026-12-28-second-review.md), at the commit `56135a91`, against the points of [what must never happen](../ask-for-a-review.md). He found sixteen faults. **None is in the core, and no module got out of its sandbox.** Fourteen are in the samples that a game copies, two in the host of scripts. All sixteen were real, and this page says what each showed and what was done.

The numbers are from .NET 10 on a PC with x64, on [the stand-in for Unity](../../unity/Check/UnityStub.cs), while other work ran on the machine. They show how something grows, not what a phone needs. Each repair has a test that failed before it: in `test/Windows`, `test/EventDemo`, `test/ScriptGames`, `test/OpenDoor`, `test/Guests` and `unity/Check`.

## One kind of fault, nine times

**A script stays below its limit and still holds the game up, or fills the memory.** The limit counts the steps of the script and the bytes of its engine. It does not count what a class of the game does for a call, nor what Unity keeps. So whoever gives a class to scripts has to ask of each method: how often can it be called in a frame, how much work is one call, and what stays behind?

| | What a script could do | Before | Now |
|---|---|---:|---:|
| Windows | 200 movements of 200 steps that go round for ever: one frame of each round, while the script does nothing | 13,166 ms | 7 ms for as many, without the new limit: more than 1,000 steps at a time are an error |
| | the largest number that is allowed now, 1,000 steps | 30 ms | below 1 ms |
| | open and close windows in `onWindow`: each frame | 4,000 ms | 90 ms: the events of a frame share the steps of one call |
| | 190 calls that write long texts into a list | 182 MB | an error above 10,000 letters in a text |
| Event demo | 20,000 `garden.give` in one call: objects of Unity a frame later | 160,000 | 8, and 24 at most for all kinds |
| | names of pictures that are none, kept for the life of the app | 25 MB after 30 calls | none |
| Script games | 3,300 `stage.hits` over 1,490 things: each frame | 10,800 ms | an error above 500,000 things or pairs that `hits` and `near` look at in a frame; the five games need some 900 at most |
| | 1,490 things that arrive and are sent off again: each frame | 12,200 ms | 20 ms: all `arrived` of a frame share the steps of one call |
| | `stage.save` with new names, for 100 frames: letters in `PlayerPrefs` | 40 million | 100,000 at most, in one key for each game |
| | 201 pictures with names of 300,000 letters | 117 MB | an error above 40 letters |

What a frame has no steps for comes in the next one, in its order. A hundred events of windows can wait, and 1,500 arrivals.

## A player who paid and got nothing

The example script of the events took the price, waited for an animation and gave the thing behind it. When the app ended in between, such as when a call came in while the wheel turned for three seconds, 50 coins and a spin were gone and the prize never came. The same was true for the offer and for the reward of a day. The test ends the app in each frame behind the touch: 9 of 17 moments lost the offer, 8 of 16 the reward and 61 of 67 the prize. Now none does, and nothing comes twice.

Price, turn and what is owed are kept in one step, before the first `await`. The thing comes behind the animation, or when the script starts the next time. The script also reads what it kept anew each time: a new script with a mistake can start, give what is owed and fail, and the old one that plays on then finds nothing left to give.

The other example events were read for the same mistake. The templates, `offer.ts`, the sample shop and the examples of the pages take and give in one step.

The coins and the text of the script are two keys of `PlayerPrefs`. `SetString` changes them in memory alone, so the demo calls `PlayerPrefs.Save` once, at the end of a frame in which one changed: both reach the disk in one go, or none does. The script games have one key for each game and nothing to split, and leave the disk to Unity.

**What is left:** Unity writes by itself when the app goes to the background or ends. That is between two frames, as its documentation has it, and nobody tried it on a phone. A game whose goods cost real money keeps them on its server.

## The others

- **A start that is stopped in its very first call** left the host with an engine in which nothing ran. `Run` then went into it: "out of bounds memory access" in QuickJS, and no error at all in Python. Another `Start` said that the scripts have an engine. Now the host is as before, and `Run` says that the engine has not started.
- **A game of scripts that is tried** wrote into the saved texts of the game that played before it, also when it was then refused, and what a game kept in its `start` went under an empty name. Each script has its own texts from its first line on, and they reach the device when the script was taken.
- **The large door let a struct with a text into `where T : unmanaged`,** whose method may take its address. The mark that tells `unmanaged` from `struct` is there on .NET. A program of Unity's il2cpp does not show it, so the first repair did nothing there. The door now refuses a struct that holds a reference for both.
- **A window file from a server** can carry each component that the app has, with values of its own, and Unity wakes them all. Files stay without a signature, and [the page](../../unity/windows.md#send-a-window-later) says now that such a file is as trusted as the code of the app.
- **A state of an engine that a limit has stopped** is taken as a good one later. Of 28 such states 6 failed every script at each start. [The page](../script-host.md#save-the-start) says not to save it without `Checkpoint()`. The engine could say it by itself, which would need new engine files.
- **The code of *Live Link* lay in a build for players** when somebody forgot the component in a scene. The editor warns at each Play now while a code is filled in, and [the page](../../unity/script-games.md#change-a-game-while-it-plays) says what the code opens. A check in the build itself was written and taken out again: the package does not touch [how a game is built](../decisions.md).

## What he found right

- **The questions of a plugin whether a function is there,** `Imports.cs`: no exception but the traps, whatever the name, and the work is paid for with steps.
- **The answer for a function that nobody has,** also where the module's type says a reference: it never gets an object of C#.
- **Saving a state,** both passes over the same things.
- **The generator:** texts for editors are in no finished game.
- **`ScriptHost`:** 57 trials with places in errors, errors in errors, thirty levels of calls and stops at the limit. Each ended in a `ScriptError` or a trap, and nothing that a script does with the host is more than twice as slow for a step as its own loop.
- **The changes in QuickJS, Lua and their `malloc`:** 50 scripts around them gave the same in both engines of JavaScript, but for which limit came first in one.
- **The Unity component,** its new events and the limits of a download: read, not run.
- **Windows and the event demo beside the above:** 3,316 calls with strange texts and numbers gave errors of the script and nothing else. What C# keeps of coins and plants cannot make a start fail.
- **States that are cut, changed or of another engine:** 2,338 cut ones and 700 with one number changed stay inside the sandbox, and the host takes a new engine behind them.
- **Live Link:** a computer without the code can neither send a script nor repeat an old message. The lines that a game prints go over the network in clear text.
- **The other functions of the script games,** the door's other rules for generic types, `Phone.cs` and the WASI sample.

## Not looked at

- What Unity shows of 1,500 things in the script games, the five games themselves, and the tool that builds window files.
- The patch of QuickJS, and that of `malloc`, against their whole sources.
- Each other method of the samples, for work that no step counts.
- Nothing of this ran in a real Unity or on a phone. The struct in the large door ran as a program of Unity's il2cpp, with two levels of stripping.
