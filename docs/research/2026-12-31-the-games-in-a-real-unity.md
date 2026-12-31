# The games made of scripts in a real Unity, in the browser

2026-12-31, `feat/game-made-of-scripts` at 094f5655 and the four repairs below. Unity 6000.6.7f1, a release build for WebGL as [MAC.md](../../unity/MAC.md#the-games-made-of-scripts) says. Chrome 159 on a MacBook Pro with an M2 Pro and a screen of 120 frames a second; an iPad Pro 11" with an M5 and iPadOS 27.2.1.

**All three games play, in Chrome at 120 frames a second and on the iPad at 60.** A script takes 0.2 to 0.5 ms of a frame in PocketWasm, with some 30 monsters on the screen. A change shows after 0.4 s, and after an endless loop the game plays on. The page is ready one second after it was opened, from a server on the same computer. **`Build` has 6.5 MB,** 1.1 more than an empty game.

![The arena in Chrome](2026-12-31-the-games-in-a-real-unity/arena.jpg)

More pictures: [the board](2026-12-31-the-games-in-a-real-unity/board.jpg), [the towers](2026-12-31-the-games-in-a-real-unity/towers.jpg), [the arena in Safari on the iPad](2026-12-31-the-games-in-a-real-unity/arena-ipad.jpg).

## The project and the editor

No red and no yellow line, in 6000.6 and in 2022.3, after the repairs. In 6000.6 the three games begin and draw what they should: no pink, no text cut off. That was an editor without a window, so nobody pulled the mouse there.

**Repaired, a commit for each:**

| What | Commit |
|---|---|
| Unity 6000.6 gave 19 yellow lines for the package and one for the sample: it warns of each `DEVELOPMENT_BUILD` | 10d580e1 |
| An editor that crashed or stopped in the first opening left a new project with *Full* and not *Tiny*, without a word | bdb7de04 |
| On an iPad the lower edge of the page was cut off, with the message, the box for the engine and the line in the corner | f3680527 |
| `MAC.md` copied the template without `script.js`, which `tools/page` asks for | 0e9c92cf |

## In the browser, point by point

| | Chrome | Safari's engine, iPad |
|---|---|---|
| 1. The build | no error. Three yellow lines, all about files of Unity | the same build |
| 2. Three tabs, the arena; writing in the text | works, and the hero stands still while an arrow key moves in the text | three tabs; keys were not tried |
| 3. A changed number | after 0.38 s, the gold stays | works, the gold stays |
| 4. An endless loop, all three games | red words, the game plays on. *Change back*: green | the same |
| 5. The time of a script | below | below |
| 6. The loop with the browser's engine, 150 new starts, 150 changes | right, nothing about room for an engine | right, 150 new starts |
| 7. The line in the corner | **120**, and 60 and 30 when chosen | **60**, and 30 when chosen |
| 9. Sound | only after the first click | not tried: it needs a finger |

**Safari shows 60 on a screen of 120.** That is Safari's own choice: `requestAnimationFrame` came 60 times a second as well.

**Milliseconds of the script in a frame,** the median of 30 looks in 15 seconds, and the most. The arena has 36 monsters that nobody shoots, the towers eight towers and up to 30 beetles.

| | PocketWasm | the browser's engine |
|---|---:|---:|
| Chrome: arena | 0.21, most 0.43 | 0.17, most 0.22 |
| Chrome: towers | 0.21, most 0.32 | 0.13, most 0.27 |
| Chrome: board | 0.01 | 0.01 |
| iPad: arena | 0.39, most 0.81 | 0.25, most 0.41 |
| iPad: towers | 0.47, most 0.59 | 0.36, most 0.46 |
| iPad: board | under 0.01 | under 0.01 |

So the box makes little difference here: most of this time is not work of the script itself. A frame has 8.3 ms at 120.

**How long the game stands still,** the longest frame in ms:

| | PocketWasm | the browser's engine |
|---|---:|---:|
| Chrome: an endless loop | 30 to 47 | 14 |
| iPad: an endless loop | 35 to 55, **the first one 300** | 24 to 37 |
| *From the front*: Chrome / iPad | 15 to 20 / 14 to 17 | not measured one by one |

The first loop on a page is slow in Safari because its compiler has not reached the main loop yet. Apple's web view on the Mac has the same, 359 and then 34 to 57.

## A page over plain http is slow in Safari

The first numbers from the iPad were 330 to 378 ms for each loop and 145 for each new start, and they were wrong for a page on the internet. **Safari turns its compiler off for a plain `http` address in the network** ([seen on 2026-12-26](2026-12-26-webgl-and-a-verifier.md#speed)). All numbers above are from the same page at an address that counts as safe, in Apple's web view in an app. The pictures and the line in the corner are from Safari itself. So: **put the page behind https, and never judge it from `python3 -m http.server` on a phone.**

## The page online, the same evening

<https://emindeniz99.github.io/pocketwasm/>, published from af8af2b7, looked at over `https` in Chrome 159 on the Mac and on the iPad. **All of it loads: the page, the plugin, the games and the event panel.** Each row is a first visit with an empty store; the network was the one at home.

| | Chrome on the Mac | The iPad |
|---|---:|---:|
| The page says *Ready* | 0.9 to 1.2 s | 0.5 and 1.9 s |
| The first game moves | 4.0 and 4.9 s | 3.8 s |
| The event panel says *Ready* | about 8 s | 3.6 s |
| Frames in a second, all three games | 120 | 60 |
| Scripts in a frame, arena, board, towers | 0.33, 0.01, 0.16 ms | 0.27, below 0.01, 0.37 ms |
| *Write an endless loop*, longest frame, first | 40 ms | **305 ms in one visit, 49 in another** |
| The five after it | 38 to 50 ms | 32 to 53 ms |
| *From the front* | 14 to 19 ms | 15 to 17 ms |
| The page: *Run* of the first example, first and second time | 77, 20 ms | 72, 39 ms |
| The page: *An endless loop*, 20 million steps | 101, 70 ms | 83, 79 ms |

- The games weigh 6.48 MB over the network.
- The slow first loop came about two seconds after the first game had begun, the fast one later. That fits the reason above: Safari's compiler had not reached the main loop yet.
- *A mistake* says the same in both: `script.js:8:15: TypeError: cannot read property 'price' of undefined`, and where it was called. *Too much memory* ends after 48 MB, and `forever` of the small plugin runs out of steps.
- The line in the corner covers nothing in any of the games, and nothing is wider than the iPad's screen.

**Wrong on the iPad: in dark mode the fields of the event panel are white, with white text** ([picture](2026-12-31-the-games-in-a-real-unity/panel-in-safari.jpg)). Nobody can read what is in them. `tools/scripts/panel/page/index.html` gives them `background: Field`, and Safari says `rgb(255, 255, 255)` for `Field` in dark mode too, but white for the text that they inherit. With `background: light-dark(#fff, #22262b)` in place of `Field` they are `rgb(34, 38, 43)` under white on the same iPad. That was tried with a style added to the page from outside; the file is not changed.

The times and numbers of the iPad are from Apple's web view in an app, which can report them; the pictures are from Safari itself, where nothing was pressed. The time of *Run* goes until the page marks the end. Not looked at: light mode, a phone's size, a finger, *Share*, and the panel beyond *Start*.

## The size

| Bytes, as they go over the network | The games | An empty game, same settings |
|---|---:|---:|
| `.wasm` | 4,822,422 | 4,275,799 |
| `.data` | 1,554,690 | 1,022,824 |
| `.framework.js` and `.loader.js` | 125,281 | 122,332 |
| `Build` | **6,502,393** | 5,420,955 |

The empty one has the package and its ticks too, and no scene that uses it. Gzip with *Decompression Fallback*; Brotli was not tried.

## Seen and left

- **On the garden board the line in the corner lies over the button *New seed*.** Both can be read, but not well. A place at the upper edge would be free in all three games. Repaired the same evening in 43f2d28a: [it covers nothing now](2026-12-31-the-games-in-a-real-unity/board-now.jpg), in any of the three.
- The browser asks for `favicon.ico`, which is not there. It does no harm.

## What was not run

- Safari with its own window on the Mac: its screen was locked. Apple's web view stood in for it. Firefox.
- Point 8, `tools/page`.
- A finger or a mouse in the games, but for the click for the sound and what the command `touch` does. Nobody has judged whether it is fun, or whether a sound is too loud.
- The parts 2, 4 and 5 of the list: the editor with `tools/live`, phones, a release.

[self.js](2026-12-31-the-games-in-a-real-unity/self.js) is what the page ran on the iPad by itself.
