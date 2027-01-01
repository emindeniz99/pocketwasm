# Versions of the core

What phones, servers and projects keep, and another version of the core. `./run.sh` takes about a minute. [docs/versions.md](../../docs/versions.md) says what to do when it fails.

| | |
|---|---|
| `App.cs` | a game that leaves every kind of file, and one that takes them: right, anew, or `WRONG` |
| `versions.py` | makes next versions out of copies: other numbers of operations, other registers, a field more, ticks, a new validator, file system, bridge, engine or class |
| `before/1` | what the core of 2026-12-27 left. Never change it, nor one of the others |
| `before/2` | the same since a saved state begins with `WCS3` |
| `before/3` | the same since a saved state begins with `WCS4`. `remake.sh 4` makes the next one |
| `source/` | the modules in it as text |

`./run.sh "without SIMD"` tries one version, `TALK=1` shows also what is right.
