#!/usr/bin/env node
// where.mjs FILE.wasm [OFFSET...]: the places in the source for offsets in a module, such as 0x1a2, as a trap prints them (WasmTrap.Calls). Without offsets it reads a report from its input and writes a line of the source under each call.
// The module needs a source map: the one that its section "sourceMappingURL" names, beside the file, or FILE.wasm.map. AssemblyScript, Emscripten (-gsource-map) and JZ write one. Without a map it gives the names of the functions.
// When the source is a module itself, because tools/lower translated it, the place there leads on in the same way.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

function reader(b, at = 0) {
	return {
		get at() { return at; }, set at(x) { at = x; },
		byte() { if (at >= b.length) throw new Error("the file ends too early"); return b[at++]; },
		u() { let r = 0, f = 1; for (;;) { const x = this.byte(); r += (x & 127) * f; if (x < 128) return r; f *= 128; } },
		text() { const n = this.u(); at += n; return b.toString("utf8", at - n, at); },
	};
}

/** The sections of a module: [id, name of a custom one, where its content begins, where it ends]. */
function* sections(b) {
	const r = reader(b, 8);
	while (r.at < b.length) {
		const id = r.byte(), end = r.u() + r.at;
		if (end > b.length) throw new Error("the file ends too early");
		const name = id === 0 ? r.text() : "";
		yield [id, name, r.at, end];
		r.at = end;
	}
}

/** For each function of the module: [where its code begins, where it ends, number, name or undefined]. */
export function functions(b) {
	let imported = 0; const names = new Map(), list = [];
	for (const [id, name, from, end] of sections(b)) {
		const r = reader(b, from);
		if (id === 2) for (let i = r.u(); i > 0; i--) imported += importOf(r);
		if (id === 10) for (let i = r.u(), k = 0; k < i; k++) { const n = r.u(); list.push([r.at, r.at + n, k]); r.at += n; }
		if (id === 0 && name === "name") while (r.at < end) {
			const part = r.byte(), next = r.u() + r.at;
			if (part === 1) for (let i = r.u(); i > 0; i--) { const number = r.u(); names.set(number, r.text()); }
			r.at = next;
		}
	}
	return list.map(([from, end, k]) => [from, end, imported + k, names.get(imported + k)]);
}

// Reads an import and gives 1 for a function.
function importOf(r) {
	r.text(); r.text();
	const kind = r.byte(), type = () => { const t = r.byte(); if (t === 0x63 || t === 0x64) r.u(); }, limits = () => { const flags = r.byte(); r.u(); if (flags & 1) r.u(); if (flags & 8) r.u(); };
	if (kind === 0) { r.u(); return 1; }
	if (kind === 1) { type(); limits(); } else if (kind === 2) limits(); else if (kind === 3) { type(); r.byte(); } else if (kind === 4) { r.byte(); r.u(); } else throw new Error("an import of a kind that is not known");
	return 0;
}

const DIGITS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

/** The map of a module as a list of [offset, source, line from 1, column from 1, name], in the order of the offsets. For WebAssembly all is in the first line, and a column is an offset in the file. */
export function readMap(json) {
	const map = JSON.parse(json), list = [], root = map.sourceRoot ? map.sourceRoot.replace(/\/?$/, "/") : "";
	if (map.version !== 3 || typeof map.mappings !== "string") throw new Error("no source map of version 3");
	let column = 0, source = 0, line = 0, from = 0, name = 0;
	for (const one of map.mappings.split(";")[0].split(",")) {
		if (one === "") continue;
		const fields = []; let value = 0, shift = 0;
		for (const c of one) {
			const d = DIGITS.indexOf(c);
			if (d < 0) throw new Error("a letter in the map that does not belong there: " + c);
			value += (d & 31) * 2 ** shift; shift += 5;
			if (d < 32) { fields.push(value % 2 ? -(value - 1) / 2 : value / 2); value = shift = 0; }
		}
		column += fields[0];
		if (fields.length < 4) { list.push([column]); continue; }
		source += fields[1]; line += fields[2]; from += fields[3];
		if (fields.length > 4) name += fields[4];
		list.push([column, root + map.sources[source], line + 1, from + 1, fields.length > 4 ? map.names?.[name] : undefined]);
	}
	return list.sort((a, b) => a[0] - b[0]);
}

/** The last entry of the map at or before the offset, in the same function: an entry of the function before says nothing. */
export function find(map, all, offset) {
	const inside = all.find(([from, end]) => offset >= from && offset < end);
	let low = 0, high = map.length;
	while (low < high) { const middle = low + high >> 1; if (map[middle][0] <= offset) low = middle + 1; else high = middle; }
	const entry = map[low - 1];
	return entry === undefined || entry.length === 1 || inside && entry[0] < inside[0] ? undefined : entry;
}

function open(file) {
	const b = fs.readFileSync(file);
	if (b.length < 8 || b.readUInt32BE(0) !== 0x0061736D) throw new Error(file + " is no WebAssembly module");
	let url;
	for (const [id, name, from] of sections(b)) if (id === 0 && name === "sourceMappingURL") url = reader(b, from).text();
	const places = [url && !/^[a-z]+:/i.test(url) ? path.resolve(path.dirname(file), decodeURIComponent(url)) : undefined, file + ".map"];
	const inline = /^data:[^,]*;base64,(.*)$/s.exec(url ?? "");
	const at = places.find(x => x !== undefined && fs.existsSync(x)), json = inline ? Buffer.from(inline[1], "base64").toString() : at && fs.readFileSync(at, "utf8");
	return { all: functions(b), map: json ? readMap(json) : [], size: b.length, folder: path.dirname(at && !inline ? at : file) };
}

export function where(module, offset) {
	if (!(offset >= 0 && offset < module.size)) return "not in this file";
	const f = module.all.find(([from, end]) => offset >= from && offset < end), entry = find(module.map, module.all, offset);
	const name = f ? f[3] ?? "wasm-function[" + f[2] + "]" : "outside of the code";
	if (entry && /\.wasm$/i.test(entry[1])) {
		const source = path.resolve(module.folder, entry[1]), known = (module.sources ??= new Map());
		if (!known.has(source)) known.set(source, fs.existsSync(source) ? open(source) : undefined);
		const old = known.get(source), place = "0x" + (entry[3] - 1).toString(16);
		return old ? entry[1] + ":" + place + ": " + where(old, entry[3] - 1) : entry[1] + ":" + place + " (" + name + ")";
	}
	return entry ? entry[1] + ":" + entry[2] + ":" + entry[3] + " (" + (entry[4] ?? name) + ")" : name + (module.map.length ? ", no line in the map" : ", no source map");
}

if (process.argv[1] && fs.realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) {
	const [file, ...offsets] = process.argv.slice(2);
	if (!file) { console.error("where.mjs FILE.wasm [OFFSET...]"); process.exit(2); }
	try {
		const module = open(file);
		for (const one of offsets) {
			if (!/^(0x[0-9a-f]+|[0-9]+)$/i.test(one)) throw new Error(one + " is no offset");
			console.log(one + ": " + where(module, Number(one)));
		}
		if (!offsets.length) for (const line of fs.readFileSync(0, "utf8").replace(/\n$/, "").split("\n")) {
			const m = /wasm-function\[\d+\]:(0x[0-9a-f]+)/.exec(line);
			console.log(line + (m ? "\n        " + where(module, Number(m[1])) : ""));
		}
	} catch (e) { console.error(String(e.message)); process.exit(1); }
}
