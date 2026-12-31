# Windows that a server sends after the release

2026-12-31. No server can bring C# into an app that is out. So whoever wants a new window for an event next year has to put the C# for it into the app now. This is what we built for that, what it costs, and what nobody has seen yet. The page for a team is [windows.md](../../unity/windows.md).

## What we chose

**1. A window is a prefab in an asset bundle, and a script finds its parts by name on a list.** The list is a component, `WindowParts`, with names and objects and nothing else. A path such as `Panel/Top/Button` would break when a designer moves the button. A bundle carries no code: it says the assembly, the namespace and the name of a class, and the app has to have it. So the component must never be renamed.

**2. One class for scripts, `windows`, with 16 functions.** What a player does comes to one function of the script, `onWindow(window, part, number)`. One function for each button would need a new idea for each new part, and a function of the script cannot go to the game anyway.

**3. Movement is told once.** A script hands over a list of steps, and C# moves the window in each frame. `play` gives a task for the end, and `move` does not wait. All values count from where the designer put the part: a script need not know the layout.

**4. The newest call has a part.** Two movements that pull at one part would make it tremble. An endless one that has lost its part does not get it back at its next round. The first form did that: the picture of the example flew to the title and jumped back.

**5. A file is known by its name.** Unity keeps a file on the device by its name and a version. A new window is a new name, so the app needs no list of versions and asks the server once. In a browser Unity keeps none.

**6. The limits are those of the component for plugins:** 5 minutes, 30 seconds for the first byte, 64 MB, no redirect. A script says a name of small letters, digits, `-` and `_`, never an address.

### What we share with the games made of scripts

**Only the curve of a movement,** [`Tween.cs`](../../unity/Samples/ScriptGames/Tween.cs), 40 lines. The package puts it into both samples. The rest of `Stage` does not fit: it moves things that it made and that Unity only shows. Here Unity and the designer own the parts, their place can change behind our back, and steps follow each other. A shared form would have been longer than both.

### What is not in it

A camera, physics, lists of thousands of rows, a language for layouts, sounds. A game adds each as a method of its own class beside `windows`.

## What it costs

| | |
|---|---:|
| C# in the app, machine code and metadata, zipped, for ARM64, with *Minimal* and with *High* | 67 KB |
| what `link.xml` keeps on top, at most | 62 KB with *Minimal*, 70 with *High* |
| lines with code: component, windows, loading, movement | 780 |
| the example and its component | 195 |
| the menu for the editor, not in an app | 70 |

It was asked for in about 250 lines and is three times that. A third is the server: limits, errors, a script that ends in the middle. Another third are errors with words and the inputs that nobody can add later: a switch, a slider, a field.

[size.sh](2026-12-31-windows-from-a-server/size.sh) measures the size in a game that has windows of its own, for otherwise Unity UI itself would count, some 1.2 MB with all that hangs on it. The linker saw Unity UI as a part of Unity there and took out what the game did not use. When a project keeps it whole, `link.xml` costs less.

**A window with 100 parts,** 96 texts and 4 pictures, `test/Windows/run.sh cost`:

| | Calls | Steps, JavaScript | Steps, Lua | Time later |
|---|---:|---:|---:|---:|
| open it | 1 | 1,500 | 2,300 | 3 ms, nearly all of it the stand-in's copy of 100 objects |
| `fill`, all in one call | 1 | 47,000 | 31,000 | 0.1 to 0.2 ms |
| `text` and `picture`, one after the other | 100 | 118,000 | 136,000 | 0.3 to 0.4 ms |
| 50 rows with 2 texts, one call | 1 | 26,000 | 18,000 | 6 ms, nearly all of it copies too |
| fly in, two steps | 1 | 5,400 | 5,500 | 0.04 ms |

**The first one takes 25 ms to open and 5 ms to fill** with JavaScript on the stand-in, where .NET compiles the C# at the first call. An app has that done before. The same second window needs 3 ms. With Lua, which ran after it, the first is as fast as the others. Times are from .NET 10 on a machine with a load of 6; steps are exact for JavaScript and differ by a hundredth in Lua.

**None of this says how long Unity takes.** Its first window is slow by itself, for fonts, layout and shaders. The page shows how to open one behind the loading screen, and the Mac list measures whether that helps.

## What was tried, and what was not

- **On the stand-in for Unity:** `test/Windows/run.sh`, 165 checks, a part of `test/check.sh guests`. A player goes through the example in both languages. The server is slow, silent, wrong, gone, or sends 70 MB. Scripts end at each frame of a download. The game destroys a part, a row, a window and the canvas. The script of the page is played too.
- **28 mistakes planted** into the C#, one after the other. One was not noticed at first, and its check is better now: a part that flies to another part in a window that stands elsewhere.
- **Compiled** with the compiler and the DLLs of Unity 6000.0, against the sources of Unity UI 3.0.0-exp.4 with TextMeshPro, the only ones that Unity's registry gives as a file. Four files of TextMeshPro needed one more `using` for that. Not against 2022.3.
- **No Unity has built or loaded a file yet.** What a stripped app does with one is known from Unity's manual alone. The manual says that content built apart from the app cannot use types that were taken out of it, and that a `link.xml` or the bundle's manifest at the build of the app keeps them ([managed code stripping](https://docs.unity.com/en-us/engine/6000.3/manual/programming-environment/script-compilation/managed-code-stripping/content)). It also says that bundles fit one platform ([platforms](https://docs.unity.com/en-us/engine/6000.0/manual/assets-and-media/assets-managing-runtime/assetbundles-section/platforms)), and that a browser keeps none and has them whole in memory ([Web](https://docs.unity3d.com/6000.0/Documentation/Manual/webgl-assetbundles.html)).
- **Not known:** whether a file of a newer Unity loads in an older app, and which forms of a built-in shader an app leaves out. [The steps for a Mac](../../unity/MAC.md#windows-from-a-server) ask both.

## What is not good yet

1. **A file is not signed.** It comes over https and has no code, but who gets into the server can show any window. A plugin has a signature. The same for windows would mean to load the file as bytes, check them and give them to Unity, which holds the file twice in memory for a moment.
2. **A font is in each file** that uses it, also one that the app has. The menu says how large each file is.
3. **Two scripts at the same time cannot have the same file open,** for Unity allows it once.
4. **An `Animator` follows the time of the game.** When a game stops its time in a window, `clip` never ends unless the designer sets it to unscaled time.
