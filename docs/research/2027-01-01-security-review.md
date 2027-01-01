# A security review, and what was repaired

On 2027-01-01 two AI models each read the whole engine at commit `f4b4a948` for the maintainer, without seeing each other. They had not written the code. Then the one that had not found a fault tried to disprove it. 15 findings and a table of small ones were left. [The whole review](2027-01-01-security-review/review.md) is beside this page, as it came.

**In short:** no way out of the core as it is built by default. Components from strangers could end the game or hold far more memory than allowed. The demo server could be kept busy for much longer than its limit. All 15 are repaired, each with a test that fails without the repair.

No release existed then, so nobody had a version with these faults from a release.

## The findings

| # | Severity | What could happen | Who was affected | Repaired in |
|---|---|---|---|---|
| 1 | high | a component of 246 bytes ended the whole game | games with `WASM_COMPONENTS` | `1fc1bd2b` |
| 2 | high | comparing types cost no steps, so a small file could run for hours | the same | `ca62b698` |
| 3 | high | the memory of waiting calls was not counted, up to 1 GB | the same | `d45c31ca` |
| 4 | high, demo only | an event's work that the limit of steps did not see | the demo server, and who copied it | `390893c2`, `b0b0c423` |
| 5 | high, where on | arrays and exceptions that the browser's counter missed | games with `WASM_BROWSER` | `b4be214b` |
| 6 | high, where on | a value was written to an old place after the store grew | the same | `f8145afc` |
| 7 | medium | a file of 256 KB held the game for 10 seconds, before its signature was checked | games that check signatures | `eee59fce` |
| 8 | medium | a saved start of one module was taken for that of another | games with saved starts | `6dbcf14e` |
| 9 | medium | one component could take functions away from the next one | games with `WASM_COMPONENTS` | `921e5929` |
| 10 | medium | old values were kept that no limit counted | who uses `WasiKeyValue` | `d9e32bfe` |
| 11 | medium | work on long and equal names that nobody paid for | `WASM_COMPONENTS`, and Mono | `56ecabe6`, `c58c495b` |
| 12 | medium | scripts reached members of a class that the game had hidden | `[Guest]` classes with a class above them | `8ce1dd03` |
| 13 | medium | the second format for signatures signed a name that the module had written itself | who uses `StandardSignature` | `06288ab1` |
| 14 | medium, where on | the code of a module went away while another still needed it | `WASM_SWITCHING` | `fc3e9b20` |
| 15 | low to medium | exceptions that were no `WasmTrap`, so a game that catches only those fell | several parts | `63b5e17d`, `99f4e480`, `8c739026` |

Of the small ones all are repaired but one. The mark that spares a second check of a module is a constant that everybody can read, and it stays: whoever can write it into the folder of the game could write the module there too. [security-check.md](../security-check.md) says so.

## What the repairs found on their way

Whoever repaired looked for the same mistake in other places. Some twenty more came out, such as a file with 5,000 wrong signatures that held a PC for nine seconds (`b67657c8`), names that were read again and again (`eee59fce`), and a finished call that kept its arguments (`d45c31ca`).

## What it cost

Measured by `tools/sizes.py` before the first repair and after the last one, in a game for ARM64, zipped, at Unity's stripping levels Minimal and High. Some other changes lie between the two as well.

| | Minimal | High |
|---|---:|---:|
| Tiny, which a new project has | 0.5 KB less | 0.4 KB more |
| Full | 0.4 KB more | 1.4 KB more |
| Component Model | 2.5 KB more | 0.7 KB more |

Components of others that behave well count up to 3 % more memory.

## A second look

Then an agent that had written neither the code nor the repairs read all of them, and attacked 1, 4, the long names of 11, and 13 with files of its own. Those held, and it found two new faults:

| What could happen | Where it came from | Repaired in |
|---|---|---|
| a component of 284 bytes held the game in `new ComponentInstance`, for some five hours by its reckoning. It gave calls up, and each round looked at all of them for no step | our own repair of finding 3 | `78705b27` |
| a module whose 16,384 exports have names of one hash held the game for 2.4 seconds on Mono, which Unity's class library comes from | finding 11 named two places, and we had repaired one | `0e37f5a7` |

It also measured what was left of three others:

| | Before | Now | Repaired in |
|---|---:|---:|---|
| what exceptions can hold in a browser beside `Limits.Bytes`, in V8 | 122 MB | 21 MB | `eadb71b2` |
| an older file from `TwoPlaces.Find`, with four processes that write and a gap made wide on purpose | 251 of 4,788 | 0 of 5,321 | `dca56e2b` |
| a script for the demo server with 10,000 imports of 999 arguments, at 20 million steps | 2.6 s | 0.5 s | `dff73957` |

For the older file the model in [proof](../../proof/README.md) came first: it broke for the code as it was, and holds after the repair.

## What still stands

- **Most of the second look was reading.** Findings 2, 3a, 6 to 10, 12, 14 and 15 got no new attack.
- **Nothing of both looks ran in Unity, with IL2CPP, on a phone or in a real browser.** They used .NET 10, Mono 6.8 and Node. [The last round on phones](../roadmap.md#before-010) before 0.1.0 is still to come.
- **Exceptions in a browser** can hold those 21 MB that no limit counts, only with `WASM_BROWSER`. Nobody measured Firefox and Safari.
- **The mark that spares the second check** is a constant that everybody can read, as said above.
- **The number of a text in `SavedStart`** has 32 bits. It is for a text of your own game: whoever can choose that text can find another one with the same number.
- **A saved state shows the key of its run.** Give it to nobody who also writes modules for you.

The same review from outside will read the repaired code once more before 0.1.0.
