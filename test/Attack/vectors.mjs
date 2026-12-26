// vectors.mjs FILE [COUNT]: each operation on vectors that takes only vectors and a number, on COUNT rows of values at the edges and random ones, in V8. FILE gets the module and a hash of the results for each operation; Vectors in New.cs does the same.
import fs from "node:fs";
const [file, count = "20000"] = process.argv.slice(2), u = n => { const r = []; do { r.push(n & 127 | (n > 127 ? 128 : 0)); n >>>= 7; } while (n); return r; };
const section = (id, body) => [id, ...u(body.length), ...body], list = xs => [...u(xs.length), ...xs.flat()];
// Two numbers of 64 bits make a vector.
const vector = i => [0x20, i, 0xFD, 18, 0x20, i + 1, 0xFD, 30, 1];
function build(op, takes) {
	const body = [0]; takes.forEach((t, i) => body.push(...(t === "v" ? vector(i * 2) : [0x20, i * 2, 0xA7])));
	const type = [0x60, 6, 0x7E, 0x7E, 0x7E, 0x7E, 0x7E, 0x7E, 2, 0x7E, 0x7E];
	const code = give => [...body, 0xFD, ...u(op), ...(give === "v" ? [0x22, 6, 0xFD, 29, 0, 0x20, 6, 0xFD, 29, 1] : [0xAD, 0x42, 0]), 0x0B];
	for (const give of ["v", "i"]) {
		const c = code(give); c.splice(0, 1, 1, 1, 0x7B);
		const m = new Uint8Array([0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, ...section(1, list([type])), ...section(3, [1, 0]), ...section(7, [1, 1, 0x66, 0, 0]), ...section(10, list([[...u(c.length), ...c]]))]);
		if (WebAssembly.validate(m)) return m;
	}
}
const M = (1n << 64n) - 1n, halves = [0n, 1n, M, 1n << 63n, (1n << 63n) - 1n, 0x8000000080000000n, 0x7FFFFFFF7FFFFFFFn, 0x8000800080008000n, 0x7FFF7FFF7FFF7FFFn, 0x8080808080808080n, 0x7F7F7F7F7F7F7F7Fn, 0x0001000100010001n, 0x00FF00FF00FF00FFn, 0xFF00FF00FF00FF00n,
	0x7F8000007F800000n, 0xFF800000FF800000n, 0x7FF0000000000000n, 0xFFF0000000000000n, 0x3F8000003F800000n, 0x3FF0000000000000n, 0x4F0000004F000000n, 0xCF000000CF000000n, 0x41E0000000000000n, 0xC1E0000000000000n, 0x0000000100000001n, 0x000FFFFFFFFFFFFFn, 0x007FFFFF807FFFFFn, 0x3F0000003EFFFFFFn, 0x3FDFFFFFFFFFFFFFn, 0x7F7FFFFF7F7FFFFFn, 0x7FEFFFFFFFFFFFFFn];
let state; const next = () => { state ^= state << 13n & M; state ^= state >> 7n; state ^= state << 17n & M; return state; };
// The lanes of a result that are not a number have the same bits.
const f32 = new Set([94, 103, 104, 105, 106, 250, 251, ...Array.from({ length: 12 }, (_, i) => 224 + i)]), f64 = new Set([95, 116, 117, 122, 148, 254, 255, ...Array.from({ length: 12 }, (_, i) => 236 + i)]);
const clean = (op, x) => {
	if (f64.has(op)) return (x & 0x7FFFFFFFFFFFFFFFn) > 0x7FF0000000000000n ? 0x7FF8000000000000n : x;
	if (!f32.has(op)) return x;
	const lane = y => (y & 0x7FFFFFFFn) > 0x7F800000n ? 0x7FC00000n : y;
	return lane(x >> 32n) << 32n | lane(x & 0xFFFFFFFFn);
};
const out = [];
for (let op = 14; op < 256; op++) for (const takes of ["vv", "v", "vvv", "vi", "i"]) {
	const m = build(op, [...takes]); if (!m) continue;
	const f = new WebAssembly.Instance(new WebAssembly.Module(m)).exports.f; let h = 17n; state = BigInt(op) * 0x9E3779B97F4A7C15n & M | 1n;
	for (let i = 0; i < +count; i++) {
		const a = []; for (let k = 0; k < 6; k++) { const r = next(); a.push(r % 3n ? halves[Number(r >> 8n & 0xFFFFn) % halves.length] : next()); }
		for (const r of f(...a.map(x => BigInt.asIntN(64, x)))) h = (h ^ clean(op, BigInt.asUintN(64, r))) * 0x100000001B3n + 7n & M;
	}
	out.push([op, takes, f64.has(op) ? 2 : f32.has(op) ? 1 : 0, Buffer.from(m).toString("base64"), h].join(" "));
	break;
}
fs.writeFileSync(file, count + " " + halves.join(",") + "\n" + out.join("\n") + "\n"); console.log(out.length + " operations");
