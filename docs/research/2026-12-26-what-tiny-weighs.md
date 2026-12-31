# What Tiny weighs, and what can go

2026-12-26, on the core just before 26f47c39d and after it. ARM64, `-Os`, zipped, less the same game without the engine: Unity 6000.0's own il2cpp, clang and lld on Linux. M is the stripping level Minimal, H is High. The question: Tiny below 90 KB, the core alone below 50.

**Not by trimming. Tiny was 129.8 KB with Minimal. The thinner door for files (some 18 KB) and a game without the Unity components (9) bring it to about 103. Below 90 it comes only when the server also translates the modules (10 to 14).**

**Something else is worth more: two flags for clang and the linker make a whole Android game smaller by twice what the engine adds.** We do not take them: [why](#flags-for-the-whole-game).

## The parts

Each line is what the part adds on top of those before it.

| | M | H | Who needs it before anything came from a server | How to get it out |
|---|---:|---:|---|---|
| Core: read, translate, run | 63.6 | 53.8 | everybody | see below |
| Validator | 5.0 | 7.6 | everybody who does not check on the server | `WASM_NO_VALIDATOR`: a wrong module then disturbs its own store |
| Memory in pieces | 2.4 | 1.0 | modules that ask for much and use little | `WASM_NO_PIECES` |
| Pausing | 4.6 | 0.5 | calls over many frames, answers that come later. Cannot come later | `WASM_NO_PAUSE` |
| Stacks | 7.6 | 4.8 | plugins with tasks. Cannot come later | `WASM_NO_STACKS` |
| Services | 31.2 | | files, time, random numbers for plugins | [the thinner door](2026-12-26-thin-door.md): 8 to 10 stay |
| Kept modules | 5.7 | | the second start without a network | `WASM_NO_LOADER` |
| Unity components | 9.8 | | scenes. C# of your own does not need them | `WASM_NO_BEHAVIOUR`, new: 8.9 and 14.3 |
| **Tiny** | **129.8** | **120.8** | | |

With High the linker takes out what the measured game does not call, so the last lines have no number of their own there.

## What a line of C# costs

Hundred of each, added to the core, Minimal:

| | bytes, zipped, for one |
|---|---:|
| a property with `get` and `set` | 83 |
| a small method, beside what it does | 51 |
| an error with a text of three words | 30 |
| a constant | 15 |

A method has a name, a line in the metadata and one for each parameter, an address that the loader moves, and a line in the tables for exceptions. Tiny has 451 methods, 158 constants and 35 properties in the core, so some 28 KB of it are not what it does but how many pieces it has. Minimal keeps all of them, used or not. High takes constants and unused methods out, which is most of the 9 KB between the two.

## What was tried

| | Tiny, M | Built |
|---|---:|---|
| The Unity components as a part with a tick | -8.9 | yes, on as before |
| Three methods that no part of Tiny called | -0.3 | yes |
| Errors as numbers, their texts on a page | -2.2 | no: everybody who gets one pays for it |
| The texts in one long string | +1.2 | no |
| Without il2cpp's checks of null | -4.6 | no: a fault of the core would end the app and not the module |
| Tooltips of the inspector only in the editor | -0.4 | no |
| Constants in an assembly that the linker drops | -2.4, estimated from the table above | no: two assemblies for 2 % |
| Methods with one caller written into it | -1 to -2, estimated | no: 25 changes that make the code harder to read |
| Short names for what is not public | [-1.2 for the core](2026-12-26-smaller-still.md) | no |
| **Modules that are translated already**, no compiler and no validator in the app | **-10.4**, H -14.2 | no, a decision |

**Modules that are translated already.** The core alone goes to 56.8 (M) and 43.3 (H). A server, or the computer that builds the plugins, would run the core's own compiler and send register code. What that costs:

- The download of a module grows by 1.2 to 1.5 times: QuickJS from 303 to 398 KB, an event of a game from 34 to 53, both with gzip and with each column of the code by itself.
- The app cannot run a plain `.wasm` file.
- The register code becomes a format that later versions have to read. Today it can change each day.
- The numbers of functions and globals have to be put in when a module is loaded. That code is not in the measurement and takes perhaps 1 KB.
- Without a validator a wrong file disturbs its own store. It still reaches nothing of C#. A signature is what stands against strangers.

It pays for an app that loads few and small modules, and it could be a tick. I would wait until somebody asks for it.

## Flags for the whole game

The tables for exceptions are 15.6 of Tiny's 130 KB, and the addresses for the loader 7.5. Both are as large for all the rest of a game. I looked at what Unity gives to clang and to the linker for Android: `-Os`, `--icf=safe`, and nothing for these two.

A small game with `UnityWebRequest`, all of its machine code, KB zipped, Minimal:

| | without the engine | with Tiny |
|---|---:|---:|
| as Unity builds it | 2,740 | 2,846 |
| `-fno-asynchronous-unwind-tables` | 2,664 | 2,766 |
| and `--icf=safe`, which Unity has for Android | 2,645 | 2,746 |
| and `-Wl,--pack-dyn-relocs=android` | **2,509** | **2,609** |
| and `-Oz` in the place of `-Os` | 2,432 | 2,529 |

**So a game with these flags and the engine is 130 KB smaller than it is today without the engine.** The two flags bring 76 and 135 KB here, and more in a larger game.

- `-fno-asynchronous-unwind-tables`: clang writes for each instruction of a function how to leave it, for debuggers and profilers. Exceptions of C++ need that at calls only. The tests for safety, stacks and use pass as IL2CPP code with it. A crash report from the middle of a function can have fewer lines.
- `--pack-dyn-relocs=android`: the system reads this form since Android 6 (API 23). Unity 6 asks for that at least, 2022.3 can be set lower. Not tried here, because Linux cannot start such a program.
- `-Oz` is slower. How much is not measured.
- iOS has other tables. Not measured.

A game sets them in an editor script: `PlayerSettings.SetAdditionalIl2CppArgs("--compiler-flags=-fno-asynchronous-unwind-tables --linker-flags=-Wl,--pack-dyn-relocs=android")`. That compiler flags arrive there [was seen on a Mac](2026-12-26-a-step-after-il2cpp.md#compiler-flags); linker flags were not tried.

**Taken out on 2026-12-27.** For some hours the page of settings had a tick for them. The owner does not want that a package for plugins changes how a whole game is compiled, or tells people to do so: many build with what Unity does when nobody chooses. The flags work on a phone, and [that report](2026-12-27-flags-for-the-whole-game.md) has the numbers.

## Between Minimal and High

Minimal is what Unity does when nobody chooses, and Tiny weighs 8 KB more with it than with High (2026-12-27). Unity's linker copies our assembly whole there, because it takes it for the game's own code. What High removes from Tiny, when the game uses each part:

| | how many | about |
|---|---:|---:|
| names of constants, nearly all of them our instructions (`Op`) | 134 of 158 | 2 KB |
| methods, most of them for a game to call: `Memory.ReadInt`, `Execution.RunFor`, `Loader.Find`, `Services.FileNames` | 52 of 450 | 3 KB |
| properties | 14 of 38 | 1 KB |

The rest is in .NET's own library. **There is no part left in Tiny that is there for nobody**, but `Instance.Run`, which only programs of WASI need, with 0.2 KB. The constants could go if the package had numbers in their place, and then nobody could read the code that they get. I would not do it.

**A package cannot ask for more than Minimal for itself.** Tried with Unity's linker of 6000.0, and our assembly stayed at its 147,968 bytes each time, where High makes 97,792 of it:

- `<assembly fullname="PocketWasm" preserve="nothing"/>` in a `link.xml`, the same without `preserve`, with `action="link"`, and with `preserve="nothing"` for a type;
- the level Low.

.NET's attribute `IsTrimmable` is no word that this linker has. One way is left: `IPostBuildPlayerScriptDLLs` is a public hook between the compiler and the linker, where a tool of our own could take out of `PocketWasm.dll` what no other assembly refers to. It would change nothing of the game's code. It would also be a linker that we have to keep right for each editor, for 6 KB of Tiny. A game that has *Full* and uses little of it would save more: a third of the assembly in the small trial above. Not tried.

## Run it

`tools/sizes.py try TINY CORE "mine=WASM_NO_..."` prints what a set of parts adds and what the whole game weighs. For the flags put `FLAGS=-fno-asynchronous-unwind-tables LINK=-Wl,--pack-dyn-relocs=android` in front of it.
