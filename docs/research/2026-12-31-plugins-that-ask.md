# A plugin asks what the app has

**Built.** A plugin in Rust, C, C++, Go or Kotlin asks `if game::has_gift()`, and one file runs in an old app and in a new one. The app has one rule for it, 0.5 to 0.8 KB zipped. This page says why it is this rule, for no app that players have can get another one.

## The rule

A plugin imports a function whose name is the question:

```wat
(import "guest:game/game" "HAS-gift" (func (result i32)))   ;; the question
(import "guest:game/game" "gift" (func (param i32)))        ;; the function itself
```

1. **`HAS-` before the name asks for that function, in the same module.** It takes nothing and gives 1 or 0. For a method there is a second form, `[static]hero.HAS-fly` for `[method]hero.fly`, because a `.wit` file cannot write the first one.
2. **To ask is what lets a function be missing.** The plugin starts without it. A function that it calls and never asks for is needed as before, and the error at the start names it.
3. **A call of a function that is not there ends the plugin:** `nothing gives the function guest:game/game.gift. A plugin can ask for it first`.
4. **A method of a class that the app does not know may be missing too,** in a plugin that asks for something. Nobody can have such an object, so nobody can call it. To ask for what gives the object is enough.

Nothing else is new in the app: no list, no section of the file, no version, no format.

## Why it is enough for ever

- **Each tool can write it.** A name of an import is all that it needs, and whoever can call a function of the game can write one. No tool has to know a section, a flag or a text in the memory.
- **Each tool can read it.** The question stands in the list of imports. `publish.mjs` sees what a plugin asks for without running it, and so does a tool that nobody has written yet.
- **An old app never takes something else for a question.** `HAS-` has large letters, and no class with `[Guest]` makes such a name. `has-gift` in small letters would have been wrong: a game can have a method `HasGift`, which says whether the player got one. An old app without that method would have answered "no" for it, and the plugin would have believed it.
- **A later question is an ordinary function.** Should somebody want to ask for more some day, a new function such as `app.describe` can tell it, and a plugin asks for that one with `HAS-describe`. A question with other types is a function that an app of today does not know, and says so.
- **Any other form can be translated.** The file lies on a server. When compilers write questions in a form of their own one day, a tool renames the imports before the upload.

## What others did

