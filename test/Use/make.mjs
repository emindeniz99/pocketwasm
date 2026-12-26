// make.mjs WYCHEPROOF.json MODULE.wasm OUT: what the tests of the loader read. OUT/signatures.txt: KEY SIGNATURE DATA 0|1, in hex, from RFC 8032, Wycheproof, random ones of Node, and those with one bit changed.
// Left out: keys that nobody makes by accident, where the standard allows both answers. For keys of small order it does too, but the core has to say no.
// OUT/*.wasm: the module signed well and badly.
import crypto from "node:crypto";
import fs from "node:fs";
import path from "node:path";
import { sign, publicKey, section, text } from "../../tools/sign.mjs";
const [wycheproof, file, out] = process.argv.slice(2), lines = [], hex = b => Buffer.from(b).toString("hex") || "-";
const add = (key, signature, data, good) => lines.push([hex(key), hex(signature), hex(data), good ? 1 : 0].join(" "));

for (const g of JSON.parse(fs.readFileSync(wycheproof)).testGroups) for (const t of g.tests) if (!t.flags.includes("MixedOrderPublicKey")) add(Buffer.from(g.publicKey.pk, "hex"), Buffer.from(t.sig, "hex"), Buffer.from(t.msg, "hex"), t.result === "valid");
const rfc = [["d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a", "e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25bf5f0595bbe24655141438e7a100b", ""],
	["3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c", "92a009a9f0d4cab8720e820b5f642540a2b27b5416503f8fb3762223ebdb69da085ac1e43e15996e458f3613d0f11d8c387b2eaeb4302aeeb00d291612bb0c00", "72"]];
for (const [k, s, m] of rfc) add(...[k, s, m].map(x => Buffer.from(x, "hex")), true);
for (let i = 0; i < 150; i++) {
	const { privateKey: k } = crypto.generateKeyPairSync("ed25519"), data = crypto.randomBytes(i * 3), key = Buffer.from(publicKey(k), "base64url"), s = crypto.sign(null, data, k);
	add(key, s, data, true);
	const where = [key, s, data][i % 3], bad = Buffer.from(where);
	if (bad.length) { bad[crypto.randomInt(bad.length)] ^= 1 << crypto.randomInt(8); add(...[key, s, data].map(x => x === where ? bad : x), false); }
}
fs.writeFileSync(path.join(out, "signatures.txt"), lines.join("\n") + "\n");

const { privateKey: ours } = crypto.generateKeyPairSync("ed25519"), { privateKey: other } = crypto.generateKeyPairSync("ed25519"), module = fs.readFileSync(file), good = sign(ours, "plugin", "5", module);
const write = (name, b) => fs.writeFileSync(path.join(out, name + ".wasm"), b);
fs.writeFileSync(path.join(out, "key.txt"), Buffer.from(publicKey(ours), "base64url").toString("base64"));
write("good", good);
// A function that gives nothing where its type says a number.
write("wrong", sign(ours, "wrong", "1", Buffer.from("0061736d010000000105016000017f03020100" + "0a040102000b", "hex")));
write("unsigned", module);
write("other-key", sign(other, "plugin", "5", module));
write("other-name", sign(ours, "another", "5", module));
write("signed-twice", sign(ours, "plugin", "6", good));
const changed = Buffer.from(good); changed[good.length >> 1] ^= 1; write("changed", changed);
write("longer", Buffer.concat([good, section("more", text("x"))]));
write("shorter", good.subarray(0, good.length - 1));
// The signature of a file and then other content before it.
write("moved", Buffer.concat([good.subarray(0, good.length - 84), section("more", text("x")), good.subarray(good.length - 84)]));
// A signature as tool-conventions wants it, in front, is not one of ours. Signing takes it away, because it would be wrong for the new bytes.
const theirs = Buffer.concat([module.subarray(0, 8), section("signature", Buffer.alloc(80, 1)), module.subarray(8)]); write("theirs", theirs);
if (!sign(ours, "plugin", "5", theirs).equals(good)) throw new Error("sign.mjs leaves the signature of somebody else");
