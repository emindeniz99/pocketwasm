// Signs modules for the class Loader. Needs Node 18.
//   node tools/sign.mjs new-key KEY.pem                                  makes a key and prints the public half for the game. Keep the file secret and out of the repository.
//   node tools/sign.mjs public KEY.pem                                   prints the public half
//   node tools/sign.mjs KEY.pem NAME VERSION IN.wasm OUT.wasm            signs. VERSION is a whole number that grows.
//   node tools/sign.mjs about NAME VERSION IN.wasm OUT.wasm              only writes the name and the version into the file, without a key: a phone sees with them that a server still has an old file. It protects against nobody.
//   node tools/sign.mjs order KEY.pem NAME.json [OUT.json]               signs the order of an event, which tools/scripts writes. It names the SHA-256 of the module, so this one signature is for both.
import crypto from "node:crypto";
import fs from "node:fs";
import { fileURLToPath } from "node:url";

const u = n => { const r = []; do { r.push(n > 127 ? n & 127 | 128 : n); n >>>= 7; } while (n); return Buffer.from(r); };
const text = s => Buffer.concat([u(Buffer.byteLength(s)), Buffer.from(s)]);
const section = (name, content) => { const body = Buffer.concat([text(name), content]); return Buffer.concat([Buffer.from([0]), u(body.length), body]); };
const publicKey = key => crypto.createPublicKey(key).export({ format: "jwk" }).x;
const print = key => { const b = Buffer.from(publicKey(key), "base64url"); console.log("base64: " + b.toString("base64") + "\nC#: new byte[] { " + [...b].join(", ") + " }"); };

// The sections of a module: [id, name of a custom one, start, end].
function sections(b) {
	if (b.readUInt32LE(0) !== 0x6D736100 || b.readUInt32LE(4) !== 1) throw new Error("no WebAssembly module of version 1");
	const r = [];
	let p = 8;
	const number = () => { let n = 0, s = 0, x; do { x = b[p++]; n += (x & 127) * 2 ** s; s += 7; } while (x > 127); return n; };
	while (p < b.length) { const start = p, id = b[p++], size = number(), body = p; let name = ""; if (id === 0) { const l = number(); name = b.toString("utf8", p, p + l); } p = body + size; r.push([id, name, start, p]); }
	return r;
}

function about(name, version, module) {
	if (!/^[a-z0-9-]+$/.test(name)) throw new Error("a name has small letters, digits and -");
	if (!/^\d{1,9}$/.test(version)) throw new Error("a version is a whole number");
	// "signature" is the section of tool-conventions, for all bytes behind it: with ours at the end it would be wrong.
	const kept = sections(module).filter(([id, n]) => !(id === 0 && (n === "about" || n === "signature" || n === "signature.ed25519"))).map(([, , from, to]) => module.subarray(from, to));
	return Buffer.concat([module.subarray(0, 8), ...kept, section("about", Buffer.concat([text(name), u(Number(version))]))]);
}

function sign(key, name, version, module) {
	const body = about(name, version, module);
	return Buffer.concat([body, section("signature.ed25519", crypto.sign(null, body, key))]);
}

// The signature is the last field, always in this form, and is for each byte in front of it: EventOrder.cs compares bytes and reads no JSON.
function signOrder(key, text) {
	const body = JSON.parse(text);
	if (typeof body?.name !== "string" || !(body.serial > 0) || !/^[a-f0-9]{64}$/.test(body.module?.sha256)) throw new Error("no order of an event: NAME.json with name, serial and the SHA-256 of the module");
	if (!body.game || !body.channel) throw new Error('the order says no game or no channel: write "game" into apps.json beside game.d.ts');
	const before = text.replace(/,\n  "signature": "[A-Za-z0-9+/=]*"\n\}\n$/, "\n}\n").replace(/\s*\}\s*$/, "");
	if ("signature" in JSON.parse(before + "}")) throw new Error("the order has a signature in another place");
	return `${before},\n  "signature": "${crypto.sign(null, Buffer.from(before), key).toString("base64")}"\n}\n`;
}

export { sign, signOrder, about, publicKey, section, text };
if (process.argv[1] && fs.realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) {
	const a = process.argv.slice(2);
	if (a[0] === "new-key" && a.length === 2) {
		const { privateKey } = crypto.generateKeyPairSync("ed25519");
		fs.writeFileSync(a[1], privateKey.export({ format: "pem", type: "pkcs8" }), { mode: 0o600, flag: "wx" });
		print(privateKey);
	} else if (a[0] === "public" && a.length === 2) print(crypto.createPrivateKey(fs.readFileSync(a[1])));
	else if (a[0] === "order" && (a.length === 3 || a.length === 4)) fs.writeFileSync(a[3] ?? a[2], signOrder(crypto.createPrivateKey(fs.readFileSync(a[1])), fs.readFileSync(a[2], "utf8")));
	else if (a[0] === "about" && a.length === 5) fs.writeFileSync(a[4], about(a[1], a[2], fs.readFileSync(a[3])));
	else if (a.length === 5) fs.writeFileSync(a[4], sign(crypto.createPrivateKey(fs.readFileSync(a[0])), a[1], a[2], fs.readFileSync(a[3])));
	else { console.error("node tools/sign.mjs new-key KEY.pem | public KEY.pem | order KEY.pem NAME.json [OUT.json] | about NAME VERSION IN.wasm OUT.wasm | KEY.pem NAME VERSION IN.wasm OUT.wasm"); process.exit(2); }
}
