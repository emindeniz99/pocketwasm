# Attacks on what stands around the core

The other half of [test/Attack](../Attack): the loader, saved states, the glue of scripts, events and the tools that make them, the package for Unity, and pausing when the core has it. Written by somebody who did not write the code.

`./run.sh [SEED] [COUNT]` builds and runs all parts. `CORE=FOLDER` attacks another checkout, `PARTS="loader"` runs some of them. `known.txt` names each fault that stands, with file, line, cause and how bad it is for a game. Repair one and its test says so: take the line out then.

| Part | What it does |
|---|---|
| `loader` | Files cut at each byte, with each bit turned, exchanged, locked; a full disk, no rights, names; two threads that keep at once; a chain of three downloads that each end between any two steps; what `strace` sees reach the disk |
| `states` | 100,000 damaged states beside a neighbour that must not change; states that are cut off, of another module, made while the module runs, with a reference to an object of C#; restoring again and again, also without fuel. Where the core has `SavedStart`: its files damaged with a wrong and with a right sum, locked, without a folder, two starts at once |
| `scripts` | The classes of `tools/scripts/csharp`: modules that no compiler makes; halves of characters, zeros, lists in themselves, depth, numbers at the edges; answers that come twice, too early, for another script or for one that broke; timers and time; functions of the game that throw, call back in, or call a module that breaks; script and game that call each other without end on a thread of 512 KB |
| `quick` | `samples/two-engines/QuickJs.cs`, which games copy: 19 scripts that end badly, each followed by one that has to run; values at the edges; prices that no shop has |
| `files` | The files of a program, for a core that has `plugins/wasi`: a game that ends between any two steps, a device without room, a changed index, limits for bytes, what a step makes the disk do, programs that no compiler makes |
| `unity` | The component on the stand-in of `unity/Check`: modules of a server that are kept, broken, locked or have no place; the object goes meanwhile; two components with one file; what a module prints; the saved player of the sample Event, cut between any two steps; a function of a frame that is paused while the game calls, waits or goes |
| `host` | `samples/scripts/host`, which games copy: rewards twice, limits, 300,000 addresses, what one call and one frame may cost, pictures that stay, the forms of the templates against the limits of the game |
| `drafts` | `tools/scripts/mcp`: what a person sees at a terminal and what is published then; settings, names, a draft that changes meanwhile, two approvals at once |
| `panel` | The page in Chromium: does it save what it checked and shows, does it stay alive, does code in its frame stay there |
| `examples` | The examples of the pages, compiled as they stand |

`[PARTS="files host"] ./cut.sh $(./build.sh) [SEED]` ends real programs at each single call that changes the disk, half a write included, and takes the room of the disk away from that call on. Two to four minutes. It prints each case that was wrong.

`./mono.sh` does the states, the scripts, QuickJS, the files and the host of events on Mono, as in Unity's editor.

You need what `test/check.sh` needs, strace, and Playwright with Chromium for `panel`. Linux only.
