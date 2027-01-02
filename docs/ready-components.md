# Components that others published

Can everybody who makes a plugin give it to your game as a component? 35 published ones were downloaded and tried, from registries and from the shop of an editor, and nobody wrote them for this engine. **All 35 load and start,** as [an ordinary module](publish-component.md) and with [the loader](components.md). 18 of them have a function that the test can call, and 17 answer it as they should. The last one traps, and it does so in wasmtime too.

The other 17 only start here. Eleven are web servers, which wait for a request that a game never gets.

## These were called

| Component | Made with | The file, KB, zipped | [As a module](publish-component.md), KB, zipped | Start, ms | Start with the loader, ms | One call, ms | In the test it |
|---|---|---:|---:|---:|---:|---:|---|
| `microsoft/time-server-js` | JavaScript | 11,574, 3,716 | 11,440, 3,714 | 101 | 113 | 10 | gives the time |
| `microsoft/get-open-meteo-weather-js` | JavaScript | 11,596, 3,726 | 11,458, 3,725 | 95 | 112 | 15 | asks two servers for the weather |
| `microsoft/get-weather-js` | JavaScript | 11,618, 3,734 | 11,481, 3,733 | 98 | 111 | | asks for the weather, then **traps** while it frees the answer. wasmtime 52 traps in the same function |
| `microsoft/github-js` | JavaScript | 13,328, 4,156 | 13,208, 4,191 | 105 | 122 | 10 | says that it has no token |
| `microsoft/memory-js` | JavaScript | 12,135, 3,903 | 12,025, 3,919 | 108 | 116 | 11 | keeps facts about people |
| `microsoft/eval-py` | Python | 35,628, 13,116 | 14,921, 5,218 | 53 | 123 | 5.6 | computes `2**100 + len('abc')` |
| `microsoft/gomodule-go` | Go | 3,678, 1,133 | 1,257, 463 | 22 | 31 | 3.3 | asks a server for versions |
| `microsoft/fetch-rs` | Rust | 2,461, 638 | 1,558, 526 | 14 | 27 | 4.1 | makes Markdown of a page from a server |
| `microsoft/filesystem-rs` | Rust | 457, 136 | 345, 125 | 3.5 | 12 | 3.0 | writes a file |
| `microsoft/brave-search-rs` | Rust | 942, 245 | 593, 206 | 6.3 | 14 | 0.8 | says that it has no key |
| `microsoft/arxiv-rs` | Rust | 869, 201 | 509, 164 | 8.4 | 14 | 3.3 | asks a server for a paper |
| `yoshuawuyts/time` | JavaScript | 11,106, 3,580 | 10,979, 3,586 | 94 | 107 | 5.0 | gives the time |
| `yoshuawuyts/fetch` | Rust | 18,124, 5,210 | 2,657, 1,074 | 33 | 51 | 6.0 | makes Markdown of a page |
| `componentized/logging/to-stdout` | Rust, WASI 0.3 | 371, 93 | 223, 80 | 2.6 | 13 | 1.8 | writes a line |
| `wasmcp/kv-store` | Rust | 183, 61 | 172, 61 | 2.1 | 11 | | keeps texts and numbers in `WasiKeyValue.cs` |
| `html` of Zed | Rust | 310, 115 | 286, 114 | 3.8 | 11 | 0.6 | a plugin of the editor Zed: its first function |
| `toml` of Zed | Rust | 361, 134 | 322, 126 | 4.2 | 12 | 0.6 | the same |
| `dockerfile` of Zed | Rust | 439, 158 | 383, 147 | 4.5 | 16 | 0.6 | the same |

