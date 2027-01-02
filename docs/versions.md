# A new version of the core

**You have a game and update this package?** Read [You update this package](new-version.md#you-update-this-package). This page is for who works on the engine.

A game that updates this package meets files of the version before: on phones, on its server, and in its project. Each has to be read rightly, or be known as foreign and made anew. **What may never happen is that a file is taken for something that it is not,** and least of all in silence.

There is no release yet, so until the first one each form here may still change.

## What you may change without a thought

Operations and their numbers, cells, the layout of registers, `Limits`, a tick on or off, how anything is made or called inside. Nothing of it is written anywhere. `test/Versions` tries each of these.

## What is outside, and what says its form

| What | Who has it | What says the form | Who raises it |
|---|---|---|---|
| a state of `Save`, and in it a saved start | phones, servers | `WCS4` at the front, and a key and a number that the file of the module gives with it | **you,** in `Snapshot.cs`. Forget it, and `test/Versions` fails |
| what a saved start used: classes with `[Guest]` | phones | the sum in the engine, which `scripts.StartRestored` compares | nobody |
| what a saved start used: a library | phones | `SavedStart.VersionOf(text)` | nobody. Somebody, when the game gives a number of its own |
| a kept file: a module, a saved start, or what events note (`UnityGame`) | phones | `WCK1`, its length and a sum | **you,** in `KeptFile.cs`. The test fails |
| that a kept module was checked | phones | a sum of the validator's code, and the ticks | `tools/forms.py` finds that code in all files, with what it calls, and writes the sum. `test/check.sh` fails until it did |
| that a module of the project was checked | the Library folder of Unity | the number that the compiler gives the code of the package | nobody |
| the files of `Services` | phones | `WFS1` in `files.c`. A later form is an error, and the files stay | **you.** Also the code that reads the form before |
| the bridge between `ScriptHost` and an engine | engines on servers and in projects | the name of the module that the engine asks for: `guest`. A function more is no other form: an app without it answers with -52 | **you,** as `guest-2` |
| modules that `tools/lower` translated | servers | the same: `lower` | **you,** as `lower-2` |
| events and scripts that JZ made | servers | the same: `host` | **you,** as `host-2` |
| stacks of plugins | servers | the same: `stacks-1` | **you** |
| the functions `app`, `http`, `sockets` and `wasm` of `Services`, `WasiHttp`, `Sockets` and `Joiner` | servers | nothing: [they never change](doors.md). A new one has a new name, and an old app answers it with -52 | nobody |
| the function `app_event` of a plugin, and its numbers | servers | nothing: [they never change](doors.md#what-the-app-tells-a-module). A new number comes behind the last, and a plugin passes over one that it does not know | nobody |
| what a plugin asks: `HAS-gift` for `gift`, and `[static]hero.HAS-fly` for `[method]hero.fly`, of the type `:i` | servers | nothing: [it never changes](doors.md#what-a-module-asks-the-app). With another type it is a function that apps of before do not have. The generator writes it, `Imports.Asked` in the core reads it, and so does `needs` in `tools/scripts/lower.mjs` | nobody |
| the words of `Module.Parts` | servers | each word. A new part has a new one | nobody |
| the words of an exception in a Kotlin plugin | servers | the import `guest.again`, which `guest.kt` has. A game of before does not start such a plugin, and the error names it | **you,** as `guest.again-2` |
| C# that `to-csharp` wrote | projects | `Compiled.Form2`. An old file does not compile, and its line says why | **you,** as `Form3` |
| a profile for `to-csharp` | projects | a sum of the module in its first line | nobody |
| `needs` in `live.json` of [the kit](live-game.md#apps-of-different-ages) | servers | each word, also `app-2.1`, `from-2.1`, `ios`, `android`, `web` and `other`, which a phone says of itself. An app that does not know one passes over the line. So a new condition is a new word there, and never another field: an old app would not see that. `limits` and `servers` beside it are no conditions | nobody |
| `limits` in `live.json`, such as `MemoryMegabytes 8` | servers | each name. An app that does not know one passes over it, so a new limit is a new name | nobody |
| the line of a text in `live.json`: `bytes`, `sha256`, and `signature` for the words `prices/5 `, the version behind the name, and that sum | servers | nothing: an app without `UseText` passes over the line. Another form needs other names, and the old ones beside them | `tools/forms.py` notices it |
| the folder of a plugin in the component of Unity | phones | the names of its three files, `files-shop.0`, and how `shop` is made of what the component knows | nobody. With another name a player has lost what the plugin kept |
| the file system that a plugin brings | servers | the custom section `files.wasm` of the module | nobody. An app of before would not find it |
| orders of events | servers | a word in `functions`, such as `order-2`. A game that has no such function does not begin the event | **you,** when a new field is a limit or a condition |
| what events note, `NAME/given` and others | phones | nothing. It is JSON: a field that is missing has the value that the class gives it, and one that is not known is passed over | nobody. Never give a field another meaning: give it another name |
| plugins compiled against a `[Guest]` class | servers | the types of its functions, and the structs and enums that `wit-bindgen` or `wasm-tools` wrote into the plugin | [the game's team](new-version.md#a-new-version-of-the-app). A plugin whose struct changed does not start, and the error names the struct. One without that note, such as from Go without `wasm-tools component embed`, starts and reads it wrongly |

**A name is the best number.** An engine that asks for `guest-2` ends at its start in a game that has only `guest`, and the error names it. That costs no byte and no code, and also a game of before does it right.

## How you notice

- **`tools/forms.py -check`**, a part of `test/check.sh`, has a sum of each piece of code whose other half somebody has already. It fails when one changed, and says what to look at. When the meaning is the same, or its name is raised, `tools/forms.py -agreed bridge` writes that down.
- **`test/Versions/run.sh`** reads each folder of `test/Versions/before`: files that a core of its time left, a translated module and an event. All of the last one has to be right. What stands in an older one may be known as foreign. It also makes thirteen next versions of the core out of copies and lets each meet the files of the other.

## When you raise one

1. Change the form and its name together, in one commit.
2. `tools/forms.py -agreed NAME`.
3. `test/Versions/remake.sh` with the next number, now 4, makes the next folder of files. **The folder before it stays:** players have those files, and the test goes on to look that they are read or known as foreign.
4. Say in `CHANGELOG.md` what players lose. A saved start or a kept module is made anew, and nobody notices. **Files of `Services` and the kept files with the notes of events are what a player made:** the new version has to read the form before. Else each player begins anew, and gets all rewards again.

## A release, step by step

For the maintainer. Nobody can take back a version that others have.

1. `LONG=1 test/check.sh` and `test/check.sh sizes languages`, and on a Mac with phones [`unity/Trial/phones.py`](../unity/MAC.md#one-command): no part wrong, and no news among the faults of others.
2. In `CHANGELOG.md` *Unreleased* becomes `## 0.1.0 - 2027-01-31`, with the day. `unity/package.json` has the same number. `git grep -n "no release\|no package yet" -- '*.md'` finds the sentences that are no longer true.
3. `test/Later/run.sh freeze 0.1.0`, as below.
4. `tools/release/release.sh try OUT` makes all files and uses them as somebody who installs them. `test/check.sh core` does it too.
5. On `main`, when *check* is green: *Actions > release > Run workflow* on GitHub, with the number. It publishes the release, and the Unity package as branch `upm` and tag `upm/0.1.0`.
6. Install it as a stranger: in Unity *Package Manager > Install package from git URL* with `https://github.com/emindeniz99/pocketwasm.git#upm/0.1.0`, and `PocketWasm.0.1.0.nupkg` from a folder in a .NET program.

**Later, when there are accounts for it:** the `.nupkg` fits [nuget.org](https://www.nuget.org/packages/manage/upload) as it is. [OpenUPM](https://openupm.com/packages/add/) takes the repository with the tag prefix `upm/`.

## When there is a release

Keep the app that players get: `test/Later/run.sh freeze 0.1.0` writes the engine and the game of `test/Later`, with *Tiny*, into `test/Later/frozen/0.1.0`, 150 KB for .NET. Nobody changes such a folder. `test/check.sh languages` gives all plugins of the day to each of these apps, as a server would in some years. Until there is a release the state of 2026-12-31 stands for one, and goes when 0.1.0 comes. It is the first that answers what a plugin asks.

What such an app answers to a plugin is on [a page of its own](doors.md). `tools/forms.py -check` stops when a function there changes.

## The way back

A team takes its app back to the version before, or a player installs an old one.

- States, saved starts, kept modules and engines: known as foreign, and made anew.
- **The notes of events in a later form of the kept file: the old app takes them for none and writes new ones.** So the same holds as for the next line.
- **Files of `Services` in a later form: the old app cannot read them,** and `ReadFile` throws an `IOException`. They stay as they are for the day when the new app comes back. So change that form only when it has to be, and never together with something that a team may want to take back.

## A module that has to live long

What a game's team sends to phones for years keeps to what the standard has, or to a name with a number: `stacks-1`. Everything else in the table is ours to change.

[What was tried, and what was found](research/2026-12-27-a-new-version-of-the-core.md).
