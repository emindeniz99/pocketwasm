# A game that is made of scripts, and changes while you type

2026-12-31. A demo and a way of working: the app has a small, fixed host in C#, and the whole game is a script in JavaScript or Lua that comes from outside. This page was written before the code. [What came out](#what-came-out) stands at the end.

## 1. What the host gives to scripts

**29 functions of one class, `stage`.** Everything on the screen is a *thing* with a number: a picture, a text, a button. A script says where a thing shall go and in which time, and C# moves it. So a script has nothing to do in most frames.

| | |
|---|---|
| Put things there | `view`, `picture`, `add`, `text`, `button`, `remove`, `label`, `count`, `paint`, `layer`, `group` |
| Move them, told once | `move`, `scale`, `turn`, `path`, `chase`, `steer`, `drag` |
| Make it feel good | `flash`, `burst`, `rise`, `shake`, `sound` |
| Ask, many things in one call | `place`, `hits`, `near` |
| Time and saved data | `pace`, `save`, `load` |

The host calls up to five functions of the script, and a script leaves out what it does not need: `start()`, `build()`, `frame(seconds)`, `touch(what, x, y, thing)` and `arrived(thing)`.

- **Why told once:** one call from QuickJS costs about 20 µs on a cheap phone. 60 enemies that a script moves by itself are 60 calls in each frame, 1.2 ms. `chase` is one call for the life of an enemy.
- **Why groups:** `hits("shots", "enemies")` gives all pairs that touch, in one call. The script would need the place of each thing, and a loop in a loop.
- **The three games ask for it:** the arena wants `chase`, `steer`, `hits`, `near`. The board wants `drag` and `move`. A tower defence wants `path`, `near` and `arrived`. The rest serves all.
- **Pictures are text.** `picture("slime", ["..gg..", ".gggg."])` has a letter for each colour. Beside that there are seven shapes, made in C#. So a game ships no art, and a change of one letter changes each slime on the screen.
- **No emoji.** Unity's text in WebGL has the letters of its own font only, for a page has no fonts of the system. It shows nothing for an emoji, as far as we know: nobody tried it here.
- **Sounds are four numbers:** from which pitch to which, how long, and what kind.
- **Sprites and not Unity UI.** A project from the command line lacks the package Unity UI, and a canvas is built anew when one part of it moves. `SpriteRenderer`, `TextMesh` and a camera are in each project.

Not there, on purpose: physics, a camera that follows, a list that scrolls, pictures from a server, several fingers.

## 2. What happens when a script changes

**The state stays, and the picture is made anew.**

1. The script keeps what it wants to keep in the global table `state`: numbers, texts, lists, tables.
2. The new script gets an engine of its own. The old one waits beside it.
3. The host gives it the old `state`. Things that are in a group stay where they are: they are the actors. All others go, and `build()` makes them anew. So a new colour of a window shows at once, and no enemy jumps.
4. `build()` and one frame run. When both went well, the new script has the game.

| | |
|---|---|
| The new script has an error | the same once more without the old state, for it may be of another form. When that fails too, everything is put back, the old script plays on, and the message with its line is shown |
| It has an endless loop | the engine stops it at its limit of steps, and the old script plays on |
| An error comes later, in the middle of the game | the message is shown once, and the next frame calls the script again |
| An endless loop comes later | the engine is lost, for it stands in the middle of its work. The host remembers `state` and all things once in each second. It starts a new engine and goes on from there: with the same script, and with the one before when this one stopped twice within five seconds |

**Why a new engine and not `Checkpoint`.** With `Checkpoint` an engine goes back to a moment before the loop. The browser's own engine has none, and in the same engine `const` of the old script is in the way of the new one. A new engine works everywhere and costs some milliseconds.

**A game from the front** is a button, and what happens when another game comes.

## 3. How a changed script gets into the game

One form for all ways: a small piece of JSON with `do`: `script`, `run`, `touch`, `look`. One function in the game answers it.

- **On a web page:** the page calls `SendMessage`, and the game answers through a `.jslib` of the sample. The page is a template for WebGL that lies in the sample.
- **In the editor and on a phone:** `node tools/live/live.mjs serve arena.js` on the PC, Node and no packages. The game asks it over HTTP and waits up to ten seconds for the next command. What the game prints and its errors come back.
- **Without a window:** `send`, `run`, `touch` and `look` in the terminal ask the same server. `look` gives what is on the screen as text, or as an SVG, for the host knows all shapes. The end code says whether it went well. So an agent can change a line, touch, and look.

