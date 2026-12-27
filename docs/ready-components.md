# Components that others published

Can everybody who makes a plugin give it to your game as a component? 35 published ones were downloaded and tried, from registries and from the shop of an editor, and nobody wrote them for this engine. **All 35 load and start,** as [an ordinary module](publish-component.md) and with [the loader](components.md). 18 of them have a function that the test can call, and 17 answer it as they should. The last one traps, and it does so in wasmtime too.

The other 17 only start here. Eleven are web servers, which wait for a request that a game never gets.

## These were called

| Component | Made with | The file, KB, zipped | [As a module](publish-component.md), KB, zipped | Start, ms | Start with the loader, ms | One call, ms | In the test it |
|---|---|---:|---:|---:|---:|---:|---|
| `microsoft/time-server-js` | JavaScript | 11,574, 3,716 | 11,416, 3,705 | 95 | 108 | 9.1 | gives the time |
| `microsoft/get-open-meteo-weather-js` | JavaScript | 11,596, 3,726 | 11,432, 3,713 | 92 | 108 | 14 | asks two servers for the weather |
| `microsoft/get-weather-js` | JavaScript | 11,618, 3,734 | 11,453, 3,721 | 95 | 108 | | asks for the weather, then **traps** while it frees the answer. wasmtime 52 traps in the same function |
| `microsoft/github-js` | JavaScript | 13,328, 4,156 | 13,170, 4,178 | 98 | 117 | 9.7 | says that it has no token |
| `microsoft/memory-js` | JavaScript | 12,135, 3,903 | 11,998, 3,908 | 101 | 113 | 9.6 | keeps facts about people |
| `microsoft/eval-py` | Python | 35,628, 13,116 | 14,890, 5,207 | 47 | 114 | 5.2 | computes `2**100 + len('abc')` |
| `microsoft/gomodule-go` | Go | 3,678, 1,133 | 1,231, 453 | 20 | 30 | 3.0 | asks a server for versions |
| `microsoft/fetch-rs` | Rust | 2,461, 638 | 1,533, 516 | 12 | 26 | 3.7 | makes Markdown of a page from a server |
| `microsoft/filesystem-rs` | Rust | 457, 136 | 319, 116 | 4.3 | 11 | 2.6 | writes a file |
| `microsoft/brave-search-rs` | Rust | 942, 245 | 568, 197 | 6.5 | 14 | 0.6 | says that it has no key |
| `microsoft/arxiv-rs` | Rust | 869, 201 | 484, 155 | 4.7 | 13 | 2.9 | asks a server for a paper |
| `yoshuawuyts/time` | JavaScript | 11,106, 3,580 | 10,957, 3,579 | 87 | 105 | 4.7 | gives the time |
| `yoshuawuyts/fetch` | Rust | 18,124, 5,210 | 2,632, 1,065 | 24 | 49 | 5.7 | makes Markdown of a page |
| `componentized/logging/to-stdout` | Rust, WASI 0.3 | 371, 93 | 209, 75 | 2.3 | 13 | 1.6 | writes a line |
| `wasmcp/kv-store` | Rust | 183, 61 | 145, 52 | 1.7 | 12 | | keeps texts and numbers in `WasiKeyValue.cs` |
| `html` of Zed | Rust | 310, 115 | 256, 104 | 3.6 | 12 | 0.5 | a plugin of the editor Zed: its first function |
| `toml` of Zed | Rust | 361, 134 | 292, 118 | 3.2 | 12 | 0.5 | the same |
| `dockerfile` of Zed | Rust | 439, 158 | 352, 138 | 4.5 | 17 | 0.5 | the same |

