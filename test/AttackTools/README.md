# Attacks on the team's tools

The tools around an event, against whoever can write a draft or a module for them: a colleague, an AI with drafts, a downloaded sample. Not the phone (that is `test/AttackOrder` and `test/AttackWay`), but the computers of the team.

```bash
test/AttackTools/run.sh            # the MCP server, check.mjs, build.mjs, to-csharp; a few seconds
STARTED=1 test/AttackTools/run.sh  # also builds tools/started (needs cargo) and tries to hang it
CORE=/other/checkout test/AttackTools/run.sh
```

| File | |
|---|---|
| `checks.mjs` | the MCP server for an AI (`tools/scripts/mcp`), and the compilers `check.mjs` and `build.mjs` on a hostile source |
| `sandbox.mjs` | the panel's preview/check container in Chromium: a hostile event that reaches for the key, the page, localStorage, the network, a popup; an endless event; HTML in a name |
| `tocsharp-gen.py` | 1,000 modules whose export, import, name-section and custom-section names look like C# and shell, for `run.sh` to feed to `to-csharp` |
| `known.txt` | the faults that stand, with their causes |
| [2026-12-26-report.md](2026-12-26-report.md) | the first run, worst first |

`sandbox.mjs` needs Playwright and Chromium (both are in the repo's toolchain). `tools/lower` and `tools/started` were tried by hand; the report says what came of it.
