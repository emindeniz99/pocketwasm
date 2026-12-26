// damage.mjs SEED COUNT FILE...: damaged modules in base64, and whether V8 takes them (1 or 0). FILE: what smith/ wrote, or a .wasm file. For "attack damage".
import fs from "node:fs";
let state = +process.argv[2]; const count = +process.argv[3];
const random = n => { state = state + 0x6D2B79F5 | 0; let t = Math.imul(state ^ state >>> 15, 1 | state); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) % n; };
const all = process.argv.slice(4).flatMap(f => f.endsWith(".wasm") ? [fs.readFileSync(f)] : fs.readFileSync(f, "utf8").split("\n").filter(x => x).map(x => Buffer.from(x.split("\t")[0], "base64")));
const OPS = [0, 1, 2, 3, 4, 5, 8, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 0x1A, 0x1B, 0x1C, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x28, 0x36, 0x3F, 0x40, 0x41, 0x42, 0x45, 0x6A, 0xA7, 0xD0, 0xD1, 0xD2, 0xFC, 0xFD, 0x7F, 0x7E, 0x7D, 0x7C, 0x7B, 0x70, 0x6F, 0x69, 0x80, 0xFF, 0xFB, 0x14, 0x15, 0xD3, 0xD4, 0xD5, 0xD6, 0x63, 0x64, 0x6E, 0x6D, 0x6C, 0x6B, 0x6A, 0x50, 0x4E, 0x5F, 0x5E, 6, 7, 9];
// Where the code starts, so that most damage is there and not in the lists before it.
const codeAt = b => { for (let p = 8; p < b.length;) { const id = b[p++]; let size = 0; for (let s = 0; ; s += 7) { const x = b[p++]; size += (x & 127) * 2 ** s; if (x < 128) break; } if (id === 10) return p; p += size; } return 8; };
for (let n = 0; n < count; n++) {
	let b = Buffer.from(all[random(all.length)]); const from = random(3) ? Math.min(codeAt(b), b.length - 2) : 8, place = () => from + random(b.length - from);
	for (let k = 1 + random(random(2) ? 1 : 5); k > 0; k--) {
		const at = place();
		switch (random(7)) {
			case 0: b[at] ^= 1 << random(8); break;
			case 1: b[at] = OPS[random(OPS.length)]; break;
			case 2: b[at] += random(2) ? 1 : 255; break;
			case 3: b[at] = random(256); break;
			case 4: { const t = b[at], to = place(); b[at] = b[to]; b[to] = t; break; }
			case 5: b.copy(b, at, place(), Math.min(b.length, place() + random(20))); break;
			case 6: if (at + 5 < b.length) Buffer.from(random(2) ? [0xFF, 0xFF, 0xFF, 0xFF, 0x0F] : [0x80, 0x80, 0x80, 0x80, 0x08]).copy(b, at); break;
		}
	}
	console.log(b.toString("base64") + "\t" + (WebAssembly.validate(b) ? 1 : 0));
}
