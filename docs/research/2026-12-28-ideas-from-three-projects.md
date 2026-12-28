# Ideas from xLua-NG, MoonSharp and sqlitehost

2026-12-28. We went through the feature lists of [xLua-NG](https://github.com/emindeniz99/xlua-ng/blob/main/Assets/XLua/Doc/features.md), of [the fork of MoonSharp](https://github.com/emindeniz99/moonsharp/blob/master/docs/features.md) and through the pages of [sqlitehost](https://github.com/emindeniz99/sqlitehost), which runs scripts written in SQL on the SQLite that a game ships. This page says what each idea would bring here, and [what was decided](#decided-the-same-evening).

One question sorts them: **does it have to be in the app on the day of its release?** An app does not change afterwards, so these ideas cannot wait. A tool on a computer can come in any later version.

## Has to be in the app from the first day

| Idea | From | What there is today | What else would help | First opinion |
|---|---|---|---|---|
| Start an engine without a stutter | MoonSharp | 100 to 134 ms in one frame for QuickJS on a Moto G Play, 32 from its kept start | start it behind the loading screen or on another thread. A long script can cut itself up with `await` | yes, the smallest form: the start only |
| Call C# of the game by name | xLua | the functions of classes with `[Guest]` | a longer list of such functions before the release | yes, if reflection finds enough in an IL2CPP build. A file to copy |
| Repair a C# method | xLua | no | keep the rule in a plugin from the start | small: one line at the start of a method, for those that matter |
| Skip a plugin that needs more than the app has | sqlitehost | a folder for each app, else `Unlinkable`, a strike and a report | the folders | yes, because the plan's format stays on phones for years |
| What a plugin asked and got, in the report of its failure | sqlitehost's typed inputs | the error with its calls | the plugin's own log | yes, first the last calls and their answers. To play them again is a tool for later |
| SQL on the game's own SQLite | sqlitehost | our SQLite as a plugin | a class with `[Guest]` of about 20 lines that the game writes | an example on a page, no feature |

## Tools, which can come later

| Idea | From | Today |
|---|---|---|
| A debugger for scripts with breakpoints | MoonSharp | an error has file, line and calls |
| A script that you save goes on in the running game of the editor | MoonSharp | we found no page that promises it |
| Which function of a script takes the time | both | `WASM_PROFILE` for modules, nothing for scripts |
| A test for the game's own class for guests, that a game calls in its tests | sqlitehost's conformance suite | nothing |

## Decided the same evening

Before the release, each with a short design and its cost in KB:

- **The skip, a start without a stutter, and the last calls in the report of a failure.** Of the second only the start: a long script stops by itself with `await`.
- **C# by name, as a file that a game copies.** Without the file there is no such door. What it adds to an app is looked at before it is joined.
- **Repairs of C# functions, small:** one line at the start of a function that matters.
- **SQL as an example** on a page.

After the release, all four: a debugger for scripts, a saved script that goes on in the running game of the editor, the slow functions of a script, and a player's failure played again on a computer. The last one may need something in the app that records, so this is looked at now.

## Those who send new code to phones each day

The same evening we looked at [Expo's updates](https://docs.expo.dev/eas-update/rollouts/), [Shorebird](https://docs.shorebird.dev/code-push/rollback/), [Shopify Functions](https://shopify.dev/docs/apps/build/functions/test-debug-functions) and [Firebase Remote Config](https://firebase.google.com/docs/remote-config/rollouts), from their pages and without trying them. **Nothing among it has to be in the app that is not there or decided above.**

| What they have | Here |
|---|---|
| some players first, the version before for the others, a way back, also to what came with the app | [the kit](../live-game.md) has it, `ComesWith` for the last |
| an update only for apps that fit it | the skip above. Expo compares a version, Shorebird a release; here the file itself says what it needs |
| testers get it before the players | a second folder on the server, for a game that knows its testers: a sentence on the page |
| the failure of a player played again on a computer | Shopify has it for its WebAssembly, and shows what a run was given only to who may see that data. So the report here needs a rule for private values |
| a rollout that stops when too many phones report | later, a script on the server that reads the reports |
| only the difference between two versions is sent | no: a plugin has some KB, and an engine changes seldom |
| players of one country or language | no: the plugin asks the game and ends |

**Our own JavaScript engine in C#** (`projects/csharp-js-engine`) has the tools that this page puts after the release: breakpoints in VS Code, a line typed into the running game, a profiler and a count of objects, in the editor and in development builds. Take their form from there, and do not think of a new one.

## Not here, and why

- **Delegates, events, `ref`, `out`, operators, dictionaries in a class with `[Guest]`:** a method in front of them does the same, and the types then stay the same in all languages.
- **Do what a script asked only after it ended well,** as sqlitehost does for each step: a script here gets its answers at once. Rewards have a name, and a game gives each name once.
- **An end date in the signature of a download:** an event has its own time already.
- **One description for C#, Java and TypeScript:** the class with `[Guest]` is the description. `check.mjs` looks at a script on a server with Node.
- **Compiled scripts:** the kept start saves more.
- **Memory window, a console to type into:** nobody asked, and the second is a door into a game.

## What SQL is good at

A search runs in C, whole numbers of 64 bits are exact, and a script can be checked before it goes out, for it has no jumps. It is hard to write logic in it, and a query without an end holds the game up, which sqlitehost [leaves to its authors on purpose](https://github.com/emindeniz99/sqlitehost/blob/main/docs/why-sql-not-a-vm.md). So it belongs beside a script here, to find what the script then decides about.
