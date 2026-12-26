// smith.mjs FILE: runs the modules that smith/ wrote in V8 and prints each line with what they did behind it, for Smith.cs. Run node with --experimental-wasm-exnref.
// Behind a line: how it starts, the end of each call, a hash of the memories, the globals, the lengths of the tables.
import fs from "node:fs";
const view = new DataView(new ArrayBuffer(8));
const bits = (t, x) => t === "i" ? String(x) : t === "l" ? String(x) : t === "f" ? x !== x ? "nan" : (view.setFloat32(0, x), String(view.getInt32(0))) : t === "d" ? x !== x ? "nan" : (view.setFloat64(0, x), String(view.getBigInt64(0))) : x === null ? "null" : typeof x === "function" ? "function" : "other";
const NUMBERS = [0, 1, -1, 7, 65535, 2147483647, -2147483648, 100], value = (t, k) => t === "i" ? NUMBERS[k & 7] : t === "l" ? BigInt(NUMBERS[k & 7]) : t === "f" || t === "d" ? NUMBERS[k & 7] / 2 : null;
const LONG = { i: "i32", l: "i64", f: "f32", d: "f64", r: "anyfunc", e: "externref", x: "exnref", v: "v128" };
const why = e => {
	if (e instanceof WebAssembly.Exception) return "exception";
	const m = String(e.message);
	if (e instanceof RangeError && /call stack/.test(m)) return "stack";
	return /dereferencing a null|null pointer|rethrowing null/.test(m) ? "null" : /illegal cast/.test(m) ? "cast" : /array element access|array access|array index/.test(m) ? "array" : /array is too large|array too large/.test(m) ? "large" : /unreachable/.test(m) ? "unreachable" : /by zero/.test(m) ? "zero" : /unrepresentable/.test(m) ? "overflow" : /unaligned access/.test(m) ? "unaligned" : /memory access|data segment/.test(m) ? "memory" : /table index|table access|table initializer|element segment/.test(m) ? "table" : /null function|signature mismatch/.test(m) ? "call" : "?" + String(e).replace(/[\x00-\x1F|]/g, " ");
};
for (const line of fs.readFileSync(process.argv[2], "utf8").split("\n")) {
	if (!line) continue;
	const [code, wants, gives] = line.split("\t"), out = [];
	let calls = 0;
	try {
		const module = new WebAssembly.Module(Buffer.from(code, "base64")), names = WebAssembly.Module.imports(module), imports = {};
		const own = [];
		wants.split(";").filter(x => x).forEach((w, k) => {
			const [kind, a, b, c] = w.split(":"), n = names[k];
			const x = kind === "f" ? () => { calls++; const r = [...b].map((t, j) => value(t, calls + j)); return b.length < 2 ? r[0] : r; }
				: kind === "g" ? new WebAssembly.Global({ value: LONG[a], mutable: b === "1" }, value(a, k)) : kind === "t" ? new WebAssembly.Table({ element: LONG[a], initial: +b, maximum: c === "" ? undefined : +c }, null)
				: kind === "m" ? new WebAssembly.Memory({ initial: +a, maximum: b === "" ? undefined : +b }) : new WebAssembly.Tag({ parameters: [...a].map(t => LONG[t]) });
			(imports[n.module] ??= {})[n.name] = x; own.push(x);
		});
		let one = null;
		try { one = new WebAssembly.Instance(module, imports); out.push("starts"); } catch (e) { out.push(why(e)); }
		let k = 0;
		if (one) for (const n of WebAssembly.Module.exports(module)) {
			if (n.kind !== "function") continue;
			const [takes, results] = gives.split(";")[k++].split(":");
			if (/[vx]/.test(takes + results) || takes.includes("n")) { out.push("-"); continue; }
			try { const r = one.exports[n.name](...[...takes].map((t, j) => value(t, k + j))); out.push(results.length === 0 ? "" : results.length === 1 ? bits(results, r) : [...results].map((t, j) => bits(t, r[j])).join(" ")); }
			catch (e) { out.push(why(e)); }
		}
		for (const x of [...own, ...(one ? WebAssembly.Module.exports(module).filter(n => n.kind !== "function").map(n => one.exports[n.name]) : [])]) {
			if (x instanceof WebAssembly.Memory) { let h = 17; for (const w of new Int32Array(x.buffer, 0, x.buffer.byteLength >> 2)) h = Math.imul(h ^ w, 0x01000193) + (h >>> 15) | 0; out.push("m" + Math.floor(x.buffer.byteLength / 65536) + ":" + h); }
			else if (x instanceof WebAssembly.Table) out.push("t" + x.length);
			else if (x instanceof WebAssembly.Global) { let v; try { v = x.value; } catch { out.push("g-"); continue; } out.push("g" + (typeof v === "bigint" ? v : typeof v === "number" ? v !== v ? "nan" : Object.is(v, -0) ? "0" : Number.isInteger(v) && v >= -(2 ** 31) && v < 2 ** 31 ? v : "f" : v === null ? "null" : typeof v === "function" ? "function" : "other")); }
		}
		out.push("c" + calls);
	} catch (e) { out.length = 0; out.push("refused " + String(e).replace(/[\x00-\x1F|]/g, " ")); }
	console.log(line + "\t" + out.join("|"));
}
