#!/usr/bin/env node
// node join.mjs [-cs FILE.cs] PROGRAM.wasm [PLUGIN.wasm...] OUT.wasm: runs join-component.wasm, which build.sh makes and puts beside this file. Needs Node 22 and nothing else.
import { WASI } from "node:wasi";
import { readFileSync } from "node:fs";
import { parse, resolve } from "node:path";

const args = process.argv.slice(2).map(a => a.startsWith("-") ? a : resolve(a));
// One drive at a time: "/" there is the root of the folder that this runs in.
const root = parse(process.cwd()).root;
const inside = a => a.startsWith(root) ? "/" + a.slice(root.length).replaceAll("\\", "/") : a;
const wasi = new WASI({ version: "preview1", args: ["join-component", ...args.map(inside)], preopens: { "/": root } });
const { instance } = await WebAssembly.instantiate(readFileSync(new URL("join-component.wasm", import.meta.url)), wasi.getImportObject());
process.exitCode = wasi.start(instance);
