# Events on the smallest engine

2026-12-26, Linux x64, Node 22.24, JZ 1.0.3, `tools/lower` of the same day.

JZ makes each module with exceptions, and *Tiny* has none. So a game that went to the store with *Tiny* could show no event of the panel. `tools/lower` translates exceptions into plain code. **It now runs as the last step for each event, before the sum and the signature.**

## What it costs

`own`: as JZ made it. `game`: after the step. Zipped with gzip -9. Steps are those of all tests of the template together, on WasmCore.

| Template | bytes, own | bytes, game | zipped, own | zipped, game | step, ms | more steps |
|---|---:|---:|---:|---:|---:|---:|
| balloon | 77,930 | 91,253 | 34,150 | 36,118 | 39 | 9.4 % |
| countdown | 56,484 | 62,752 | 26,705 | 27,888 | 12 | 7.1 % |
| daily | 85,683 | 100,394 | 36,318 | 38,344 | 13 | 8.2 % |
| hunt | 91,332 | 107,263 | 38,533 | 40,799 | 13 | 6.8 % |
| message | 36,837 | 40,630 | 18,150 | 18,873 | 6 | 7.2 % |
| offer | 79,401 | 92,448 | 34,528 | 36,477 | 22 | 8.8 % |
| questions | 87,181 | 102,340 | 36,835 | 38,893 | 29 | 7.3 % |
| race | 89,207 | 103,544 | 38,898 | 41,031 | 17 | 6.4 % |
| treasure | 75,436 | 88,041 | 33,118 | 34,846 | 20 | 9.4 % |
| wheel | 79,027 | 92,221 | 34,503 | 36,594 | 13 | 6.5 % |

JZ itself takes 1.2 to 5.1 seconds for one of them. The most steps of one call were 1.85 million, in the test of the offer that counts an hour down, and a game gives 20 million.

## Decided

- **Always, and without a question.** The other way was a field in `apps.json`. A team that forgets it finds out on the phones of players.
- **V8 plays the module as JZ made it.** The step takes JZ's notes out, and JZ's bridge in JavaScript needs them. WasmCore plays what the game gets. So a fault of the step is a difference between two engines, which stops the check.
- **`lower.wasm` is in the repository,** 1.08 MB, 293 KB zipped. A designer's panel would need Rust otherwise. `lower.sh` makes it, and a test compares what it does to all templates with what `tools/lower` does now.

## Tried

`samples/scripts/host/run.sh` plays all 474 checks of the host and the templates a second time on the core with the symbols of *Tiny*. An event that JZ made without the step stops there with "the module needs a part that WASM_NO_EXCEPTIONS took out of this build".

**Not tried:** the time on a phone, and Unity itself with *Tiny*. Modules of scriptc do not go through this step.

## The same evening: the team's tools

The two attacks on [the signed orders](../../test/AttackOrder/2026-12-26-report.md) and [the tools](../../test/AttackTools/2026-12-26-report.md) found 25 faults, and the one on [ads and things in the scene](../../test/AttackStage/2026-12-26-report.md) three more. All of them are repaired, but for one that no code of ours can repair and that the page for programmers says now: who holds the server says what day it is, so a gift of once a day comes with each start.
