# Attacks on groups 7 and 8 of the building blocks, 2026-12-26

On the core at d1615d5a7: `samples/scripts/host/EventOutside.cs` (ads, reminders, share, rating, vibration) and `EventStage.cs`/`UnityStage.cs` (things in the scene). The game is `TestGame`, a stand-in that records what it was told and holds each answer so a test can deliver it, withhold it, or deliver it late. 34 tests; nothing left the window or the scene that a touch did not ask for, and three things a studio should know stand in `known.txt`.

**The reward of an ad comes only for a watched ad and only after a touch; a share needs a touch; a thing that loaded too late is taken away; names that are paths are refused. What stands: the limits of these groups count per event, not per player, and a rating and a vibration are weaker than a share.**

## The faults, worst first

1. **Many events multiply the limits.** `EventHost` keeps the counters — ads in a day, vibrations in a second, whether a rating was asked, how many reminders — in each instance, and a game makes one host per event. Two events gave four ads in a day where the rule says two. A phone shows ads, ratings and messages to a *player*; a studio that runs five events at once gives five times what it set. Nothing shares the count across the events of one game.
2. **A rating without a touch.** `askForRating` is the one thing here with no touch behind it: it asks whenever the event is not resting, while `share` and `showAd` need a touch a moment before. A script asks for the rating window in `start`, with nothing touched. The phone shows that window only a few times a year, so the harm is small — but a studio expects the same rule as for sharing.
3. **A vibration with no end.** `vibrate` is held to five a second (the count is set to zero each second) and to nothing else: no touch, no total. A script that calls it every frame shakes the phone five times a second for as long as the event runs.

## What holds

| Tried | Result |
|---|---|
| an ad with no touch, or a second ad for one touch | none; the reward of an ad comes only when the ad is watched |
| an ad answer that comes after the event ended, or after a new version began | ignored, no throw |
| an ad that never answers | none, after the timeout |
| a share with no touch | false |
| a share of a picture that was not loaded | refused |
| a reminder: too many, too long, sooner than a minute, further than the limit | each refused; `forget` frees a slot |
| a reminder the player does not allow | false, nothing scheduled |
| an id used twice | the first thing is taken away |
| a thing taken away, or the event ended, while it still loaded | taken away when it arrives, never left in the scene |
| every thing at the end of the event | taken away |
| `move` or `play` before `put` | refused |
| more things, or more scene changes in a frame, than the limit | refused |
| an asset or a place whose name is a path (`../../player`) | refused by the host, before the game's loader sees it |

## About the reminders

The text of a reminder is the script's, and it shows on the phone after the event is over — that is what a reminder is for. The host checks its length and that it comes between a minute and `DaysToReminder` days away, caps how many an event has, and lets `forget` take one back by id. It does **not** move a message out of the night: the comment in `EventOutside.cs` says the host knows no clock of the player, so a game that does not shift the time itself can wake a player at 3 a.m. That is left to the game by design; a studio should know it, because the host will pass any hour through.

## How to repair

- **1:** keep the per-day and per-second counters of groups 7 and 8 in one place for the whole game, as the store already is (`static` in `EventHost`), so the events of one game share them. Or say in `building-blocks.md` that they are per event and a game must cap its own events.
- **2:** give `askForRating` the same `IsTouched()` gate as `share`.
- **3:** give `vibrate` a touch, or a small total for the event, not only a rate.

## Not tested

A real phone: a true ad, a true share window, a true vibration, a message that arrives; and `UnityStage` in a scene of Unity (the `Resources.Load("events/" + asset)` prefix is reached only with the plain names the host allows, so `..` cannot be in `asset`, but a scene was not run here).
