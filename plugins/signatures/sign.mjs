// Signs modules in the format of github.com/WebAssembly/tool-conventions, Signatures.md, for StandardSignature.cs and for other tools such as wasmsign2. Needs Node 18. Keys: tools/sign.mjs new-key.
//   node sign.mjs KEY.pem NAME VERSION IN.wasm OUT.wasm      signs with Ed25519. VERSION is a whole number that grows.
//   node sign.mjs about NAME VERSION IN.wasm OUT.wasm        only adds the name and the version, for wasmsign2 to sign
//   node sign.mjs public KEY.pem OUT                         writes the public key as wasmsign2 wants it
import crypto from "node:crypto";
import fs from "node:fs";
import { about as named, publicKey, section } from "../../tools/sign.mjs";

const u = n => { const r = []; do { r.push(n > 127 ? n & 127 | 128 : n); n >>>= 7; } while (n); return Buffer.from(r); };
const sized = b => Buffer.concat([u(b.length), b]);

function about(name, version, module) {
	if (!/^\d{1,8}$/.test(version)) throw new Error("a version is a whole number");
	// It takes out the name and the signatures that the module brings: whoever wrote it could have given it the name of another one.
	return named(name, version, module);
}

export function sign(key, name, version, module) {
	const whole = about(name, version, module), rest = whole.subarray(8), hash = crypto.createHash("sha256").update(rest).digest(), head = Buffer.from([1, 1, 1]);
	const signature = Buffer.concat([u(0), Buffer.from([1]), sized(crypto.sign(null, Buffer.concat([Buffer.from("wasmsig"), head, hash]), key))]);
	// The text of the format does not say that each set of hashes and each signature has its length in front. wasmsign2 0.3.1 writes it so.
	return Buffer.concat([whole.subarray(0, 8), section("signature", Buffer.concat([head, u(1), sized(Buffer.concat([u(1), hash, u(1), sized(signature)]))])), rest]);
}

const a = process.argv.slice(2);
if (a[0] === "public" && a.length === 3) fs.writeFileSync(a[2], Buffer.concat([Buffer.from([1]), Buffer.from(publicKey(crypto.createPrivateKey(fs.readFileSync(a[1]))), "base64url")]));
else if (a[0] === "about" && a.length === 5) fs.writeFileSync(a[4], about(a[1], a[2], fs.readFileSync(a[3])));
else if (a.length === 5) fs.writeFileSync(a[4], sign(crypto.createPrivateKey(fs.readFileSync(a[0])), a[1], a[2], fs.readFileSync(a[3])));
else if (a.length) { console.error("node sign.mjs KEY.pem NAME VERSION IN.wasm OUT.wasm | about NAME VERSION IN.wasm OUT.wasm | public KEY.pem OUT"); process.exit(2); }
