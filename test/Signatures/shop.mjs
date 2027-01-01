// shop.mjs KEY PLAIN OUT: OUT/shop.wasm, a module that brings a name of its own, "shop" in version 99, in front of all else. And OUT/two.wasm, the same signed with a second name behind it, as a tool signs it that leaves the first one there.
import crypto from "node:crypto"
import fs from "node:fs"
import path from "node:path"
import { section, text } from "../../tools/sign.mjs"
const [key, plain, out] = process.argv.slice(2), module = fs.readFileSync(plain), about = (name, version) => section("about", Buffer.concat([text(name), Buffer.from([version])]))
const shop = Buffer.concat([module.subarray(0, 8), about("shop", 99), module.subarray(8)]); fs.writeFileSync(path.join(out, "shop.wasm"), shop)
const rest = Buffer.concat([shop.subarray(8), about("scores", 3)]), hash = crypto.createHash("sha256").update(rest).digest(), head = Buffer.from([1, 1, 1])
const signature = Buffer.concat([Buffer.from([0, 1, 64]), crypto.sign(null, Buffer.concat([Buffer.from("wasmsig"), head, hash]), crypto.createPrivateKey(fs.readFileSync(key)))])
fs.writeFileSync(path.join(out, "two.wasm"), Buffer.concat([shop.subarray(0, 8), section("signature", Buffer.concat([head, Buffer.from([1, 1 + 32 + 1 + 1 + signature.length, 1]), hash, Buffer.from([1, signature.length]), signature])), rest]))
