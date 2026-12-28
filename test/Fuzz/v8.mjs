// v8.mjs: reads modules in base64, a line each, and says in a line what V8 does with them, in the words of Modules.cs.
import { createInterface } from "node:readline";

const given = [0n, 1n, -1n, 7n, -0x80000000n, 65535n, 0x3FF0000000000000n, -0x8000000000000000n, 0x40490FDBn];
const view = new DataView(new ArrayBuffer(8));
const float = x => { view.setInt32(0, Number(BigInt.asIntN(32, x))); return view.getFloat32(0); }, double = x => { view.setBigInt64(0, x); return view.getFloat64(0); };
const bits32 = x => { view.setFloat32(0, x); return view.getInt32(0); }, bits64 = x => { view.setFloat64(0, x); return view.getBigInt64(0); };

// The types of all functions, which JavaScript does not say: read from the module.
function signatures(b) {
	let p = 8; const u = () => { let r = 0, s = 0, x; do { x = b[p++]; r += (x & 127) * 2 ** s; s += 7; } while (x & 128); return r; }, name = () => { const n = u(), t = b.subarray(p, p + n).toString("latin1"); p += n; return t; };
	const types = [], functions = []; let exported = [], plain = true;
	while (p < b.length) {
		const id = b[p++], size = u(), end = p + size;
		if (id === 1) for (let n = u(); n > 0; n--) { if (b[p++] !== 0x60) { plain = false; break; } const list = () => { const r = []; for (let k = u(); k > 0; k--) r.push(b[p++]); return r; }; types.push([list(), list()]); if (types.at(-1).flat().some(t => t < 0x7B || t > 0x7F)) plain = false; }
		if (!plain) return null;
		if (id === 2) for (let n = u(); n > 0; n--) { name(); name(); if (b[p++] !== 0) return null; functions.push(types[u()]); }
		if (id === 3) for (let n = u(); n > 0; n--) functions.push(types[u()]);
		if (id === 7) for (let n = u(); n > 0; n--) { const m = name(), kind = b[p++], i = u(); if (kind === 0) exported.push([m, functions[i]]); }
		p = end;
	}
	return exported;
}

function run(b) {
	if (!WebAssembly.validate(b)) return "refused";
	const list = signatures(b);
	if (!list || list.some(f => f[1].flat().some(t => t < 0x7C))) return "other";
	const module = new WebAssembly.Module(b), imports = {}, types = new Map();
	for (const one of WebAssembly.Module.imports(module)) (imports[one.module] ??= {})[one.name] = () => 7;
	// A function that gives more than one number, or 64 bits, takes no 7 here.
	if (WebAssembly.Module.imports(module).length) return "other";
	let instance; try { instance = new WebAssembly.Instance(module, imports); } catch { return "start"; }
	let r = "", turn = 0; const names = WebAssembly.Module.exports(module).filter(x => x.kind === "function");
	for (let k = 0; k < names.length; k++) {
		if (++turn > 12) break;
		const f = instance.exports[names[k].name], [takes, gives] = list[k];
		const a = takes.map((t, i) => { const x = given[(turn * 3 + i) % given.length]; return t === 0x7F ? Number(BigInt.asIntN(32, x)) : t === 0x7E ? x : t === 0x7D ? float(x) : double(x); });
		// The length as C# counts it.
		r += names[k].name.length + ":";
		try {
			let x = f(...a); x = gives.length === 0 ? [] : gives.length === 1 ? [x] : x;
			gives.forEach((t, i) => { r += (t >= 0x7E ? x[i] : x[i] !== x[i] ? "nan" : t === 0x7D ? bits32(x[i]) : bits64(x[i])) + " "; });
			r += "\n";
		} catch (e) { if (e instanceof RangeError) return "other"; r += "trap\n"; }
	}
	const memory = Object.values(instance.exports).find(x => x instanceof WebAssembly.Memory);
	return { r, memory };
}

for await (const line of createInterface({ input: process.stdin })) {
	// A question mark in front: only whether V8 takes it. A loop without an end would hold this program.
	const only = line[0] === "?", b = Buffer.from(only ? line.slice(1) : line, "base64"); let said = only ? WebAssembly.validate(b) ? "other" : "refused" : run(b);
	// Which memory it is, and whether there is one that nobody exports, only the other side knows: it compares the calls.
	if (typeof said !== "string") said = said.r;
	process.stdout.write(said.replaceAll("\n", "\\n") + "\n");
}
