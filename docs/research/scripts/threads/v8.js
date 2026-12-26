// v8.js FILE...: the same as Program.cs, in V8.
"use strict";
const fs = require("fs"), path = require("path");
const hash = m => {
	const all = new Uint32Array(m.buffer); let h = 17;
	for (let page = 0; page < all.length; page += 16384) {
		let some = 0; for (let i = page; i < page + 16384; i++) some |= all[i];
		if (some === 0) continue;
		h = Math.imul(h ^ page, 0x01000193) + (h >>> 15) | 0;
		for (let i = page; i < page + 16384; i++) h = Math.imul(h ^ all[i], 0x01000193) + (h >>> 15) | 0;
	}
	return h;
};
for (const file of process.argv.slice(2)) {
	const out = [path.basename(file)];
	try {
		const m = new WebAssembly.Module(fs.readFileSync(file)), asked = [], imports = {};
		let memory = null;
		for (const { module, name, kind, type } of WebAssembly.Module.imports(m)) {
			const to = imports[module] ??= {}, full = module + "." + name;
			if (kind === "function") { const wide = type.results.map(t => t === "i64" ? 0n : 0); to[name] = () => { if (!asked.includes(full)) asked.push(full); if (name === "__pthread_create_js") return 6; if (name === "emscripten_num_logical_cores") return 4; return wide.length > 1 ? wide : wide[0]; }; }
			else if (kind === "memory") memory = to[name] = new WebAssembly.Memory({ initial: type.minimum, maximum: type.maximum, shared: type.shared });
			else if (kind === "global") to[name] = new WebAssembly.Global({ value: type.value, mutable: type.mutable }, type.value === "i64" ? 0n : name === "__memory_base" ? 1024 : name.includes("stack") ? 1 << 20 : 0);
			else if (kind === "tag") to[name] = new WebAssembly.Tag({ parameters: ["i32"] });
			else if (kind === "table") to[name] = new WebAssembly.Table({ element: "anyfunc", initial: type.minimum });
		}
		const e = new WebAssembly.Instance(m, imports).exports;
		memory ??= Object.values(e).find(x => x instanceof WebAssembly.Memory);
		const names = WebAssembly.Module.exports(m), has = n => names.some(x => x.name === n);
		const attempt = (name, ...a) => {
			if (!name) return "-";
			const type = names.find(x => x.name === name).type;
			try { const r = e[name](...type.parameters.map((t, i) => t === "i64" ? BigInt(a[i] ?? 0) : a[i] ?? 0)); return name + (type.results.length ? " = " + r : "") + " ok"; }
			catch (x) { return name + " trap"; }
		};
		out.push("starts " + hash(memory));
		const first = names.find(x => x.kind === "function" && x.type.parameters.length + x.type.results.length === 0)?.name;
		out.push(attempt(["_initialize", "__wasm_call_ctors", "__wbindgen_start"].find(has) ?? first), hash(memory));
		out.push(attempt(["malloc", "_malloc", "__wbindgen_malloc", "__wbindgen_export_0"].find(has), 1000, 8, 0), hash(memory));
		if (e._FusedMatMul) {
			let said = "";
			for (const threads of process.env.FOUR ? [1, 4] : [1]) try {
				e.init_with_threads_count(threads);
				const [a, b, c, shape] = [16384, 16384, 16384, 12].map(e.malloc), id = threads * 10, f = new Float32Array(memory.buffer), n = new Int32Array(memory.buffer);
				for (let k = 0; k < 4096; k++) { f[a / 4 + k] = Math.fround(Math.fround(k % 17) / 3) - 1; f[b / 4 + k] = Math.fround(Math.fround(k % 23) / 7) - 1; }
				n.set([1, 64, 64], shape / 4);
				const sum = () => { let h = 17; const n = new Int32Array(memory.buffer); for (let k = 0; k < 4096; k++) h = Math.imul(h ^ n[c / 4 + k], 0x01000193) + (h >>> 15) | 0; return h; };
				e.register_tensor(id, 4096, a); e.register_tensor(id + 1, 4096, b); e.register_tensor(id + 2, 4096, c);
				e._FusedMatMul(id, shape, 3, id + 1, shape, 3, 0, 0, 0, 0, 0, 0, id + 2);
				said += threads + " threads: " + sum();
				e.Add(id, shape, 3, id + 1, shape, 3, 1, id + 2);
				said += " " + sum() + " of " + e.get_threads_count() + "; ";
			} catch (x) { console.error(x.message); said += threads + " threads: trap; "; }
			out.push(said);
		}
		out.push("asked " + asked.join(" "));
	} catch (x) { out.push("REFUSED " + x.message.slice(0, 100)); }
	console.log(out.join("\t"));
}
