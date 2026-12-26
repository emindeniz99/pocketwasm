# One app that tries the engine on a phone

[unity/Trial](../../unity/Trial) is that app, and [unity/MAC.md](../../unity/MAC.md) says how to build, start and read it. **No phone has run it yet.** This note has what it did on Linux on 2026-12-26, with the engine at `6a613864b`: Unity 6000.0's il2cpp for x64, `-O3`, stripping level High, a stack of 1 MB, and a stand-in for Unity's engine.

**All 20 parts are right**, after seven starts that the app needs because it ends itself.

| Part | On Linux |
|---|---|
| The official tests of WebAssembly 3.0 and three proposals: interpreted, in slices, as C# | 64,450 pass each time, 1,315 modules ran as C# |
| WASI 0.1; components; programs for 0.2 and 0.3 | 1,120 checks; 1,876 official tests and 50 of ours; 84 programs, and 20 fail for a known reason |
| Rules of HTTP; settings, values, log; saved states, loader, QuickJS, Lua | 31,038, 2,005 and 1,004 checks |
| Files while the app is killed, three times | the file was whole each time and had the number of the last save |
| QuickJS with a library, first start and a second one from its file | 33 ms and 16 ms, each in a new process |
| Five events, played to their end | right coins and things, 23 windows |
| `UnityHttp.cs` with a server in the app | the Rust program says all 18 lines, with WASI 0.2 and 0.3 |
| Calls that go into C# and back until the app dies | between 1,512 and 1,663 with 1 MB; `Limits.Nesting` allows 250 |
| Compiled functions until the app dies | at 4.7 million counted bytes with 1 MB; `Limits.NativeStack` allows 0.5 million |

The times are of a busy machine and only say that the measurement works.

## Decisions

- **The tests are those of `test/`.** `make.sh` puts a namespace around each program and changes nothing else. A copy would grow old.
- **The app goes on after its own death.** It writes down which part begins. When it starts and finds one without an end, it calls that part wrong and goes on, or right when the part was to end the app.
- **The server for HTTP is in the app.** A server on the Mac would bring a dialog of the firewall, and on an iPad one for the network at home. What a real network adds, such as delays, is not tested.
- **The hand that touches the events uses reflection**, because `DemoGame.cs` keeps its window to itself. So the buttons of OnGUI are drawn and not pressed.

## What it found before a phone

- `UnityHttp.cs` left a program without an answer when Unity refuses a header, and made `DestinationUnavailable` of a redirect.
- IL2CPP passes the size that a thread asks for to the system on iOS only (`il2cpp-config.h`). On Android a thread has what the system gives.
- A new test of files sets a limit for its own process, and Linux ended the app for it. The report named the part. On a phone that test says NOT TRIED.

Five planted faults were noticed: a redirect as an error, an answer without a limit, a refused header, a price that is not paid, and a save that is wrong for 20 ms.

## Not there

A real full disk, WebGL, the look of anything, and touches. The stand-in is what we think Unity does, so the part `network` says little until a phone runs it.
