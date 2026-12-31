# The same plugin on a server: Java, Node and Cloudflare

2026-12-31. A game runs plugins with PocketWasm. What runs the same files on its server, when that server is not .NET?

**Each platform can run them with an engine of its own, and gives the same answers.** What it does not have are our helpers: events in TypeScript, scripts with classes of the game, limits in steps.

## What ran

[plugin.wat](2026-12-31-the-same-plugin-on-a-server/plugin.wat), which calls a function of the game with a text, and three scripts that JZ compiled ([bench/programs/jz](../../bench/programs/jz)).

| | the plugin | `fib(27)`, ms | 100,000 objects, ms | 5 million rounds, ms |
|---|---|---:|---:|---:|
| PocketWasm, .NET 10 | right | 14.5 | 28.5 | 110 |
| Java 21, [Endive](https://github.com/bytecodealliance/endive) 1.3.1, its interpreter | right | 131 | 331 | 1,134 to 1,204 |
| the same, with its compiler | not asked | 0.7 | 3.6 | 42 |
| Node 22 | right | 1.1 | 1.4 | 54 |

The best of up to 60 runs on x64, on a cloud machine with other work on it. All results were the same. Endive's compiler needs ASM 9.9 or newer beside it; with 9.8 it ended in a `NoSuchMethodError`.

**Cloudflare Workers,** asked in their own runtime, workerd 2026-12-17:

| A module that | |
|---|---|
| was sent together with the Worker | runs |
| comes later, as bytes | `CompileError: Wasm code generation disallowed by embedder` |
| comes later, in a Dynamic Worker | runs. Cloudflare can limit its CPU time |

## What it means

**A.** Each platform runs plugins with its own engine. That is the fastest way. The helpers for events and scripts would have to be written again for each language.

**B.** PocketWasm itself becomes one WebAssembly file, and each language gets a thin wrapper. The helpers are in it already, steps and errors are the same everywhere, and a Worker can take new plugins at any time, because the engine only reads them. It is slower.

**B is the plan,** because a server mostly checks things and has no frames to draw. The engines of the platforms stay in the tests as a second opinion. In the browser B exists: [the panel](../../tools/scripts/README.md#the-panel) runs on it.

**Not known:** whether the engine as a file of several MB is quick enough in Java. The JVM does not compile very large methods, and the main loop is one. That is the first thing to measure.

## Run it again

- **Java:** the jars `wasm`, `runtime` and `compiler` of `run.endive` and those of ASM, then `java -cp "*:." Server plugin.wasm FOLDER`, where `JZ=1 bench/modules.sh` prints the folder.
- **Node:** `node server.mjs plugin.wasm FOLDER`.
- **Cloudflare:** `workerd serve --experimental worker.capnp`, with the plugin beside it as `p.wasm`, and `curl --data-binary @p.wasm http://127.0.0.1:8799/`.
