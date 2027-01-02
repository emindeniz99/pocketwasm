#!/usr/bin/env node
// node lower.mjs [-for PARTS] [-hide] [-memory] [-room MB] [-map] IN.wasm OUT.wasm: a module that needs only what the smallest build of the core has, from one that needs more. Needs lower.wasm beside it, Node 18 or newer, and nothing else.
// -for: for one app, whose Module.Parts is PARTS, as "0.1.0 stacks-1 app": a file that such an app runs as it is stays the same, and what the app has not is an error here and not on the phone.
// -map also writes OUT.wasm.map, with which tools/where.mjs finds the place of a trap in IN.wasm. README.md says when you want -hide, -memory and -room.
import { readFileSync, writeFileSync } from "node:fs";
import { basename } from "node:path";

const use = "node lower.mjs [-for PARTS] [-hide] [-memory] [-room MB] [-map] IN.wasm OUT.wasm", files = [];
let hide = false, memory = false, map = false, room = 0, parts = null;
for (let i = 2; i < process.argv.length; i++) {
	const a = process.argv[i];
	if (a === "-hide") hide = true;
	else if (a === "-memory") memory = true;
	else if (a === "-map") map = true;
	else if (a === "-for") parts = String(process.argv[++i]).split(" ");
	else if (a === "-room") room = Number(process.argv[++i]);
	else files.push(a);
}
if (files.length !== 2 || files.some(f => f.startsWith("-")) || !Number.isInteger(room) || room < 0 || room > 2048) { console.error(use); process.exit(2); }

const { exports: e } = (await WebAssembly.instantiate(readFileSync(new URL("lower.wasm", import.meta.url)))).instance;
const read = (at, k) => { const [place, length] = new Uint32Array(e.memory.buffer, at + 8 * k, 2); return new Uint8Array(e.memory.buffer, place, length); };
// What an app may run itself, in the order of PARTS in src/module.rs.
const all = ["simd", "relaxed-simd", "exceptions", "tail-calls", "function-references", "gc", "memories", "atomics", "stack-switching", "compact-imports", "wide-arithmetic"];
const file = readFileSync(files[0]), name = new TextEncoder().encode(map ? basename(files[0]) : "");
try {
	const at = e.room(file.length + name.length);
	new Uint8Array(e.memory.buffer).set(file, at);
	new Uint8Array(e.memory.buffer).set(name, at + file.length);
	const made = e.lower(file.length, room * 16, hide | memory << 1 | all.reduce((sum, one, i) => sum | (parts?.includes(one) ?? false) << i + 2, 0), name.length);
	const isSame = Buffer.compare(read(made, 0), file) === 0;
	// It would only be refused on the phone. What an app with objects runs itself may be more than V8 knows.
	if (!isSame && !parts?.includes("gc") && !WebAssembly.validate(read(made, 0))) throw new Error("a fault of tools/lower: what it made is no valid module");
	// What an app gives by itself, under the names of its parts.
	for (const one of parts ? new TextDecoder().decode(read(made, 2)).split("\n") : [])
		if (parts.includes(one)) continue;
		else if (/^(app|lower|stacks-\d+)$/.test(one)) { console.error(files[0] + ": this app has no " + one); process.exit(1); }
		else if (one === "http") console.log(files[0] + ": this app asks no servers, and each request is denied");
		else if (one === "wasm" && !parts.includes("join")) console.log(files[0] + ": this app joins no modules, and the plugin hears that it is not supported");
		else if (one === "sockets") console.log(files[0] + ": this app has no sockets, and the plugin hears that they are not supported");
	writeFileSync(files[1], read(made, 0));
	if (map && read(made, 1).length) writeFileSync(files[1] + ".map", read(made, 1));
	if (isSame) console.log(files[0] + " needs nothing: " + files[1] + " is the same");
} catch (error) {
	console.error(files[0] + ": " + (new TextDecoder().decode(read(e.said(), 0)) || error.message));
	process.exit(1);
}