**Who may send a script:**

- **The receiving part is compiled in the editor and in development builds only.**
- **A code that never goes over the network.** Both sides know it. Each request and each answer has a sum of its bytes, a new random number and the code (HMAC-SHA-256). The game takes a command only with the right sum over the number that it just sent. So a stranger who takes the address of the PC cannot send a script, and who listens does not learn the code. A plain token in a header would give both away.
- **The server listens on this PC alone** until you say `--lan`, and takes commands from this PC alone.

Somebody in the same network can still read scripts and lines, for this is HTTP.

## 4. Which engine in the browser

**The demo runs its scripts with the interpreter at first, and a box on the page changes to the browser's engine.** Beside it stands the time of a frame.

- Phones have the interpreter and nothing else. A demo that shows the browser's engine without a word would promise 14 to 19 times the speed that a phone has.
- A game for WebGL should take the browser's engine, and the box shows what it brings.
- The endless loop ends in both.

## Where it lies

| | |
|---|---|
| `unity/Samples/ScriptGames` | the sample: the host, the games, the web page. In the package, so that a stranger has it with one click |
| `tools/live` | the server and the commands |
| `test/ScriptGames` | the tests on the stand-in for Unity, and a game without a window that the tool can talk to |
| `unity/script-games.md` | how to use it |

## What came out

