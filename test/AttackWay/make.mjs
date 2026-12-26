// make.mjs CORE OUT: what a team puts on its server: the event "gift" of the template message with NAME.json, as the panel and approve.mjs write it, signed files of several versions, and small plugins. Then what node can judge itself: node.txt.
import { execFileSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
const [, , core, out] = process.argv, at = (...p) => path.join(core, ...p), load = (...p) => import(pathToFileURL(at(...p)))
const { build } = await load('tools/scripts/compile.mjs'), { bundle } = await load('tools/scripts/disk.mjs'), { uses, given } = await load('tools/scripts/settings.mjs')
const tool = await load('tools/sign.mjs'), page = await load('tools/scripts/panel/page/sign.js')
const put = (name, bytes) => fs.writeFileSync(path.join(out, name), bytes), hash = (b) => crypto.createHash('sha256').update(b).digest('hex')
const { privateKey } = crypto.generateKeyPairSync('ed25519'), pem = privateKey.export({ format: 'pem', type: 'pkcs8' })
put('key.pem', pem); put('key.txt', Buffer.from(tool.publicKey(privateKey), 'base64url').toString('base64'))

const got = bundle(at('samples/scripts/templates/message.ts'), at('samples/scripts/game.d.ts')), wasm = Buffer.from(build(got).wasm)
const settings = { text: 'A gift for you', buttons: ['Take it'], gift: [{ kind: 'gem', count: 5 }], once: true, minimumLevel: 1 }
const about = (file, version, more = {}) => JSON.stringify({ name: 'gift', version, begins: null, ends: null, module: { file: `gift.${version}.wasm`, bytes: file.length, sha256: hash(file), signed: false }, ...uses(got.functions), ...given(got.functions, settings), ...more }, null, 2)
put('gift.wasm', wasm); put('gift.json', about(wasm, 1))
for (const version of [1, 2, 3]) { const s = Buffer.from(tool.sign(privateKey, 'gift', String(version), wasm)); put(`gift.${version}.signed.wasm`, s); put(`gift.${version}.signed.json`, about(s, version)) }
// Plugins that say who they are.
for (const [name, n] of [['one', 1], ['two', 2], ['evil', 666]]) {
  put(name + '.wat', `(module (memory (export "memory") 1) (func (export "who") (result i32) (i32.add (i32.const ${n}) (i32.load (i32.const 16)))))`)
  execFileSync('wasm-tools', ['parse', path.join(out, name + '.wat'), '-o', path.join(out, name + '.wasm')])
  for (const version of [1, 2]) put(`${name}.${version}.wasm`, tool.about('plugin', String(version), fs.readFileSync(path.join(out, name + '.wasm'))))
  for (const version of [1, 2]) put(`${name}.${version}.signed.wasm`, tool.sign(privateKey, 'plugin', String(version), fs.readFileSync(path.join(out, name + '.wasm'))))
}

const lines = [], same = (name, is, want, what = '') => lines.push([name, is === want ? 'good' : 'bad', String(what || is).replace(/\s+/g, ' ')].join('\t'))
// approve.mjs writes files without a signature. Who signs one of them afterwards, as the README says, changes its bytes.
const signedLater = tool.sign(privateKey, 'gift', '1', wasm)
same('a file that is signed after approve.mjs fits its NAME.json', hash(signedLater), JSON.parse(about(wasm, 1)).module.sha256, 'another SHA-256: LiveEvent refuses the file, and approve.mjs takes no key')
// The page signs with code of its own.
let alike = 0
const odd = [wasm, fs.readFileSync(path.join(out, 'one.wasm')), signedLater, Buffer.concat([fs.readFileSync(path.join(out, 'one.wasm')), Buffer.from([0, 6, 5, 97, 98, 111, 117, 116])])]
for (const file of odd) for (const [name, version] of [['a', 0], ['gift-2', 127], ['x'.repeat(130), 128], ['a', 999999999]]) if (Buffer.compare(Buffer.from(await page.sign(pem, name, version, new Uint8Array(file))), tool.sign(privateKey, name, String(version), Buffer.from(file))) === 0) alike++
same('the panel signs as tools/sign.mjs does', alike, odd.length * 4)
// Modules of strangers that a team signs: sections named about, long forms of numbers, sizes that lie.
let state = 7
const next = (n) => { state = (Math.imul(state, 1103515245) + 12345) >>> 0; return Math.floor(state / 65536) % n }
const long = (n, more) => { const r = []; for (let i = 0; i < 5 && (n > 127 || i < more); i++) { r.push(n & 127 | 128); n >>>= 7 } r.push(n & 127); return Buffer.from(r) }
const tricky = []
for (let i = 0; i < 1500; i++) {
  const parts = [Buffer.from([0, 97, 115, 109, 1, 0, 0, 0])]
  for (let k = 1 + next(4); k > 0; k--) {
    const name = Buffer.from(['about', 'signature', 'signature.ed25519', 'abou', 'about\0', 'producers', 'About'][next(7)]), body = Buffer.concat([long(name.length, next(3) ? 0 : next(5)), name, next(2) ? Buffer.concat([Buffer.from([4]), Buffer.from('evil'), Buffer.from([next(100)])]) : crypto.randomBytes(next(20))])
    parts.push(Buffer.from([next(12) ? 0 : 128]), long(body.length + (next(8) ? 0 : next(9) - 4), next(3) ? 0 : next(5)), body)
  }
  let signed
  try { signed = tool.sign(privateKey, 'mine', '5', Buffer.concat(parts)) } catch { continue }
  tricky.push(signed)
}
put('tricky.bin', Buffer.concat(tricky.flatMap(b => { const n = Buffer.alloc(4); n.writeInt32LE(b.length); return [n, b] })))
put('node.txt', lines.join('\n') + '\n')
