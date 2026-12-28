# A second independent review

A reading of the core on 2026-12-28 by a reviewer who wrote none of it, at the commit `685ad67c`. It reads what came after [the first review](2026-12-26-review.md), most of all, against the seven things that [must never happen](../ask-for-a-review.md). The page is written while the review goes on: a part that is not in the lists at the end was not read yet.

The programs are in [2026-12-28-second-review](2026-12-28-second-review): `./run.sh NAME` builds them against the core of this checkout and runs one. They need the SDK of .NET 10 and wasm-tools. All of them ran on .NET 10.0, x64, Release, with no define unless a finding says so.

## Findings, the worst first

### 1. A module with stacks and one function that waits makes a step take four milliseconds

**What goes wrong.** A module makes 700,000 stacks, lets one wait for the game and one for "any of them", and resumes the second one again and again: each `resume` costs 28 steps of fuel and walks through all stacks, so the fuel of `Limits` stands for days and one slice of `RunFor(2)` for seconds.

**Point 3**: it runs on after its fuel, in time if not in steps.

**Where.** `Store.Turn` in `src/WasmCore/Stacks.cs:437`: `p.IsHere(this)` calls `Stacks.Came` (`Pause.cs:155`, `Stacks.cs:248`), which goes through `all`, and `Turn` pays `Spend(20)` whatever the length. `Stacks.Wait` pays `c.Spend(all.Length)` for the same loop, so the promise "each loop over something that a module chose costs fuel" was known here and missed one caller.

**Program.** `./run.sh stk 2000` (`Stk.cs`): the module makes N stacks that never run, one that calls a C# function with `c.Wait()`, one that calls `wait` of `stacks-1` in a loop, and then resumes the last one 2,000 times.

```text
stacks 4: resumes 2000 done True result 2 steps 56775 ms 38 bytes 6052
stacks 700000: resumes 2000 done True result 2 steps 75653519 ms 8294 bytes 210004852
```

Without the resumes the second line takes 269 ms, so 2,000 resumes took 8.0 s for 56,000 steps: 4 ms for each, where 28 steps take about 100 ns otherwise. With the 10,000,000,000 steps of `Limits.Fuel` that is 350 million resumes, or 16 days. A slice of `Run(20000)`, which `RunFor` uses, takes 2.9 s.

**Needs.** A game that gives a module `Stacks` and any C# function that calls `c.Wait()`, and `Limits.Bytes` of 210 MB or more; with less memory the factor falls in proportion (64 MB: 1 ms a resume). .NET; the code is the same for IL2CPP. Not in Tiny (`WASM_NO_STACKS`).

**Shown.**
