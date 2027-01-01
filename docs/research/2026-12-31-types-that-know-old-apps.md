# TypeScript without Node, and types that know old apps

2026-12-31. Two questions behind [the plan for apps of different ages](2026-12-31-apps-of-different-ages.md): can Unity run a script in TypeScript when no Node is installed, and does an editor for code warn before a script calls what an old app lacks?

## Who takes the types away

| | Version, first one | Licence | Size, zipped | Inside of PocketWasm |
|---|---|---|---|---|
| **swc**, `swc_ts_fast_strip` | 62.0.0 of 2026-12-20, 2024 | Apache-2.0 | 987 KB, 380 | **taken.** Built here with an interface of its own, it asks for nothing |
| amaro, which Node has | 2.0.1 of 2026-12-11, 2024 | MIT, with swc in it | 1,003 KB, 423 | the same code with 47 imports for JavaScript objects. C# would have to write that glue |
| sucrase | 3.35.1 of 2025-11-19, 2017 | MIT | 184 KB, 41 | runs in QuickJS. Lines stay, columns move |
| ts-blank-space | 0.10.1 of 2026-11-30, 2024 | Apache-2.0 | 60 KB, and TypeScript with it, 9 MB | not tried: QuickJS would have to load TypeScript |
| esbuild | 0.28.2 of 2026-08-08, 2020 | MIT | 14.5 MB unpacked | not tried: it needs what Go wants of its host |

Measured with [strip.cs](2026-12-31-types-that-know-old-apps/strip.cs) on x64 with four cores, while other work ran, a load of 6 to 9. The files are `hunt.ts` of the templates for events, and all templates four times, both without their imports.

| | swc: steps | .NET | Mono, as in the editor | sucrase: steps | .NET | Mono |
|---|---:|---:|---:|---:|---:|---:|
| ready to begin | none | 50 ms | 19 ms | 102 million | 0.6 s | 0.6 s |
| 4 KB, the first; the next ones | 0.8 million | 42; 3 ms | 10; 4 ms | 52 million | 231; 212 ms | 290; 300 ms |
| 124 KB | 15.5 million | 0.10 to 0.15 s | 0.10 s | 1,450 million | 5.5 to 6.2 s | not measured |

sucrase is JavaScript in an interpreter in an interpreter, and takes 65 to 93 times as many steps.

**What we added:** plain words for what is more than a type, and an error for `import` and `export`, because `ScriptHost.Run` takes one file. A script with one of the two words is read twice, 1.4 million steps for the 4 KB. A script that nests functions 330 deep is refused with an error.

## TypeScript on a phone

It works, for the module asks for nothing: a class of 40 lines, [TypeScript.cs](../../tools/typescript/TypeScript.cs), and 380 KB zipped from a server. Calculated with the 13.2 ns of a step that a Moto G Play took [before](2026-12-28-the-last-run-on-two-devices.md): 10 to 20 ms for a script of 4 KB, 0.2 to 0.4 s for 124 KB, 2 to 4 MB of memory while it works, and the file of 1 MB. To read and check the file comes on top, once: QuickJS, which is a little smaller, takes a tenth of a second there with its whole start. No phone has tried it.

**It is not in the package.** The computer that uploads a script takes the types away in 4 ms, and the text gets smaller. A phone needs it only where players write TypeScript themselves. Such a game copies the class before its release.

## What was found for old apps

Tried on 2026-12-31 and 2027-01-01 with TypeScript 6.0.3, lua-language-server 3.19.4 and pyright 1.1.414, and with four real apps of different ages that ran each line: [tools/apps/test](../../tools/apps/test/run.sh). The plan had two sentences that are not true.

**"The editor draws a red line in Lua too."** lua-language-server looks only at local names:

| | TypeScript, and JavaScript with `checkJs` | Lua | Python |
|---|---|---|---|
| `game.gift(5)` | error | **nothing, with any setting** | nothing |
| `local gift = game.gift` and `gift(5)` | error | `need-check-nil`, which is on from the start | |
| `hero:fly(3)`, `game.bonus:upper()` | error | nothing | nothing |
| `shop.buy("hat")`, and the whole class is new | error | nothing | nothing |
| with a question in front of it | nothing | nothing | nothing |

So Unity looks at each script that changes, and says it in the Console. In TypeScript it takes `strict` or `strictNullChecks`; without them nothing is said. For a class that is new, `if (shop)` is right for TypeScript and a `ReferenceError` in the old app. The text above the class shows the question that works, `typeof shop !== 'undefined'`.

**"`game.wit` is the one description that is needed."** It loses what scripts need: their own names (`openChest` is `open-chest` there), whether a member is a property or a method, and which arguments can be left out. So each version leaves a second file, `game.scripts.txt`.

**How the check asks the three programs.** Each sees the scripts once with types in which nothing is missing, and once for each app. What it says only the second time is what the app lacks. For TypeScript a member that the app lacks may be missing. For the other two it is not there at all, and the check takes the word back when the script asks for the name somewhere. Three apps and three programs took 8 seconds on a PC with 4 cores that had other work too.

**What no check sees.** A word of an enum after a question: no type says that `legendary` came with `gift`. So a script that asks for anything that the old app lacks is taken for right there.
