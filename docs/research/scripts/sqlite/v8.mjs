import { WASI } from "node:wasi"; import { readFileSync, mkdirSync } from "node:fs"
const module = new WebAssembly.Module(readFileSync(process.argv[2])); mkdirSync(process.argv[3], { recursive: true })
for (const file of [":memory:", "game.db"]) { console.log("--- " + file); const w = new WASI({ version: "preview1", args: ["bench", file], preopens: { ".": process.argv[3] }, returnOnExit: true }); w.start(new WebAssembly.Instance(module, w.getImportObject())) }
