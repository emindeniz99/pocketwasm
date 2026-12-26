import path from "node:path"; import fs from "node:fs"; import { createRequire } from "node:module";
const R = process.cwd(), out = process.argv[2], require = createRequire(path.join(R, "package.json"));
const esbuild = require("esbuild"); const lib = path.dirname(require.resolve("typescript/lib/lib.d.ts"));
const files = {}; for (const n of fs.readdirSync(lib).filter(n => /^lib\..*\.d\.ts$/.test(n))) files[n] = fs.readFileSync(path.join(lib, n), "utf8");
const r = await esbuild.build({ absWorkingDir: R, stdin: { contents: 'import { compile } from "./src/index.ts"; globalThis.js2 = compile;', resolveDir: R, loader: "ts" }, bundle: true, platform: "browser", format: "iife", target: "es2021", minify: true, outfile: out, logLevel: "error", define: { "import.meta.url": '"file:///x/y.js"' },
  plugins: [{ name: "stubs", setup(b) { b.onResolve({ filter: /^(node:|fs$|path$|os$|crypto$|module$|url$|child_process$|worker_threads$|perf_hooks$|inspector$|binaryen|v8$|vm$|util$|process$)/ }, a => ({ path: a.path, namespace: "stub" })); b.onLoad({ filter: /.*/, namespace: "stub" }, a => ({ loader: "js", contents: "module.exports = globalThis.__stub(" + JSON.stringify(a.path) + ");" })); } }],
  banner: { js: fs.readFileSync(process.argv[3], "utf8") + "\nglobalThis.__js2wasmTsLibFiles=" + JSON.stringify(files) + ";" } });
console.log(fs.statSync(out).size);
