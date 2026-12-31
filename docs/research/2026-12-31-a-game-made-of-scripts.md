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
- **No emoji.** Unity's text in WebGL has the letters of its own font only, for a page has no fonts of the system. It shows nothing for an emoji.
- **Sounds are four numbers:** from which pitch to which, how long, and what kind.
- **Sprites and not Unity UI.** A project from the command line lacks the package Unity UI, and a canvas is built anew when one part of it moves. `SpriteRenderer`, `TextMesh` and a camera are in each project.

Not there, on purpose: physics, a camera that follows, a list that scrolls, pictures from a server, several fingers.

## 2. What happens when a script changes

**The state stays, and the picture is made anew.**

1. The script keeps what it wants to keep in the global table `state`: numbers, texts, lists, tables.
2. The new script gets an engine of its own. The old one waits beside it.
3. The host gives it the old `state`. Things that are in a group stay where they are: they are the actors. All others go, and `build()` makes them anew. So a new colour of a window shows at once, and no enemy jumps.
4. `build()` and one `frame(0)` run. When both went well, the new script has the game.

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
