# Fewer tests, and which ones are needed

2026-12-28. There were some 80,000 lines of C# tests beside 20,000 of core, and all scripts together took more than an hour. The question was what can go. **The time fell from 72 minutes to 41, or to about 30 when the programs are built already. Of the tests, one could go, with 461 lines.** The others notice faults that nobody else notices, or guard something that no planted fault stands for.

## The time

On one machine with 4 cores, nothing beside it.

| | Before | Now, all built anew | Now, once more |
|---|---|---|---|
| `test/check.sh` | 51 min | 23:44 | 20:24 |
| `test/mono.sh` | 5:56 | 2:53 | |
| `test/il2cpp.sh` | 12:53 | 11:10 | 4:14, when the core is the same |
| `test/AttackAround/run.sh` | 2:37 | 2:46 | |
| `test/AttackJoin/run.sh` | 0:08 | 0:08 | |

The 4:14 are of the night before, on an older core. Both runs of `check.sh` were red in limits of time: `coverage` in both and `attack` in the second one, repaired since. The goal was 20 minutes for all of them. Only `check.sh` alone comes near it, and it has two parts more than before: **the host's own test and `test/AttackBlocks` ran only in `tools/scripts/test/run.sh`,** so a change of the host could pass each check before a push and be wrong. What saved time:

- **`test/pool.sh` runs as many parts at a time as there are cores,** the longest first. Before, the parts of a group waited for each other. Each part has its own folder for builds, for two builds of one project in one folder disturb each other.
- **`test/without.sh`** builds the core 79 times with one compiler that stays: 16 s and not 128.
- **The files for guests** are checked by TypeScript and Pyright in one process for all cases: 88 s of work and not 441. The old way and the new one call the same 110 of 263 damaged files wrong.
- **Fewer seeds where the faults say so:** `chaos` plays 12 seeds and not 40, `test/Month` two months and not three. Both are below.

A test that asks "does it take too long" now counts the time of the processor, on .NET. By the clock such tests failed as soon as others ran beside them.

## Which test notices what

`test/Faults/table.py` plants a fault in a copy of the project and runs the scripts of the tests there as they are. With `-rest` a part only gets the faults that no part before it noticed. So a part that notices nothing is one that nobody misses for these faults. The faults are those of our lists, and 90 small changes at random places for the host of events and for components.

| | Faults | Noticed | By |
|---|---|---|---|
| [Host of events](2026-12-28-fewer-tests/host.txt) | 104 | 78 | its own test 44, `AttackAround` 10, `World` 10, `AttackOrder` 7, `AttackBlocks` 2, `money` 2, `AttackWay`, `week` and `Month` 1 each |
| [Components](2026-12-28-fewer-tests/components.txt) | 153 | 125 | `ComponentConverter` 62, `Components` 53, `AttackAround` 5, `AttackTasks` 3, `tasks.sh` 2 |
| [Guests](2026-12-28-fewer-tests/guests.txt) | 211 | 190 | `Guests` 165, `AttackGuests` 13, `js` 5, `plug` 3, `lua`, `names`, `two` and `many` 1 each |

20 of the 21 guest faults that nobody noticed are in the engine for Python, which was not built here: `WITH_PYTHON=1`. The guests got no random changes.

**The first tables were wrong.** The script put a file back with its old time, MSBuild took the build with the fault for one of today, and the next fault was "noticed" too. For the guests it said 300 of 300. A leftover can only make a test notice too much. All that had counted as noticed was tried again with the repaired script, and the numbers above are those.

## What went

**`test/AttackStage`,** 461 lines, attacks on ads, reminders, sharing and things in the scene. It noticed nothing that the host's own test did not. To be sure, each small change of the two files it was written for was planted, and those of the lines of `EventHost.cs` that touch, wait and answer: [308 that compile](2026-12-28-fewer-tests/stage.txt). `AttackStage` noticed 166 and the host's test 247, among them all of the 166 but five. Those five are three behaviours, and they are in `samples/scripts/host/Tests.cs` now:

- a picture that a player shares has to be there,
- a touch on a thing in the scene opens an ad, as one on a button does,
- a thing can be touched again.

With them the host's test notices all five.

## What runs shorter

`LONG=1` brings the whole run back.

- **`chaos`:** 12 seeds. [55 faults](2026-12-28-fewer-tests/chaos.txt) in the engines and in `ScriptHost` were planted against its 40 seeds. It noticed 15, ten of them at seed 0 and the last one at seed 9. 46 s of one core less.
- **`test/Month`:** the two months with two phones for each player. [32 faults](2026-12-28-fewer-tests/month.txt) were planted against all three. The month with one phone found one that the other two did not, a wait that is not noted, and the host's own test finds that one too. About two minutes of one core less.

## What stays, and why

- **`test/AttackBlocks`** was asked in the same way as `AttackStage`. After 1,076 of 1,546 changes it had noticed [25 that the host's test did not](2026-12-28-fewer-tests/blocks.txt), such as a script that still pays when its event is over.
- **`accident`, `joined`, `partners`, `crowd`** of `test/AttackGuests2` noticed nothing alone. But no planted fault stands for what they are for: destroyed objects of Unity and 17 older versions, a kept plugin beside events that save, five partners in one store, 100 scripts that each get their own answer.
- **`release`** noticed nothing alone either. Only it has damaged notes, a year of weekly events, and four people who publish at once.
- **`component`, `scene`, `update`, `files` and `chaos`** noticed nothing alone. They were not looked at one by one, so nothing is claimed about them.
- **`ComponentPrograms`** is an official suite. `AttackJoin`, `WasiHttp` and `WasiMore` take 4 to 30 seconds and test plugins in which nothing was planted here.
- **Copies.** The longest piece that stands twice has 46 lines (`ComponentConverter/Values.cs` and `Components/Host.cs`). The four stand-ins for Unity pretend different things. Joining them would not make the whole shorter.
- **Not asked:** the core itself, the official tests, `test/Later`, `test/Versions`, `proof`, and the tests of hostile files.

## Faults that got through

Three checks are new for faults that nobody noticed: after a yes to one payment the next one was refused like after a no; an address could not have a z; C# could let go of a resource that it had given away. They are in `faults-events.txt` and `faults-components.txt` with the three above.

These stand, and a game would feel them:

- The converter's host lets go of a resource that a call still has (`Lends > 0` in `ConvertedComponent.Drop`). `test/AttackAround` asks that of the interpreter's host only.
- An exception of the game while it opens a window or the store (`throw;` in `EventHost.cs`) could be lost.
- A second move of a thing in the scene should end the first one (`UnityStage.cs`).

Most of the others are lines for a log, values of the sample, or changes that decide nothing.

## Before a release

`LONG=1 test/check.sh`, then `test/mono.sh`, `test/il2cpp.sh`, `test/AttackAround/run.sh`, `test/AttackJoin/run.sh`, `proof/run.py`, `proof/test/run.sh`, `unity/check.sh` and `unity/Trial/check.sh`. After a change of the tests, `test/Faults/plant.py`, with nothing beside it: a test that is slow looks like one that noticed something.

## To do it again

`test/Faults/table.py host|guests|components random 90 1 -rest` takes two to four hours for a group and goes on where it stopped. When a part notices nothing, [every_change.py](2026-12-28-fewer-tests/every_change.py) asks for each change of the files that it was written for, some ten a minute.
