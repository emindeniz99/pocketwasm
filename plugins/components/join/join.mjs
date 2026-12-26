#!/usr/bin/env node
// node join.mjs join.wasm COMPONENT.wasm [PLUGIN.wasm...] OUT.wasm: the same as host/ComponentConverter.cs does, on the way to the device. Needs Node 18 or newer, and nothing else.
import { readFileSync, writeFileSync } from "node:fs";

const [tool, ...files] = process.argv.slice(2), out = files.pop();
if (!files.length) { console.error("node join.mjs join.wasm COMPONENT.wasm [PLUGIN.wasm...] OUT.wasm"); process.exit(2); }
const { exports: e } = (await WebAssembly.instantiate(readFileSync(tool))).instance;
const read = at => { const [place, length] = new Uint32Array(e.memory.buffer, at, 2); return new Uint8Array(e.memory.buffer, place, length); };
try {
	for (const file of files.map(f => readFileSync(f))) {
		const at = e.room(file.length);
		new Uint8Array(e.memory.buffer, at, file.length).set(file);
		e.add(at, file.length);
	}
	writeFileSync(out, read(e.join()));
} catch (error) {
	console.error("the component cannot become a module: " + (new TextDecoder().decode(read(e.said())) || error.message));
	process.exit(1);
}
