# Three hours of play: does the memory come back?

2026-12-26, on the core at 404a20e3f. A game plays for three hours, compressed to a minute by leaving out the waiting: an event each minute makes a new instance, runs a call, a paused call it then stops, a second instance and a replaced script; a kept module changes each minute; a long-lived engine is tried beside the throw-away one. Measured after a full collection: `GC.GetTotalMemory(true)` (the managed heap of C#), `Store.BytesUsed` (what the store counts), the static list of the event host, and the files in the kept folder. On .NET and as IL2CPP code. 180 minutes × 8 events.

**Used as the engine is meant to be — an engine or a store for each event, let go at its end — nothing grows. The managed heap and the store's count come back to the same few hundred kilobytes every time, the event host keeps no static state, and the kept folder holds one or two files however many versions come. The one thing that grows is a store that a game never lets go of, and that is by design.**

## The managed heap, .NET (KB after a full collection)

| minute | discard (engine) | events (the host) | shared (one engine kept) |
|---:|---:|---:|---:|
| 9 | 2,659 | 254 | 7,718,248 bytes counted |
| 63 | 2,659 | 254 | 50,535,144 |
| 126 | 2,659 | 254 | 99,876,520 |
| 180 | 2,660 | 254 | 143,021,096 |

- **discard** holds at ~2.66 MB from the first minutes to the last — 1,440 events, all of their stores thrown away, leave nothing behind.
- **events** (a real `EventHost` with a script, a window and an end, 1,440 times) holds at ~254 KB. The event host's one static list stays at 0 the whole time, so no instance, delegate or handler piles up there.
- **shared** (one `Store`, an instance made in it each event, let go, then `store.Collect()`) climbs from ~1 MB to 143 MB. `Collect()` frees the garbage a module made, not the instances the store holds: a store keeps every instance until the store itself is let go.

## IL2CPP (the same, as Unity builds it)

| minute | discard | shared |
|---:|---:|---:|
| 60 | ~300 KB, flat | 23.7 MB counted |

The Boehm collector of IL2CPP reclaims the thrown-away stores the same way; the reused store grows the same way. 0 wrong for discard on both runtimes.

## Files and static state

- The kept folder held **one or two** files after 180 new versions of a module (`Loader.Keep` keeps two slots and prunes). No pile-up.
- `EventHost`'s static list of open purchases stayed at 0 across 1,440 events; the engine has no static collection that changes (a rule of the project, held).

## What grows, and the way out

A game that reuses one engine for every event — to save the ~0.8 MB that a fresh engine costs to start — grows about 0.8 MB an event, ~140 MB over three hours, and runs out on a phone. It is in `known.txt`. This is not a bug: a `Store` is an arena, and the engine's guide says to make a fresh one for a plugin and throw it away. The event host already does this (a new engine per event). The footgun is only for a game that reaches past the host to reuse the engine itself; a line in the guide, "do not reuse the engine across events," would close it.

## Not covered

The static caches of the Unity game classes (`UnityGame.texts`, `files`) run only under Unity and were not driven here; a game that gives every event a new name would add a few keys per name to `texts`, bounded by the number of distinct names. A real phone over real hours was not run — this is the churn, compressed, on a PC.
