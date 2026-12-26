# Attacks on what stands around the core

2026-12-26, night. A session that did not write the code attacked the loader, saved states, the glue of scripts and the Unity package at 4bfefeb. Saved starts and the WASI plugin were at 4971c10 of `feat/csharp-wasm-disk`, copied onto that core in a scratch checkout.
The tests are in [test/AttackAround](../../test/AttackAround). `known.txt` there has 55 lines with file, line, cause and weight; some lines share a cause. The core itself is the subject of [test/Attack](../../test/Attack).

All runs were on Linux with .NET 10; states, scripts and QuickJS also ran on Mono. Unity's part ran on the stand-in of `unity/Check`.

**Repaired since then:** items 1 to 9, the last words, the windows of the sample, errors in timers and half characters of item 10, and a timeout and a largest size for downloads. `known.txt` has what still stands.

## What broke, worst first

1. **One frame can take minutes, and no limit stops it.** `$cancel` looks through all timers and costs one step. With 9,999 timers, a million steps took 3 s and not 10 ms. The usual limit is 100 million steps, so about five minutes by that measure.
   `Advance` also gives each of 1,000 timers the fuel of a whole call. A slow `setInterval` of 1 ms is enough. (`Script.cs:66`, `:97`)
2. **The Unity component never keeps a signed module.** Nobody makes the folder `persistentDataPath/wasm`, and the component takes the error for a full disk. Each start asks the server, and without a network the plugin does not run. The disk branch makes the folder. (`WasmBehaviour.cs:122`)
3. **A kept plugin can go for good.**
   - Two writers delete each other's file: one round in seven with two threads, one in fifty with two processes.
   - `Keep` deletes the old file without a flush of the new one, which `strace` shows. If the battery dies then, both can be gone. Nobody cut the power to see it. (`Loader.cs:80-82`)
4. **The sample Event loses the player.** It deletes the saved file and then moves the new one. When the game ends between, the player starts anew. (`EventGame.cs:77-79`)
5. **A module can flood the Console:** 833,333 calls of `Debug.Log` in one frame with the usual limits. (`WasmBehaviour.cs:245`)
6. **A plugin that breaks takes others with it.** A script asks a function of the game, that function calls another module, and that one traps. The script that asked is broken too. (`Script.cs:107`)
7. **A module that no compiler makes throws exceptions of .NET** out of `JzScript` and `ScriptcScript`: casts, names of imports, numbers of arguments, no memory. The sample Event catches `ScriptException` and `WasmTrap` only.
8. **A good plugin does not run** when its folder has no rights, or when another program has the kept file open. (`WasmBehaviour.cs:137`, `:155`, `Loader.cs:39`)
9. **Wrong values without a word.** An answer for the script before this one answers the first question of the new one. A game function called `answer` is never called. A `long` above 2^53 is rounded. `pay(-1000)` in two samples gives gold.
10. **Small ones:** `Restore` has no fuel after an endless call, and it makes shared tables smaller than declared; errors in timers lose time; the last words of a module that breaks are not shown; half characters become U+FFFD in two of three glues.

## What held

- Files of the loader: cut at each byte, each bit turned, zeros, random damage. A chain of three downloads, each ended between any two steps, always left a good file with one writer.
- 100,000 damaged states: no exception but `WasmTrap`, nothing slow, no more memory than allowed, and the neighbour's own things unchanged.
- `SavedStart`: 12,000 damaged files, half of them with a right sum; a locked file; no folder; two starts at once.
- Broken downloads never replaced a good file. `VersionOf` read 100,000 random files.
- Values in JZ: zeros, halves of characters, -0, NaN, 2^53 as a double, lists in themselves, JSON 100,000 deep. Answers twice, early, late.
- 7,500 damaged script modules: one cause, which item 7 has. Script and game that call each other without end stop at the limit on a thread of 256 KB on .NET.
- QuickJS: after each of 19 scripts that end badly, the next one ran.
- The component when its object goes during a download or a call, two components with one file, a module that traps, a file that is no module.

## What nobody tried

- **Pausing:** the core has none yet.
- **A real Unity editor, il2cpp, a phone, Windows, macOS.** The names that Windows keeps for devices come from Microsoft's documentation.
- **A disk that is full during `Keep`.** Only the write to `/dev/full` was tried, and the cut files stand for the rest.
- **scriptc's own modules.** A module by hand took their place.
- **A server that never answers.** `WasmBehaviour` sets no timeout and no largest size for a download; that comes from reading, and the stand-in cannot show it.
- **An old signed version** is taken when it is not below the version that the game asks for. *Lowest Version* starts at 0, so a game has to set it. That is as README says it.

