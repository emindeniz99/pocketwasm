# Attacks on the converter of components

`plugins/components/join` makes one ordinary module of a component. These tests give it files that a stranger could have made, and right ones that few people make, and compare the result with the loader in C# and with wasmtime. What came out is in [the report](../../docs/research/2026-12-26-attacks-on-the-converters.md), which also tells of a second converter that is gone, and each fault that stands has a line in [known.txt](known.txt) with file, line and cause.

```bash
WASMTIME=.../wasmtime test/AttackJoin/run.sh /tmp/a                   # a minute
RANDOM_ONES=1 WASMTIME=.../wasmtime test/AttackJoin/run.sh /tmp/a 2   # four more, with another seed
```

| File | |
|---|---|
| `check.py` | everything that has a name; a test in `known.txt` has to fail |
| `cases.txt`, `cases.py` | one component for each suspicion, each with `go()` |
| `bombs.py` | small files that ask for much time or memory |
| `game/` | components that ask the game for a text or a stream |
| `resources.py` | components at random that pass handles to each other; `../AttackAround/scripts/values.py` does the same with values |
| `compare.py` | runs a folder of components in all three ways and prints each kind of difference |
| `Convert.cs` | the converter as a game would run it, the loader, and damaged files |
