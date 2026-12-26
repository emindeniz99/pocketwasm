// signatures.mjs FOLDER [SEED] [COUNT]: signatures for "attack signatures", one in each line: key, signature, data in hex, 1 or 0, where it comes from.
// What is right is worked out twice: by a checker below, written from RFC 8032 and the rules in Ed25519.cs (S below the order, y of the key below the prime, no key of small order, R compared as bytes), and by OpenSSL where its rules are the same.
// FOLDER has the vectors that signatures.sh downloads.
import fs from "node:fs"; import crypto from "node:crypto";
const [folder, seed = "1", count = "300"] = process.argv.slice(2);
const P = 2n ** 255n - 19n, L = 2n ** 252n + 27742317777372353535851937790883648493n, mod = (x, m = P) => ((x % m) + m) % m;
const pow = (b, e) => { let r = 1n; for (b = mod(b); e > 0n; e >>= 1n, b = b * b % P) if (e & 1n) r = r * b % P; return r; };
const inv = x => pow(x, P - 2n), D = mod(-121665n * inv(121666n)), I = pow(2n, (P - 1n) / 4n);
const add = ([X, Y, Z, T], [x, y, z, t]) => { const A = mod((Y - X) * (y - x)), B = mod((Y + X) * (y + x)), C = mod(2n * T * t * D), E = mod(2n * Z * z), e = B - A, f = E - C, g = E + C, h = B + A; return [mod(e * f), mod(g * h), mod(f * g), mod(e * h)]; };
const ZERO = [0n, 1n, 1n, 0n], times = (k, p) => { let r = ZERO; for (; k > 0n; k >>= 1n, p = add(p, p)) if (k & 1n) r = add(r, p); return r; };
const root = (y, sign) => { const u = mod(y * y - 1n), v = mod(D * y * y + 1n), w = mod(u * inv(v)); let x = pow(w, (P + 3n) / 8n); if (mod(x * x - w) !== 0n) x = mod(x * I); if (mod(x * x - w) !== 0n) return null; if (x === 0n && sign) return null; return (x & 1n) === BigInt(sign) ? x : mod(-x); };
const number = b => { let r = 0n; for (let i = b.length - 1; i >= 0; i--) r = r << 8n | BigInt(b[i]); return r; }, bytes = n => { const b = Buffer.alloc(32); for (let i = 0; i < 32; i++, n >>= 8n) b[i] = Number(n & 255n); return b; };
const point = b => { const n = number(b), y = n & (1n << 255n) - 1n, sign = Number(n >> 255n); if (y >= P) return null; const x = root(y, sign); return x === null ? null : [x, y, 1n, mod(x * y)]; };
const pack = ([X, Y, Z]) => { const z = inv(Z), x = mod(X * z), y = mod(Y * z); return bytes(y | (x & 1n) << 255n); }, neg = ([X, Y, Z, T]) => [mod(-X), Y, Z, mod(-T)];
const BASE = [root(mod(4n * inv(5n)), 0), mod(4n * inv(5n)), 1n, 0n]; BASE[3] = mod(BASE[0] * BASE[1]);
const hash = (...parts) => number(crypto.createHash("sha512").update(Buffer.concat(parts)).digest()) % L;
const small = a => pack(times(8n, a)).equals(pack(ZERO));
const right = (key, sig, data) => { const a = point(key), s = number(sig.subarray(32)); if (!a || s >= L || small(a)) return false; return pack(add(times(s, BASE), neg(times(hash(sig.subarray(0, 32), key, data), a)))).equals(sig.subarray(0, 32)); };
const openssl = (key, sig, data) => { try { return crypto.verify(null, data, crypto.createPublicKey({ key: Buffer.concat([Buffer.from("302a300506032b6570032100", "hex"), key]), format: "der", type: "spki" }), sig); } catch { return false; } };

const lines = []; let apart = 0;
function put(key, sig, data, from) {
	const ok = right(key, sig, data), a = point(key);
	if (a && !small(a) && openssl(key, sig, data) !== ok) { apart++; console.error("the judges differ: " + from); }
	lines.push([key.toString("hex"), sig.toString("hex"), data.toString("hex") || "-", ok ? 1 : 0, from].join(" "));
}
let state = BigInt(seed); const random = () => { const h = crypto.createHash("sha256").update("x" + state++).digest(); return h; }, below = n => Number(number(random().subarray(0, 6)) % BigInt(n));