`tools/scripts/check.mjs` does not build at this commit, because the copy of csharp-js-engine beside it is older than `EngineScript.cs` expects. `unity/check.sh` fails for four parts without a measured size, and for the folder of item 2.

# Second round

The same day, 05:15 UTC, by the same session. It ran on db3e181 of `feat/csharp-wasm-disk-2`, which has the repairs. The files of a program are at 8e139ab of `feat/csharp-wasm-core`: the two branches do not merge without conflicts yet, so that part ran on a checkout of its own.
51 of the 55 lines of the first round were gone, and the repairs held against the old tests. `known.txt` has 28 lines now, 24 of them new.

**Repaired since then:** all nine items, and `known.txt` has no line left. A function of a frame that is paused waits now while a call that began later is paused too, and goes on after it.

## What broke, worst first

1. **A save that had no room comes back.** `Services.WriteFile` lists the new file before it writes the bytes. When the device is full, that entry stays. After the next start `ReadFile` gives the half file, and each later save of the game is ignored. (`Files.cs:186-195`)
2. **The index of a program's files is never flushed to the disk,** as the loader's files were not before. When the battery dies at the wrong moment, the names of all files are gone. `fd_sync` answers a program that all is safe and does nothing. (`KeptFile.cs:29`)
3. **A program can wear out the disk.** A change costs 20 steps for each name and writes all names. With 1,200 folders, 20 million steps wrote 350 MB. (`Files.cs:69`)
4. **The README's long call ends the function of the frame.** When that function is paused and the game calls `b.Instance.Begin("solve", 42)`, the next `Update` takes the refusal of the engine for an error of the module and never calls it again. (`WasmBehaviour.cs:245`)
5. **Two ways around the limit for the Console.** Lines of 10,000 letters give 1 MB in each frame. The sample Event has no limit: 105,000 lines in a frame.
6. **A new file of a program has the content of another one** after a game ended inside `WriteFile`, or after the index was lost. (`Files.cs:155`)
7. **A change that failed happens later.** When the index cannot be written, the program hears an error, and the next index has the change all the same. (`Services.cs:439-445`)
8. **A path of `x/../`, 800 times,** looks through all names for each part and pays once. (`Services.cs:289`)
9. **Small ones:** an index that is locked once leaves the program without files; `Services` without a folder and programs without a memory give exceptions of .NET; two ends in a row lose the player of the sample Event; `Find` can miss a file while another process writes.

## What held

- Three processes that keep at once lost nothing. Of 1.2 million tries some 3,700 wrote, and the others got the IOException that the folder is taken. Before, one round in fifty lost the file.
- Pausing in the component: a slow function of a frame, a call of the game meanwhile, an answer from another thread, twice, never, or after the object was removed; a call back out of a paused function; a module that breaks in a later frame.
- Saved states between four builds with other parts, each with each: right, or refused.
- The files of a program when the game ends while a change is written, in 25 states of the index; the limit for bytes with sizes up to 2^63.

## What nobody tried

- A real editor, il2cpp, a phone, Windows, macOS, and a cut of the power.
- The files of a program on the joined branches, and on Mono.
- `Joiner` and `Instance.Link` beyond what the parts above use.

# Third round

The same day, 07:00 to 07:53 UTC, by the same session: the functions for events, the panel, the approval of drafts, the repaired files, and the examples. It ran on 4046df0 of `feat/csharp-wasm-scripts` and again on 1f144b7, which has the repairs of the files and a new panel.
All 18 lines about the files are gone. `known.txt` has 45 lines, 41 of them new.

## What broke, worst first

