# Three hours of play, compressed

Does the memory of C# come back over a long game? An event a minute (a new instance, a window, an end), scripts replaced, kept modules changed, paused calls that come and go. `./run.sh` takes under a minute (`ALL=1` for 180 minutes × 8), `./run.sh il2cpp` runs it as Unity's il2cpp makes it. CORE names another checkout.

| File | |
|---|---|
| `Memory.cs` | the loop and the three ways to run it: `discard` (a store per event, thrown away), `events` (the real event host with `TestGame`), `shared` (one store for all events, only when you ask for it). It prints a table, and is wrong when `discard` or `events` grow |
| `churn.wat`, `event.ts` | a module that allocates, loops and grows its memory; a small event that gives a reward |
| `known.txt` | what grows — only the reused store, by design |
| [2026-12-26-long-run-memory.md](../../docs/research/2026-12-26-long-run-memory.md) | the curves, .NET and il2cpp |
