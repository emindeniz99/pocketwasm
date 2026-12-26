# Attacks on groups 7 and 8 of the building blocks

What a script can make leave the game (ads, reminders, share, rating, vibration — `EventOutside.cs`) and what it can put in the scene (`EventStage.cs`, `UnityStage.cs`), as a studio would fear it. `./run.sh` takes about half a minute. CORE names another checkout.

| File | |
|---|---|
| `hostile.ts` | a careless or hostile event: a touch opens an ad or a share, and loops ask for an ad, a rating or a vibration in every frame |
| `Stage.cs` | the game is `TestGame`; the scenarios drive the host and deliver, withhold or delay the game's answers |
| `known.txt` | the faults that stand, with their causes |
| [2026-12-26-report.md](2026-12-26-report.md) | the first run, worst first |

`../AttackBlocks` has groups 1 to 6; this folder is only the two that reach outside the window.
