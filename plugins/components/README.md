# WASI 0.2 and 0.3 as plugins

Each of the two is a component that stands between a program and the class `Services` of the game. The program gets the interfaces of `wasi:cli`, `wasi:clocks`, `wasi:random` and `wasi:filesystem`, and with 0.2 `wasi:io`. A game can download them with the first program that needs them. There are no links between files. [docs/components.md](../../docs/components.md) shows the C#.

`wasi2http.wasm` is `wasi2.wasm` with `wasi:http`, because a body there is a stream of the same `wasi:io`. `http3.wasm` stands beside `wasi3.wasm` and is for `wasi:http` 0.3. Both need the class `WasiHttp` of the package, and get `HTTP-request-denied` from an app without it.

`sockets3.wasm` stands beside `wasi3.wasm` and is for `wasi:sockets` 0.3: [what a program does with it](../../docs/sockets.md). It needs the class `Sockets`, which an app has with the tick of that name. In an app without it each socket is `not-supported`, and each name `access-denied`.

All five lie in [made](made), with the converter. `./build.sh wasi2 wasi2.wasm` makes the first one; `wasi3`, `wasi2http`, `http3` and `sockets3` are the other names. You need clang with lld and [wasm-tools](https://github.com/bytecodealliance/wasm-tools) 1.264. The script fetches the official interfaces from [WebAssembly/WASI](https://github.com/WebAssembly/WASI) at versions 0.2.12 and 0.3.3.

| File | |
|---|---|
| `services.wit` | the functions of the app as interfaces, and a world for each plugin |
| `app.h` | memory, errors, open files |
| `files.h` | the exports that 0.2 and 0.3 share |
| `wasi2.c` | streams and pollables of 0.2 |
| `wasi3.c` | streams, futures and timers of 0.3 |
| `threads.h` | calls that wait and threads, for 0.3 |
| `http.h` | headers and the parts of a request, for both versions |
| `http2.c`, `http3.c` | `wasi:http` 0.2 and 0.3 |
| `sockets3.c` | `wasi:sockets` 0.3 |
| `room.h` | memory that lives longer than a call, for the three above |
| [`join/`](join/README.md) | makes one ordinary module of a program and these plugins, on the device |
| `host/` | files of C# to copy into a game: the network with its rules, settings, values, lines for the log |

## How it differs from an operating system

- What a program can reach is on [the page of the plugin for preview 1](../wasi/README.md#what-a-program-can-reach). There are no links: `symlink-at` and `link-at` answer `unsupported`.
- Streams of 0.2 are always ready, because nothing in `Services` waits. A pollable of a clock sleeps through `Services.Sleep`.
- Each stream of 0.3 has a thread of the Component Model in the plugin, with a stack and a buffer in one page of 64 KB. The page is used again when the stream ends.
- A program's write to a stream of 0.3 ends when `Services` has the bytes, so the message of a panic arrives.
- Input is read when the program asks for it, up to 62 KB at a time.
- `get-insecure-seed` gives one value for the life of the program.
- A program may have 1,024 files, streams, timers and errors of 0.2 open together. One more stops it.

A program opens a file for WASI in some 5,000 steps of fuel, as with preview 1.

For `wasi:http`:

- A program that never finishes the body of a request and waits for the answer gets `connection-write-timeout`.
- Names of headers that belong to the connection, such as `host` and `transfer-encoding`, are `forbidden`. All headers together have at most 64 KB; more is `size-exceeded` in 0.3 and stops the program in 0.2, which has no word for it.
- A name keeps the letters of its first time: `Foo` behind `foo` becomes `foo`.
- `between-bytes-timeout` counts while the program waits for the body. The two others count together, until the head is there.
- The functions for servers of 0.2 are there and stop the program.

For `wasi:sockets`:

- **0.2 is not there.** The functions of the app are enough for it: each start and finish is one call, and a pollable asks `ready`. `wasi2.c` would have to learn that its streams can be not ready, and its `poll` to look at several sockets in each frame. Some 300 lines, and a third plugin of 0.2 beside `wasi2.wasm` and `wasi2http.wasm`, for all three share one `wasi:io`.
- A program that stops to read, or lets go of a socket that listens, is heard within a tenth of a second. Until then the system keeps it open. Whoever binds or connects in the same program finds it closed at once.
- What the program sets is what it reads back, within bounds: a second to nine hours for the times of keep-alive, 127 for their count, 1 GB for a buffer. Unity's .NET does not know these times, nor the hops of version 6, and then the system keeps its own.
- `flow-info` of an address of version 6 gets lost, for .NET has no place for it.
- `disconnect` of UDP opens another socket at the same port. Packets that came and nobody read are gone.
- Two sockets of one program cannot have the same place, also when none listens, as the standard says. With a socket of another app .NET lets them, until one listens.

## Tests

`test/ComponentPrograms/run.sh` runs 120 programs, whole and in small steps. 100 pass: 61 of the 72 official tests of preview 1 behind the official adapter, 27 of the 36 official tests of 0.3 that it takes, all 12 for sockets among them, 6 of those that failed once more without their lines about links, and three Rust programs for both versions. [known.txt](../../test/ComponentPrograms/known.txt) has a reason for each of the other 20: 16 want links, and 4 stop in the adapter, in wasmtime 52 too. One official test of 0.3 runs nowhere, and the run ends with its name: `http-service`, which is a server. The other three for HTTP are in `test/WasiHttp/run.sh`.

`test/Sockets/run.sh` tries the functions of the app one by one, with any numbers, and a Rust program that connects, listens and sends packets, as a component and as one module. Where the machine has no IPv6 a small library puts version 4 in its place, below .NET.
