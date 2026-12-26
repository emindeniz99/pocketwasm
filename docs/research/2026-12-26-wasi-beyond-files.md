# WASI beyond files: a network, settings, values, a log

A program for WASI 0.2 or 0.3 can want more than files. This is what a game can give it since 2026-12-26, how it was tested, and why there are no sockets. [docs/components.md](../components.md) shows how to use it.

## What there is

| Interface | Version | How | What says no |
|---|---|---|---|
| `wasi:http`, to ask | 0.2.12 and 0.3.3 | plugins in C over `WasiHttp.cs` | the list of servers, sizes, time, how many |
| `wasi:config` | 0.2.0-rc.1, `f5bf419b` | `WasiConfig.cs` | it is only for reading |
| `wasi:keyvalue` | 0.2.0-draft2, `aa972c86` | `WasiKeyValue.cs` | keys, bytes, a store that is only for reading |
| `wasi:logging` | 0.1.0-draft, `d31c41d0` | `WasiLogging.cs` | lines in a minute, letters in a line, the level |

The last three are drafts. They have no plugin, because a function of C# is all that they need. When a draft changes, the game needs a new file; a plugin would only have hidden the same change.

What each adds to a game that runs components, zipped, ARM64, `-Os` (`ONLY=Wasi bench/glue.sh`):

| Stripping level | High | Minimal |
|---|---:|---:|
| `WasiHttp.cs` | 16 KB | 16 KB |
| `WasiKeyValue.cs` | 14 KB | 11 KB |
| `WasiLogging.cs` | 3 KB | 2 KB |
| `WasiConfig.cs` | 2 KB | 2 KB |

The plugins are downloads: `wasi2http.wasm` has 82 KB (23 KB with gzip) where `wasi2.wasm` has 41 (11), and `http3.wasm` 37 KB (11).

## Decisions

- **HTTP for 0.2 is a second build of `wasi2`.** The body of an answer is an `input-stream` of `wasi:io`, and a program takes only the one that its `wasi:io` made. So both have to come from one component. For 0.3 streams belong to the Component Model, and `http3.wasm` stands alone.
- **Whole bodies.** UnityWebRequest wants the body before it sends. The answer could come in pieces, and then the limit for its size would strike in the middle of the program's work. A program notices nothing of it but the time of the first byte.
- **The checks are in C#, and the plugin does some of them too.** The plugin does those that the standard asks for, such as the letters of a header. C# does all that matters for safety again, because the plugin is a download.
- **The list has whole names and no patterns.** The name in the request has to be equal to one of the list, so tricks with a user name, a dot at the end or another way to write an address have nothing to work on. Sixty checks are such addresses and headers.
- **Requests that wait are counted, not those that the program holds.** The first version counted all, and JavaScript ran into the limit at its fifth request: it lets go of things when its garbage collector runs. Now a body leaves C# when it was read, and all bodies together have a limit.
- **Values are saved by the game.** The program sets values in memory; a write to the disk for each would let a script stop the game. `Save` gives a text for wherever the game keeps the rest.

## How it was tested

| | |
|---|---|
| Official tests of `wasi:http` 0.3, `wasi-testsuite` at `3db7f5d1` | the three that need no server pass: fields, request, response. The fourth is a server |
| A Rust program with the crate `wstd` 0.7.0, one source for 0.2 and 0.3 | the same 15 lines from both: questions, bodies, errors, a redirect, two at once, times that end |
| JavaScript with `fetch`, ComponentizeJS 0.25.1 | works. The file has 11 MB |
| wasmtime 52.0.1 with the same Rust program and server | the same words, except where a rule of the game says no, and for bodies that it sends in parts, which the small server of the test does not read |
| The rules, called by a module that says anything | 31,038 checks |
| Damaged programs and plugins | 600 on each platform: each ends in a `WasmTrap` or goes on, and none asked another server |
| `config`, `keyvalue`, `logging` | two Rust programs, 2,005 checks. The expected text was checked by hand against the drafts: wasmtime 52 has an older one of `keyvalue` |
| Planted faults | 23 in the C# and the C, all noticed |

All of it runs on .NET, Mono and IL2CPP for x64, also with the core that knows the calls of a trap (`5d00c35fa`). The real server and JavaScript ran on .NET only. On IL2CPP the longest frame of a program that asked a dozen times was 3 ms, with 200,000 steps in each.

`reqwest`, the best known crate, has no support for WASI at this time (0.13.5).

## What the tests found

- Unity's library cannot index a `ReadOnlySpan` in C# 9 as .NET does. Mono said so, .NET and IL2CPP did not.
- An answer that comes between a program's question "is it there?" and its wait would have been missed. A planted fault shows that the test sees it.
- A limit for requests in a minute that no test reached, and a check that another one made useless.

## Sockets

**Not built. A game has better ways, and it is not small.**

- **What it is:** two resources with some 35 functions in 0.3 (`wasi:sockets/types`: TCP, UDP, addresses, times, sizes of buffers) and one to look up names. In 0.2 the same with a start and a finish for each step, and streams that are not ready at any time, so `wasi2.c` would have to learn to wait for them.
- **What the game would give:** sockets of .NET that do not block, looked at in each frame. In a browser there are none. IL2CPP would bring `System.Net.Sockets` into the game; how large that is was not measured.
- **Safety is harder than for HTTP.** A program names an address and not a server. A list of names has to hold for the addresses that a lookup gave, also a minute later, and the network at home (a router, a printer) must stay out of reach.
- **Encryption would be the program's work**, or that of `wasi:tls`, a draft in phase 1.
- **Who would want it:** a client for a protocol of its own. For a game with several players, a function such as `send(bytes)` and `received()` over the connection that the game has is ten lines, and the game decides who hears it.

Programs that only name sockets, such as Python from componentize-py, start with `MissingFunctionsTrap`.

A first step, if somebody needs it: TCP to connect only, 0.3 only, to the servers of a list, over a function of the game as with HTTP.

## Not done

- `UnityHttp.cs` has not run in an editor or on a phone. [unity/Trial](../../unity/MAC.md) tries it there; with a stand-in for `UnityWebRequest` on Linux it gives the Rust program all 18 lines. Two faults were found by reading Unity's documentation: a header that Unity refuses left the program without an answer, and a redirect came as `DestinationUnavailable`, because Unity ends it "with a system error".
- The role of a server, `wasi:http/handler`. A game could use it to ask a plugin with a request; functions with types of its own do that better.
- Bodies in parts, trailers, `between-bytes-timeout`.
- `wasi:keyvalue/watcher`, with which a program hears of changes.