| | What it does | What of it is here |
|---|---|---|
| [`respondsToSelector:`](https://developer.apple.com/documentation/objectivec/nsobjectprotocol/respondstoselector(_:)) of Apple, [`IsMethodPresent`](https://learn.microsoft.com/en-us/uwp/api/windows.foundation.metadata.apiinformation.ismethodpresent) of Windows, `vkGetInstanceProcAddr` | ask for the thing itself, by its name | **taken.** Nobody can write the wrong number |
| `@available(iOS 17, *)`, `SDK_INT`, the versions of Play Services | ask for a number, and the compiler or a lint reminds you | not taken: somebody has to keep the numbers right. The reminder is [a part of the plan](2026-12-31-apps-of-different-ages.md) for scripts |
| weak symbols of ELF and Mach-O | the linker writes down that a symbol may be missing, and its address is null then | the two halves are taken, a mark and a question. The address is not: a function of WebAssembly has none, and [`Linking.md`](https://github.com/WebAssembly/tool-conventions/blob/main/Linking.md) has no such mark for an import |
| `--allow-undefined` of wasm-ld | makes an import of each function that nobody has | nothing to take: it says what the linker lets pass, and nothing about the app |
| `define_unknown_imports_as_traps` of Wasmtime | the host lets everything be missing | we have it, `MissingFunctionsTrap`. It is the host that decides, and then nobody knows what a plugin really needs |
| `-52`, "function not supported", in [our own `app` and `http`](../doors.md) | a missing function answers with an error | stays. But it needs a call that does no harm, a result, and a number that no function gives |
| `@since` and `@unstable` of [WIT](https://github.com/WebAssembly/component-model/blob/main/design/mvp/WIT.md#feature-gates) | says from when on something is there, for whoever makes a program | not taken: it is gone when the program runs |
| [optional imports](https://github.com/WebAssembly/component-model/issues/555) of the Component Model, planned since 2025 | an import `[is-available]gift` beside `gift`, in the same module, that gives 1 or 0; a stub that traps | **the same shape,** found again after ours was drawn. The tool that makes a component answers there, not the host. [A later proposal](https://github.com/WebAssembly/component-model/pull/775), of December 2026, lets the host answer. Both are open, and no compiler writes either today |
| [`requires_staking`](https://github.com/CosmWasm/cosmwasm/blob/main/docs/CAPABILITIES.md) of CosmWasm | an export without code whose name says what a contract wants | **taken: the name is the message.** Tools throw sections away, and never a function that somebody uses |
| [feature detection](https://github.com/WebAssembly/feature-detection) of WebAssembly | asks for instructions, not for functions | not taken. [`lower.mjs -for`](../doors.md#what-the-app-says-of-itself) makes the file for the app |

`[is-available]gift` as the name was looked at. A `.wit` file cannot have it, so today's `wit-bindgen` cannot write it, and the proposal may still take another one. When it stays, renaming is one line in a tool.

## Who says "may be missing"

Whoever asks. The author writes `if game::has_gift()` and nothing else, and the linker does the rest: a question that nobody asks is not in the file. That was tried with all five languages. `game.wit` offered 15 questions, the plugin asked 6, and each of the five files has just these 6.

So the list `needs` of [the kit](../live-game.md#apps-of-different-ages) stays right. `publish.mjs` leaves out what the plugin asks for, and keeps what it calls without asking. The functions of a new class stay in the list, and the kit passes over them in an app that does not know the class. `Imports.CanImport` does not: it says what the game gives, and for some hours it said "yes" there. Then `tools/run`, which takes the place of what nobody gives, would have left them out.

## What holds for what

| | |
|---|---|
| a function, also one that can fail, a property, or the setting of one | asked for by its name: `has_gift`, `has_gold`, `has_set_gold` |
| a function with a `Task` | the same |
| a function of an object | asked for at the class, without an object: `Hero::has_fly()` |
| a whole new class | ask for what gives the object. Its own functions need no question |
| a function that a class got later, when the app has the class | needs a question of its own. Without one the plugin does not start there |
| a second class that guests begin with, such as `shop` beside `game` | each of its functions needs a question. Easier: let `game` give the shop as an object |
| a new function with a new struct or enum | asked for as any other. The check of the structs passes over functions that the app does not have |
| **a struct with a new field, also an optional one** | **not.** A plugin has a field by its place. It does not start, whether it asks or not, and the error names the struct. A new function with a new struct is the way |
| **an enum with a new case** | **not.** An old plugin runs in the new app. A plugin made with the new enum does not start in the old app when it uses a function with that enum |
| **the same name with other types** | **not.** It is an error at the start, as before. The types of a function never change |
| `app` and `http` of the engine | asked for in the same way. What is missing gives -52 as before |
| `app_event` | nothing to ask: the plugin offers it and the app looks for it. Whether an app calls it, a plugin learns only when it does |
| a component | our `ComponentInstance` takes no `[Guest]` class. Of functions that it gets from `Imports` a question has its answer, and a missing one is an error at the start all the same: it links each function alone. [`join.mjs --known`](../../plugins/components/join/README.md#without-this-class) makes a plain module of it, and the questions still stand in it. Another host needs both functions |
| a plugin in Extism's form | an import by hand, `extism:host/user` and `HAS-gift`. `ExtismPlugin` let each function be missing before, and now it answers too |
| scripts | ask as before, `if (game.gift)` |

**Why another type is not simply "no".** It was built and measured: some 400 bytes of machine code more. It would help a game that changed the arguments of a function, which [no game should do](../new-version.md#a-new-version-of-the-app). The error says which function it is, and the kit gives the old app the version before.

## In each language

| | A function | A function of an object |
|---|---|---|
| Rust | `if game::has_gift() { game::gift(5) }` | `Hero::has_fly()` |
| C | `if (guest_game_game_has_gift()) guest_game_game_gift(5);` | `guest_game_game_static_hero_has_fly()` |
| C++ | `if (game::HasGift()) game::Gift(5);` | `game::Hero::HasFly()` |
| Go | `if game.HasGift() { game.Gift(5) }` | `game.HeroHasFly()` |
| Kotlin | `if (game.hasGift()) game.gift(5)` | `Hero.hasFly()` |

wit-bindgen 0.58 makes the first four from `game.wit`, where the generator writes one line for each question. It also has a generator for C# and one for MoonBit; that of MoonBit made the right names, and nobody ran them.

By hand, for any other tool:

```c
__attribute__((import_module("game"), import_name("HAS-gift"))) int has_gift(void);
```

**One thing goes only by hand:** a class with both `Gift` and `HasGift`. In a `.wit` file the two names would be one, so the generator leaves the question for `Gift` out and says so in a line of the file.

## What it costs

- **In the app:** 537 bytes with stripping *High* and 747 with *Minimal*, zipped, on ARM64 with `-Os`, the mean of four builds each. It is 624 and 324 bytes of machine code. One build alone says anything between 0.1 and 1 KB, because a single instruction more in the front moves the zipped size by up to 450 bytes. [size.sh](2026-12-31-plugins-that-ask/size.sh)
- **In a plugin that asks nothing:** 158 bytes in Rust, 158 in C++ and 181 in Kotlin, for a class with 9 members. It is the note with the types, which knows the questions too.
- **At the start:** nothing for a plugin whose functions are all there. Each function that is missing makes the engine look through the imports once, and that costs steps, so a hostile module ends at its limit.

A list of the questions, made once for each start, was some 100 bytes of machine code more in one build each. `string.Replace` alone was 1.5 KB of machine code with stripping *High*, for nothing else in the engine uses it.

## What can go wrong, and stay wrong

- **A function with the same types and another meaning.** The answer is 1, and the plugin does the wrong thing. Only a new name helps.
- **A question and no look at the answer.** The plugin starts, and ends when it calls the function. The report of the kit has its name.
- **One place asks, another one does not.** The same. No compiler says it.
- **A class with a new name.** `Boss` becomes `BigBoss` in C#, and the function that gives it stays. For a plugin that asks for something else the old class is one that nobody can have. So it starts, gets the object, and ends at its first call. Before, it did not start. A plugin that asks for nothing still does not. Do not rename a class that plugins know.
- **A plugin that lies** harms only itself. It can say that it can do without a function, and then it ends in the middle. That is no more than any plugin can do.
- **An answer that a plugin keeps.** A saved state can go on in the next app, and a variable in it still says "no". Ask where you need it.
- **A plugin that `tools/started` starts ahead** cannot ask in its start: there is no app yet, and the tool ends with the name of the question.

## Turned down

- **One function `has(name)` with a text.** The file would not say what it asks for, so each function would have to be allowed to be missing, and the list `needs` would be wrong.
- **A section in the file with a list.** Go and Kotlin cannot write one, each needs a tool behind the compiler, and other tools throw sections away.
- **A question in small letters, `has-gift`.** See above: it can be a function of the game.
- **An interface of its own for questions,** `has::gift()`. It reads well, but the app would have to know which interface it speaks of, and there is no such rule for a plain module.
- **A plugin that asks for one thing may lack everything.** 340 to 740 bytes of machine code less in the app, in one build each, and one question would have taken the promise away that a plugin does not end in the middle.

## How it was tried

[test/Ages](../../test/Ages/run.sh) has one game at two ages and one plugin in five languages. Each file plays in both apps, on .NET and as il2cpp code for x64, with all parts and with those of *Tiny*. `test/Branches` has the rule itself, `test/Guests/shapes.sh` the structs, `samples/live-game/run.sh` the kit with an old and a new app, and `test/AttackGuests2` a class whose names get in the way, for all compilers. 20 planted faults stand in `test/Faults`, and the tests notice each one.

**Not tried:** on a phone, in a browser, and in Unity itself.

## A second look

2027-01-01. An agent that had no part in the work, another model than the one that wrote it, tried to break the rule with small programs, in an hour. The name, the type and the rule stay as they are. What it found:

- **Long names cost steps that nobody counted. Repaired.** For each missing function the engine reads the names of all imports. It counted 16 steps for each, however long the name was. A file of 10 MB with ten questions of a million letters took 6.4 s to start, and most of its 20 million steps were left. An engine in an app stays for years, so this was the one thing that could not wait. Now each letter counts.
- **`Instance.Link` refuses a module with a question,** unless the other module exports a function with its name. It stays so: that module can come from a server, and a silent "no" for a function that is there would be worse.
- **Without `-Os` a linker leaves all questions in the file,** 15 in place of 6 for the plugin of `test/Ages`. Then nearly every function counts as one that may be missing. The guide says so now.
- **A member `HasGift` that comes later takes the place of the question** in the source of a plugin, and it still compiles. The guide says so. A warning of the generator could follow.
- **Tools on the way:** `wasm-opt` 134, AssemblyScript and Zig keep a question that is used. wit-bindgen 0.58 writes it for C# too, which was not compiled. TinyGo, componentize-js and componentize-py were not tried.

**What can no question carry?** A parameter with another type, a new case of an enum and a new field of a record. They need a function with a new name.