for (const v of JSON.parse(fs.readFileSync(folder + "/ed25519vectors.json"))) put(Buffer.from(v.key, "hex"), Buffer.from(v.sig, "hex"), Buffer.from(v.msg), "cctv-" + v.number);
JSON.parse(fs.readFileSync(folder + "/cases.json")).forEach((v, i) => put(Buffer.from(v.pub_key, "hex"), Buffer.from(v.signature, "hex"), Buffer.from(v.message, "hex"), "speccheck-" + i));
fs.readFileSync(folder + "/sign.input", "utf8").split("\n").filter(x => x).forEach((line, i) => { if (i % 4 && i > 130) return; const [, key, data, sig] = line.split(":"); put(Buffer.from(key, "hex"), Buffer.from(sig.slice(0, 128), "hex"), Buffer.from(data, "hex"), "bernstein-" + i); });
// Each y at the ends of the range as a key, with both signs.
const good = crypto.generateKeyPairSync("ed25519");
for (let d = -25n; d <= 25n; d++) for (const y of [mod(d, 2n ** 255n), P + d, 2n ** 255n - 1n - mod(d, 30n), (P - 1n) / 2n + d]) if (y >= 0n && y < 2n ** 255n) for (const sign of [0n, 1n]) { const key = bytes(y | sign << 255n), s = BigInt(below(1e9)); put(key, Buffer.concat([pack(times(s, BASE)), bytes(s)]), Buffer.from("edge"), "key-y"); }
// Points of order 8, and keys and Rs with a part of small order.
const torsion = []; for (let y = 2n; torsion.length < 8; y++) { const x = root(y, 0); if (x === null) continue; const t = times(L, [x, y, 1n, mod(x * y)]); if (pack(times(4n, t)).equals(pack(ZERO))) continue; for (let k = 0n; k < 8n; k++) torsion.push(times(k, t)); }
for (let i = 0; i < +count; i++) {
	const a = number(random()) % L, r = number(random()) % L, data = random().subarray(0, below(33)), ta = torsion[below(8)], tr = below(3) ? ZERO : torsion[below(8)];
	const key = pack(add(times(a, BASE), ta)), R = pack(add(times(r, BASE), tr)), h = hash(R, key, data), s = (r + h * a) % L;
	put(key, Buffer.concat([R, bytes(s)]), data, "torsion"); put(key, Buffer.concat([R, bytes(s + L)]), data, "s+L");
	const sig = Buffer.concat([R, bytes(s)]); sig[below(64)] ^= 1 << below(8); put(key, sig, data, "one-bit");
}
for (const s of [0n, 1n, L - 1n, L, L + 1n, 2n * L, 2n ** 252n, 2n ** 253n - 1n, 2n ** 256n - 1n, L ^ 1n, L - 256n, L + 256n, L - (1n << 248n)]) { const a = number(random()) % L, key = pack(times(a, BASE)); put(key, Buffer.concat([pack(times(s % L, BASE)), bytes(s)]), Buffer.from("s"), "s-edge"); }
// The ends of the prime inside the numbers: random keys whose signature is right, of many lengths around the blocks of SHA-512.
for (let n = 0; n < 300; n++) { const k = crypto.generateKeyPairSync("ed25519"), data = crypto.randomBytes(n), key = k.publicKey.export({ format: "der", type: "spki" }).subarray(-32), sig = crypto.sign(null, data, k.privateKey); put(key, sig, data, "length-" + n); if (n) { data[below(n)] ^= 1 << below(8); put(key, sig, data, "changed-" + n); } }
// Files that are signed rightly and have an odd section "about", for the class Loader: the key, then in each line what it is and the file.
{
	const { section, text, publicKey } = await import(new URL("../../tools/sign.mjs", import.meta.url)), k = good.privateKey, head = Buffer.from("0061736d01000000", "hex"), files = [Buffer.from(publicKey(k), "base64url").toString("hex")];
	const add = (what, body) => files.push(what + " " + Buffer.concat([body, section("signature.ed25519", crypto.sign(null, body, k))]).toString("hex"));
	// The name, then the version as a number of LEB128.
	const about = { good: ["plugin", 3], "no-version": ["plugin"], "older": ["plugin", 2], "no-end": ["plugin", 0x83], "large": ["plugin", 0xFF, 0xFF, 0xFF, 0xFF, 0x7F], "other": ["plugins", 3], "nothing": ["", 3], "old-form": ["plugin 3"] };
	for (const [what, [name, ...version]] of Object.entries(about)) add(what, Buffer.concat([head, section("about", Buffer.concat([text(name), Buffer.from(version)]))]));
	add("no-about", head); add("no-head", Buffer.alloc(0)); add("not-text", Buffer.concat([head, section("about", Buffer.from([2, 0xFF, 0xFE]))])); add("too-long", Buffer.concat([head, section("about", Buffer.from([200, 1, 65]))])); add("section-too-long", Buffer.concat([head, Buffer.from([0, 200, 1, 5, 97])]));
	fs.writeFileSync(folder + "/loader.txt", files.join("\n") + "\n");
}
fs.writeFileSync(folder + "/signatures.txt", lines.join("\n") + "\n");
console.log(lines.length + " signatures, " + lines.filter(l => / 1 [^ ]*$/.test(l)).length + " right, the judges differ about " + apart);
process.exit(apart ? 1 : 0);
