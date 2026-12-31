# A new project in the real editor

2026-12-28, the package of 474793f99, by somebody who does only what the pages say. Unity 6000.3.27f2 with the template *Universal 3D*, and 2022.3.62f3 with *3D*, both as Unity Hub makes them, on a Mac.

**It works, from the first step to an app on a phone.** The package comes in without a red or yellow line, in both editors. The first plugin, a script in JavaScript, Lua and Python, and all five samples did what the pages say. One yellow line and five places in the pages were wrong or missing; the pages are repaired.

| | 6000.3, editor | 2022.3, editor | an app on a Moto |
|---|---|---|---|
| the package comes in | no red, no yellow | no red, no yellow | |
| the first plugin, in C and in Rust | the lines of the page | the lines of the page | C: the same |
| a text for the plugin, and a class for it | `Ayşe: 0` | | |
| a script in JavaScript | the three lines of the page | the same | the same |
| in Lua | the same | the same | the same |
| in Python | the same | | the same |
| the mistakes that the page names: a wrong name, a script without an end | the texts of the page | | |
| Orbit | an orange cube flies | starts without an error | an orange cube |
| Offer | three lines | three lines | not looked at |
| Event | a window, a clock, and after a touch the question to buy | the window | the window and the clock |
| JavaScript, Play twice | [one yellow line](#what-is-left-for-the-c); with the tick *Saved starts* the second Play goes on from the device | the yellow line | runs |
| its Phone.cs, out of a script | language, battery, network | | [tried before](2026-12-28-the-last-run-on-two-devices.md#the-functions-of-the-phone) |
| Wasi | one line | one line | one line |

The app has the ticks of a new project and *One class for all guests*. All of it is in one scene.

## Where the pages and the editor did not agree

All repaired in the pages:

| Where | What |
|---|---|
| `first-script.md`, step 1 | who skips the tick gets `The type or namespace name 'Guest' could not be found`, and no page said what that means. Now the step and the table of errors do |
| `first-script.md`, step 2 | QuickJS adds 308 KB and not 276. The number was that of the engine before |
| `first-script.md`, `first-plugin.md` | *Write Files For Guests* asks for a folder first |
| `first-plugin.md`, on a Mac | Apple's `clang` says `unable to execute command`. The page said to take another one, and not how the wrong one looks |
| `README.md`, the samples | "WASI" had no explanation. The yellow line of the sample JavaScript was not named |

The menus are where the pages say, in both versions: the Package Manager below *Window* in 2022.3 and below *Window > Package Management* in 6000.3.

## What is left for the C#

None of these stops anybody:

1. **The sample *JavaScript* gives a yellow line in a new project:** `saved starts are not in this game, so it begins from the front each time`. It always adds the component for saved starts, and a new project does not have that part. To see it: the tick *One class for all guests*, the sample, Play. The summary in the sample still says that the second Play goes on from the device.
2. **The menu *Component > Scripts > PocketWasm > Unity Http*** offers a class that nobody should put on an object. `[AddComponentMenu("")]` on it takes it out of the menu.

## Lua, made without exceptions

The nine games on the Moto, the app of this morning (33bdc450c) and this one by turns, three starts each, the median. `~`: the starts overlap.

| | before | now | |
|---|---:|---:|---:|
| a game in Lua, ms | 104.3 | 106.4 | 1.02 |
| a call into C#, µs | 20.1 | 20.7 | 1.03 |
| the module is read and checked, ms | 11.1 | 8.7 | 0.78 |
| it starts, ms | 6.1 | 5.5 | 0.90 ~ |
| **with *Fast Lua*:** a game, ms | 19.3 | 19.4 | 1.01 ~ |
| a call into C#, µs | 5.23 | 5.35 | 1.02 |

So Lua is ready 3 ms sooner, and its games take 1 to 3 % longer. QuickJS and Python are as before, within 1 % in the games.

## What no hand did

The editor ran without a window. [Hand.cs](2026-12-28-a-new-project-in-the-real-editor/Hand.cs) called the same functions that the menus and buttons call, and read the Console. [page.py](2026-12-28-a-new-project-in-the-real-editor/page.py) copied the code out of the pages. So nobody:

- pulled a file onto a field, or put a component on an object with the mouse;
- looked at the page *Project Settings > WebAssembly*. Its tick and *Apply* were called, not clicked;
- pressed *Import* in the Package Manager, whose function was called;
- chose a folder in *Write Files For Guests*: without a window Unity closes that question, so no file was written;
- installed clang with `brew`. The one here was there before, and so was Rust;
- turned the phone, or touched the event on it.

Python was built on this Mac with the tools of the tests; the page says Linux, and that was not tried here.