**All of it runs on the stand-in for Unity, and nothing of it in Unity yet.** The host was compiled with the compiler and the DLLs of Unity 6000.0, and as a program by its il2cpp. [What a Mac has to do](../../unity/MAC.md#the-games-made-of-scripts).

| Built | Lines | |
|---|---:|---|
| the arena, JavaScript | 201 | waves, shots, gold that comes to the hero, a shop |
| the garden board, Lua | 178 | pull equal plants together, orders, better seeds |
| the towers, JavaScript | 164 | a way with corners, nine places, better towers |
| the host in C# | 2,400 | without Live Link |
| the web page | 200 | no library |
| `tools/live` | 230 | Node alone |

**The 29 functions were enough for all three games.** None was added for one of them. Two rules had to be learned from the games: a picture on a button has to let the finger through, and a counter has to run while `pace(0)` stops the game, for the player buys then.

### Numbers

On .NET 10 with 4 cores that had a load of 10 to 20, so times are rough and steps are exact. `test/ScriptGames/run.sh cost` measures them, over ten seconds of each game.

| | Arena, wave 10 | Board, nobody touches | Towers, 9 of them, wave 5 |
|---|---:|---:|---:|
| Calls of the host for each frame | 2.9 | 0 | 1.2 |
| the most in one frame | 26 to 37 | 0 | 17 |
| Steps of `frame()`, mean | 16,000 | 0 | 11,000 |
| the most | 62,000 | 0 | 44,000 |
| **The script in a frame,** typical | 0.1 ms | 0 | 0.06 ms |
| the worst of 600 frames, in five runs | 0.5 to 0.7, once 4.3 | 0.1 | 0.8 to 1.0 |
| A whole frame, host and stand-in too | 0.12 ms | 0.01 ms | 0.07 ms |
| Garbage of C# in a frame, 0.9 KB of it by the stand-in | 1.1 KB | 0.9 KB | 1.6 KB |
| A changed script holds one frame for | 9 to 15 ms | 6 to 10 ms | 9 to 13 ms |

- **120 frames a second leave 8.3 ms, and the scripts take a hundredth of it here.** What Unity needs to draw comes on top, and nobody has measured that. The one frame with 4.3 ms was most likely another program on this machine. .NET also compiled the main loop anew in the middle of a game, 20 ms in one frame, until the measurement told it not to; an app of IL2CPP does not do that. What a touch costs is not in the table.
- **An endless loop holds the game for 22 to 37 ms.** A script may take 5 million steps in a frame, which is 80 times what the busiest frame of the games took. To read a script of 200 lines takes a million by itself, so a new one may take 25 million until it stands. It was 10 million for both at first, and 34 to 58 ms.
- **On a cheap phone, by our older measurements and not tried:** scripts would take about 1 ms of a frame in the arena, a changed script a tenth of a second, and an endless loop 0.1 to 0.3 s. That is a jerk that one sees.
- **The host adds 84 KB to an app,** machine code and metadata, zipped, for ARM64 with stripping Minimal, in a game that has sprites, texts, sounds and input already. The C# of Unity for those is 33 KB more in a game without them. It was 20 KB more before a `Dictionary` of `int`, a sort of two arrays and lists of values went. Live Link is 23 KB more in a development build and nothing in a release. [size.sh](2026-12-31-a-game-made-of-scripts/size.sh) measures it.
- **A game is 2 KB, zipped.** QuickJS is 308 KB once, Lua 108.

### What the tests found

- **A new script was tried with a frame of 0 seconds at first.** The arena does nothing then, so an endless loop in `frame` was found one frame too late, with the old engine gone. Now the first frame is 1/60 s long.
- **After a script that failed, the old texts were gone from the screen,** though the state was right: the things of before had not been told to draw themselves again.
- **Unity's own C# has one namespace for all samples in our check,** and the sample *Open door* has a class `Thing` too. The games have a namespace of their own.

### What is not good yet

1. **An endless loop has no line,** only "in frame". The engine is stopped from outside and nobody knows where in the script it stood. QuickJS could write its place down when it is stopped; that is a change of the engine.
2. **`const` and constants show at the next use.** A changed `MONSTER_SPEED` is that of the next monster, not of those on the way. Colours and sizes of things in a group are the same.
3. **After an endless loop in the middle of a game up to a second is lost,** also gold that the player saw. With `save` it can be given twice. For a game with real value that belongs into C#.
4. **A script that is changed while `await` waits** forgets what it waited for. None of the 29 functions waits, so it matters only for functions that a team adds.
5. **One finger,** the sizes of texts are guesses until somebody sees them in Unity, and the crowd of monsters looks at each pair: 200 are the most that keep apart.
6. **HTTP can be read** by who listens in the network. He cannot change or send anything.
7. **`tools/live` does not serve a WebGL build.** The page is the way there.

### How it was tested

`test/ScriptGames/run.sh`, twenty seconds, also a part of `test/check.sh guests`: 88 to 90 checks on the stand-in, 33 of `tools/live` with a real server and a game in another process, 28 of the page in Chromium with a game that only answers. A wrong code, no code, a message sent twice, a command from another address, and a stranger's server under the address of the PC all get nothing. Ten faults planted by hand, such as a sum that nobody compares or a world that is not put back, were noticed; one of them, the script from before after two stops, only after its test was written anew. `unity/check.sh` is green with it. `unity/Trial/check.sh` was not run: only its C# was compiled.

## Two more games, the same evening

`weather.lua` is three in a row: 278 lines, 13 of them pictures. `quiz.js` asks questions against the clock: 202 lines. **The 29 functions were enough again.** The quiz shows what a script does and a list of texts cannot: three of its questions are functions that draw, so a new kind of question comes from a server without a new app.

`run.sh cost`, on .NET with a load of 8, three runs. The arena stands beside them from the same runs. A pull or an answer comes each second.

| | Arena, wave 10 | Weather | Quiz |
|---|---:|---:|---:|
| Steps of `frame()`, mean | 16,000 | 3,600 to 4,800 | 2,700 |
| the most in one frame | 61,000 to 73,000 | 85,000 to 114,000 | 100,000 to 108,000 |
| The script in a frame, in the middle | 0.07 to 0.09 ms | 0.02 ms | 0.01 ms |
| 99 of 100 frames below | 0.3 ms | 0.4 ms | 0.1 ms |

- **The mean is a quarter of the arena's, and the busiest frame is half as much again.** It is the frame in which a row goes, or in which a new question comes. The first version took up to 410,000 steps in one frame. Now one column falls in a frame, the hand looks at one place in a frame, and rows are looked for only where one begins. No phone has measured them.
- **How hard it is:** a program that pulls any row won the first level in 33 to 39 of 40 games, and one that asks for 30 pieces in 15 of 40. One that looks for the wanted kind won that one in 28 of 40.
- **It found a fault of the script by playing:** with six kinds a board without a move was mixed anew in each frame.
- **Tried in the Unity build of the demo page,** in Chromium on Linux with fingers of the browser, by the text field of the page. No real phone yet.

What the stage could do better, and neither game waits for it:

1. **What the finger pulls goes behind its neighbour** when that one was made later. The garden has the same. The script cannot help it, for nobody tells it that a pull began.
2. **`count` with 0 seconds shows the number of before.** The games take 0.1.