The first eleven are tools for chat programs from [Wassette](https://github.com/microsoft/wassette). The names are places on `ghcr.io`, and the plugins of [Zed](https://zed.dev) come from its shop. Answers of servers were made up by the test.

## What the game needs for them

- **Values:** all 17 have functions with texts, lists or records. [`ConvertedComponent.cs`](../plugins/components/join/README.md#talk-to-it) reads any of them and adds 20 KB to the app. All 17 can also be published with `-known`, with nothing of components in the app. Then the game needs C# of its own, and [a class with `[GuestExports]`](compiled-plugins.md#call-what-a-plugin-offers) is enough for five: `time-server-js`, `time`, `memory-js`, `eval-py` and `filesystem-rs`. Eight ask servers, and a call through such a class cannot wait. The three of Zed take objects of the editor, and `logging-to-stdout` has tasks.
- **HTTP:** ten ask the game for it, also some that never use it. The class `WasiHttp` of the package answers, with a list of servers that you allow.
- **Tasks:** `logging-to-stdout` is for WASI 0.3. That needs [`Stacks`](stacks.md) of the core and nothing else.
- **Your own functions:** a plugin made for another program asks for what that program gives. The three of Zed want functions of the editor, so a game would have to add those.

[`publish.mjs`](publish-component.md) says all this for the component that you give it.

## These only start

| Component | The file, KB, zipped | As a module, KB, zipped | Start, ms | With the loader, ms | Why nothing calls it here |
|---|---:|---:|---:|---:|---|
| `componentized/filesystem/chroot` | 3,113, 634 | 334, 97 | 4.0 | 21 | another component calls it for files |
| `componentized/static-config/factory` | 39,791, 8,444 | 3,755, 1,110 | 34 | 64 | makes components |
| `componentized/valkey/client` | 30,877, 5,962 | 3,572, 961 | 37 | 81 | needs sockets of WASI 0.3 and a server of Valkey. The sockets [are there since 2027-01-02](sockets.md) |
| `wasmcp/tools-middleware` | 232, 71 | 225, 72 | 2.6 | 9.5 | a part of a server for tools |
| `wasmcp/method-not-found` | 163, 52 | 161, 53 | 5.5 | 8.6 | the same |
| `wasmcp/stdio-transport` | 462, 149 | 411, 143 | 4.3 | 9.7 | the same |
| `wasmcp/http-transport` | 496, 160 | 542, 164 | 7.8 | 13 | a web server |
| `wasmcloud/components/http-hello-world-rust` | 1,732, 440 | 131, 46 | 2.6 | 13 | a web server |
| `wasmcloud/components/http-hello-world-python` | 36,147, 13,138 | 14,986, 5,242 | 48 | 127 | a web server |
| `wasmcloud/components/http-hello-world-typescript` | 11,240, 3,597 | 14,079, 3,877 | 114 | 114 | a web server |
| `wasmcloud/components/http-jsonify-rust` | 163, 67 | 185, 71 | 2.0 | 9.0 | a web server |
| `wasmcloud/components/http-keyvalue-counter-rust` | 1,740, 443 | 137, 48 | 3.1 | 9.1 | a web server |
| `wasmcloud/components/dog-fetcher-rust` | 216, 87 | 238, 91 | 2.4 | 13 | a web server |
| `wasmcloud/components/http-blobstore-rust` | 108, 40 | 133, 47 | 1.6 | 9.0 | a web server |
| `wasmcloud/components/http-password-checker-rust` | 444, 157 | 449, 152 | 5.6 | 12 | a web server |
| `bytecodealliance/sample-wasi-http-rust` | 245, 88 | 266, 89 | 2.7 | 13 | a web server |
| `bytecodealliance/sample-wasi-http-js` | 17,595, 4,946 | 21,970, 5,399 | 235 | 171 | a web server |

A server exports `wasi:http/incoming-handler`, and this project has nothing that calls one.

## What the tools make today

The same small shop, made with eight tools: it takes a list of texts, asks the game for each price and gives records back. All give the right answer both ways.

| Language | Tool | The file, KB, zipped | As a module, KB, zipped | Start, ms | With the loader, ms | One call, ms |
|---|---|---:|---:|---:|---:|---:|
| JavaScript | componentize-js 0.25 with jco 1.44 | 11,362, 3,800 | 11,258, 3,813 | 94 | 107 | 12 |
| JavaScript | componentize-qjs 0.7, with QuickJS and WASI 0.3 | 1,499, 568 | 1,441, 554 | 16 | 29 | 4.2 |
| Python | componentize-py 0.26 | 17,322, 5,826 | 15,315, 5,449 | 64 | 102 | 3.8 |
| C# | componentize-dotnet 0.8, a preview | 2,274, 731 | 817, 301 | 9.5 | 17 | 3.4 |
| Rust | wit-bindgen 0.64 for `wasm32-wasip2` | 50, 19 | 77, 30 | 1.4 | 6.9 | 0.5 |
| Rust | cargo-component 0.21 | 53, 22 | 80, 32 | 2.2 | 7.6 | 0.5 |
| C | wit-bindgen for C, with wasi-sdk | 54, 22 | 43, 17 | 0.8 | 6.0 | 0.5 |
| Go | TinyGo | 46, 17 | 73, 27 | 2.5 | 8.1 | 0.4 |

**For a phone take Rust, C or Go.** JavaScript with the usual tool brings an engine of 3.7 MB zipped. [QuickJS as an ordinary module](scripts.md) is 303 KB for all scripts together.

## How it was measured

- **Start** is reading the file, checking it and starting it. **One call** is the first one. The sizes and times of modules are those for `ConvertedComponent.cs`. With `-known` a module is smaller, by 5 to 15 KB zipped. Both times are IL2CPP code for x64 with `-O3` on a shared cloud machine, the better of two runs. No phone ran them. Other programs took three to six times as long [on a cheap one](ready-programs.md#on-a-cheap-phone).
- **Converting on the device** takes 20 to 130 ms for a small one in Rust, and 1 to 4 seconds for one with a JavaScript or Python engine. That is why you do it before.
- `test/Published/run.sh` downloads them, checks the SHA-256 of each and calls them both ways. `test/Published/run.sh made` does it with the eight tools.
- **Which ones:** those that anybody can download without an account. [wa.dev](https://wa.dev) gave its client no package on 2026-12-26, not even those of WASI, so nothing here comes from there.
- **What is not known:** 35 are no picture of all. All were made with Rust, JavaScript, TypeScript, Python or Go.
