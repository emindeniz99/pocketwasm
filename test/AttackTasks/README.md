# Attacks on async components

What a component of a stranger can do to a game through functions that answer late, through streams, and through other components. The same tests run after the converter (`plugins/components/join` with `plugins/components/host`) and with the loader (`src/WasmCore.Components`), so each judges the other.

```bash
test/AttackTasks/run.sh                 # two minutes
FROM=1000 COUNT=5000 test/AttackTasks/run.sh mix   # other games
test/AttackTasks/run.sh pairs           # one part: mix, results, objects, hogs, slices, sleeps, pairs, lies
OPT=-Os test/AttackTasks/run.sh il2cpp  # as programs of Unity's il2cpp, four minutes
CORE=/other/checkout test/AttackTasks/run.sh
```

| File | |
|---|---|
| `Mix.cs`, `mix/` | hundreds of games at random with an honest component in Rust: many calls, streams, resources and mistakes at a time, slices of any size, answers in any order and from other threads. C# knows each result, and the converter has to say what the loader says |
| `faults.py`, `faults.txt` | takes each protection out of a copy and looks whether these tests notice, three minutes |
| `Tasks.cs` | the game: answers late, twice or for nobody, calls by turns in slices of any size, components that call each other, a clock that wakes a program that is gone |
| `parts/*.wat` | the components |
| `lies.py` | converted modules whose helper functions lie to the C# of the game |
| `known.txt` | the faults that stand, with their causes. A test that is named there has to fail |
| [2026-12-26-report.md](2026-12-26-report.md) | the first run, which found 14 causes. All are repaired |