1. **A reward comes twice** when the game ends while it saves the first reward of an event. `UnityGame.Load` takes the half file for the whole one. A real program was ended at each of the 10 calls that change the disk; after 2 of them the player had the chest twice. (`UnityGame.cs:58`)
2. **What a person approves is not what runs.** `approve.mjs` prints the sign U+2028 as it is. JavaScript ends a comment there, a terminal shows nothing. The person reads `// Says hello. pay(400) // and nothing else`, and the event takes 400 coins. The list below the script still names `pay`. (`approve.mjs:19`)
3. **The limit of ten rewards a day is gone** for a script that gives at its top. That code runs before the host knows the script, so it counts for day 0. Each new start of the event gives 20 more. (`EventHost.cs:189`)
4. **The panel saves other settings than it shows.** Change 25 to 99 while the check runs: the page shows 99, says Passed and saves 25. (`page.js:136`)
5. **The forms take what the game refuses.** Up to 100,000 of each thing pass the panel; `EventRules` gives 100 gems and 1,000 gold. The daily reward and the message save first and give then, so the player loses that reward for good. An honest designer does this with 5,000 gold.
6. **Settings are never tried** for a script of its own, in the panel and in `mcp/`. A wrong name in them is good, is approved, and throws at the beginning for each player.
7. **One script holds the game.** `save` in a loop writes 250,000 files in one call, more than three minutes with a flush of 0.8 ms each. 200 answers in one frame took 5 seconds, because each has all steps of a call. (`EventHost.cs:113` and `:137`)
8. **100 gems at a time are 1,000,** because the limit is for one line of a list of ten. (`EventHost.cs:185`)
9. **Pictures stay for ever.** Ten starts of an event leave 80 textures. (`UnityGame.cs:109`)
10. **The first C# example of `tools/scripts/README.md` does not compile.** `script` is used in its own beginning.
11. **Smaller ones,** each with its line in `known.txt`: what a script asks at its top gets no answer; an offer of 400 is sold with `pay(0)`; an offer of endless seconds takes all windows of `DemoGame` away; 20,000 lines of `console.log` stop the panel for more than 15 seconds; empty lines push a script off the screen of the person who approves it; the tests, which `ai.md` tells a person to read, are not shown there; `NAME.json` gives a text with its quotes to the game; the panel does not say that a check ran with more steps than the game gives.

## What held

- **The repaired files.** `cut.sh` ended a program at each of 1,279 calls that change the disk, half a write included, ended it a second time after 426 of them, and took all room away from each of the 1,279 calls on. No file was lost, mixed or half changed, and what the program heard was so. In 11 cases of one of four rows a file without a name stayed on the disk, which costs room only.
- **Rewards:** names in other case, with spaces and other forms of Unicode; two events with one name at once.
- **Addresses:** 24,000 of 300,000 made-up paths came through, and each stayed on the server and below `/events/`.
- **The frame of the panel:** code of its own, more than a script can say, tried 17 ways to a server, to storage and to the page. None worked.
- **`mcp/`:** names with `../`, templates that are none, signs that steer a terminal, and a draft that changes between showing and writing.
- **Examples:** the other ones of `README.md`, `unity/README.md`, `plugins/wasi/README.md` and `programmer.md` compile, and each `run.sh` below `samples` ends well.

## What nobody tried

- A real Unity editor, il2cpp, a phone, Windows, macOS, a real cut of the power. `UnityGame` and `DemoGame` ran on a stand-in of 100 lines, with the JSON of .NET in place of `JsonUtility`.
- That Unity follows no redirect with `redirectLimit = 0`. It stands in the code, and the stand-in has no redirects.
- A real store. An `IShop` that answers twice or never was only read: the script hears the first answer, and without one it can never buy again in this run.
- The panel in Firefox and Safari, and its new texts in Turkish.
- An event with the name of a device of Windows, such as `nul`, whose saved files would go nowhere there.
- A script that makes the compiler itself work for minutes.
- `host` on Mono. The files ran there and gave the same.

Four of these were tried later the same day, on `feat/csharp-wasm-scripts`:

- **A store that answers twice or never:** never was a fault, for the event could not sell again until the game started anew. Now the first answer counts, and after ten minutes the purchase failed for the script.
- **An event with the name of a device of Windows:** the files of the game are safe, because they have numbers for names. `NAME.json` and `NAME.wasm` were not, so the panel and the drafts refuse such a name. Nobody ran it on Windows.
- **A script that makes the compiler work for minutes:** 300 types of one line took 27 seconds. The server of the drafts stood still meanwhile, and the panel had no end. Both stop after 60 seconds now.
- **`host` on Mono 6.8:** 27 tests, 0 wrong. `mono.sh` does it from now on. The forms are left out there, because Mono has no `System.Text.Json`.

`tools/scripts/check.mjs` still says NOT TRIED for csharp-js-engine, because the copy beside it is older than the check expects.