The first eleven are tools for chat programs from [Wassette](https://github.com/microsoft/wassette). The names are places on `ghcr.io`, and the plugins of [Zed](https://zed.dev) come from its shop. Answers of servers were made up by the test.

## What the game needs for them

- **Values:** all 18 have functions with texts, lists or records. `ConvertedComponent.cs` reads any of them, for 20 KB in the app. For 17 a [class with `[Guest]`](guests.md#call-what-a-plugin-offers) can take its place when you know the functions while you build the game: publish them with `-known`. `kv-store` needs the file, because it gives the game objects of its own.
- **HTTP:** ten ask the game for it, also some that never use it. That is `WasiHttp.cs`, with a list of servers that you allow.
- **Tasks:** `ConvertedComponent.cs` needs `ComponentTasks.cs` beside it. Without that class only the one for WASI 0.3 does.
- **Your own functions:** a plugin made for another program asks for what that program gives. The three of Zed want functions of the editor, so a game would have to add those.

`publish.mjs` says all this for the component that you give it.

## These only start

| Component | The file, KB, zipped | As a module, KB, zipped | Start, ms | With the loader, ms | Why nothing calls it here |
|---|---:|---:|---:|---:|---|
| `componentized/filesystem/chroot` | 3,113, 634 | 323, 92 | 4.0 | 20 | another component calls it for files |
| `componentized/static-config/factory` | 39,791, 8,444 | 3,725, 1,098 | 35 | 64 | makes components |
| `componentized/valkey/client` | 30,877, 5,962 | 3,602, 963 | 35 | 83 | needs sockets of WASI 0.3 |
| `wasmcp/tools-middleware` | 232, 71 | 196, 62 | 2.4 | 9.3 | a part of a server for tools |
| `wasmcp/method-not-found` | 163, 52 | 132, 45 | 1.7 | 8.8 | the same |
| `wasmcp/stdio-transport` | 462, 149 | 383, 134 | 3.8 | 9.9 | the same |
| `wasmcp/http-transport` | 496, 160 | 415, 144 | 5.5 | 14 | a web server |
| `wasmcloud/components/http-hello-world-rust` | 1,732, 440 | 106, 37 | 1.4 | 13 | a web server |
| `wasmcloud/components/http-hello-world-python` | 36,147, 13,138 | 14,952, 5,231 | 47 | 114 | a web server |
| `wasmcloud/components/http-hello-world-typescript` | 11,240, 3,597 | 14,052, 3,868 | 113 | 113 | a web server |
| `wasmcloud/components/http-jsonify-rust` | 163, 67 | 161, 62 | 1.9 | 9.1 | a web server |
| `wasmcloud/components/http-keyvalue-counter-rust` | 1,740, 443 | 96, 37 | 1.4 | 8.7 | a web server |
| `wasmcloud/components/dog-fetcher-rust` | 216, 87 | 213, 81 | 2.2 | 10 | a web server |
| `wasmcloud/components/http-blobstore-rust` | 108, 40 | 94, 36 | 1.3 | 6.2 | a web server |
| `wasmcloud/components/http-password-checker-rust` | 444, 157 | 355, 136 | 3.5 | 15 | a web server |
| `bytecodealliance/sample-wasi-http-rust` | 245, 88 | 242, 81 | 2.4 | 10 | a web server |
| `bytecodealliance/sample-wasi-http-js` | 17,595, 4,946 | 21,943, 5,389 | 182 | 173 | a web server |

A server exports `wasi:http/incoming-handler`, and this project has nothing that calls one.

## What the tools make today

The same small shop, made with eight tools: it takes a list of texts, asks the game for each price and gives records back. All give the right answer both ways.

| Language | Tool | The file, KB, zipped | As a module, KB, zipped | Start, ms | With the loader, ms | One call, ms |
|---|---|---:|---:|---:|---:|---:|
| JavaScript | componentize-js 0.25 with jco 1.44 | 11,362, 3,800 | 11,231, 3,803 | 91 | 106 | 11 |
| JavaScript | componentize-qjs 0.7, with QuickJS and WASI 0.3 | 1,499, 568 | 1,425, 548 | 17 | 29 | 2.9 |
| Python | componentize-py 0.26 | 17,276, 5,847 | 15,239, 5,459 | 63 | 99 | 3.4 |
| C# | componentize-dotnet 0.8, a preview | 2,274, 731 | 793, 292 | 8.6 | 16 | 2.5 |
| Rust | wit-bindgen 0.58 for `wasm32-wasip2` | 50, 19 | 54, 23 | 1.5 | 6.8 | 0.2 |
| Rust | cargo-component 0.21 | 53, 22 | 56, 24 | 1.3 | 8.0 | 0.2 |
| C | wit-bindgen for C, with wasi-sdk | 54, 22 | 12, 5 | 0.5 | 5.9 | 0.2 |
| Go | TinyGo | 46, 17 | 50, 19 | 3.7 | 8.1 | 0.1 |

**For a phone take Rust, C or Go.** JavaScript with the usual tool brings an engine of 3.7 MB zipped. [QuickJS as an ordinary module](scripts.md) is 303 KB for all scripts together.

## How it was measured

- **As a module** is with `-known`. For `ConvertedComponent.cs` a module is 24 to 30 KB larger, 9 to 11 zipped, because it knows its types itself.
- **Start** is reading the file, checking it and starting it. **One call** is the first one. Both are IL2CPP code for x64 with `-O3` on a shared cloud machine, the better of two runs. No phone ran them. Other programs took three to six times as long [on a cheap one](ready-programs.md#on-a-cheap-phone).
- **Converting on the device** takes 20 to 130 ms for a small one in Rust, and 1 to 4 seconds for one with a JavaScript or Python engine. That is why you do it before.
- `test/Published/run.sh` downloads them, checks the SHA-256 of each and calls them both ways. `test/Published/run.sh made` does it with the eight tools.
- **Which ones:** those that anybody can download without an account. [wa.dev](https://wa.dev) gave its client no package on 2026-12-26, not even those of WASI, so nothing here comes from there.
- **What is not known:** 35 are no picture of all. All were made with Rust, JavaScript, TypeScript, Python or Go.
