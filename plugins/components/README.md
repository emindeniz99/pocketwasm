# WASI 0.2 and 0.3 as plugins

Each of the two is a component that stands between a program and the class `Services` of the game. The program gets the interfaces of `wasi:cli`, `wasi:clocks`, `wasi:random` and `wasi:filesystem`, and with 0.2 `wasi:io`. A game can download them with the first program that needs them. There are no sockets and no links between files. [docs/components.md](../../docs/components.md) shows the C#.

`wasi2http.wasm` is `wasi2.wasm` with `wasi:http`, because a body there is a stream of the same `wasi:io`. `http3.wasm` stands beside `wasi3.wasm` and is for `wasi:http` 0.3. Both need the class `WasiHttp` of the package, and get `HTTP-request-denied` from an app without it.

All four lie in [made](made), with the converter. `./build.sh wasi2 wasi2.wasm` makes the first one; `wasi3`, `wasi2http` and `http3` are the other names. You need clang with lld and [wasm-tools](https://github.com/bytecodealliance/wasm-tools) 1.264. The script fetches the official interfaces from [WebAssembly/WASI](https://github.com/WebAssembly/WASI) at versions 0.2.12 and 0.3.3.

| File | |
|---|---|
| `services.wit` | the functions of `Services` as an interface, and the two worlds |
| `app.h` | memory, errors, open files |
| `files.h` | the exports that 0.2 and 0.3 share |
| `wasi2.c` | streams and pollables of 0.2 |
| `wasi3.c` | streams, futures and timers of 0.3 |
| `threads.h` | calls that wait and threads, for 0.3 |
| `http.h` | headers and the parts of a request, for both versions |
| `http2.c`, `http3.c` | `wasi:http` 0.2 and 0.3 |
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

## Tests

`test/ComponentPrograms/run.sh` runs 106 programs, whole and in small steps. 86 pass: 61 of the 72 official tests of preview 1 behind the official adapter, 15 of the 24 official tests of 0.3 that need no network, 6 of those that failed once more without their lines about links, and two Rust programs for both versions. [known.txt](../../test/ComponentPrograms/known.txt) has a reason for each of the other 20: 16 want links, and 4 stop in the adapter, in wasmtime 52 too. 13 official tests of 0.3 run nowhere, and the run ends with their names: 12 for sockets, and `http-service`, which is a server. The other three for HTTP are in `test/WasiHttp/run.sh`.
