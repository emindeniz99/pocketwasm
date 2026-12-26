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
const { order } = await load('tools/scripts/order.mjs')
const about = (file, version, more = {}) => order({ name: 'gift', version, serial: version, game: 'game', module: { file: `gift.${version}.wasm`, bytes: file.length, sha256: hash(file), signed: false }, ...uses(got.functions), ...given(got.functions, settings), ...more })
put('gift.wasm', wasm); put('gift.json', about(wasm, 1))
// The orders of the team, signed: NAME of the file, what is in it.
const signed = (name, text, key = privateKey) => put(`order.${name}.json`, tool.signOrder(key, text))
// Another module, so that a phone can tell versions apart: a section more.
const second = Buffer.concat([wasm, Buffer.from([0, 2, 1, 120])]); put('gift.2.wasm', second)
signed('1', about(wasm, 1)); signed('2', about(second, 2)); signed('back', about(wasm, 1, { serial: 3 }))
signed('over', about(wasm, 1, { begins: '2025-12-20T00:00:00Z', ends: '2025-12-27T00:00:00Z' })); signed('other-game', about(wasm, 1, { game: 'other' })); signed('test-channel', about(wasm, 1, { channel: 'test' }));
signed('few', about(wasm, 1, { gifts: [{ kind: 'gem', count: 3 }] })); signed('none', about(wasm, 1, { giftsInDay: 0 })); signed('exact', about(wasm, 1, { gifts: [{ kind: 'gem', count: 5 }], giftsInDay: 1 })); signed('more', about(wasm, 1, { gifts: [{ kind: 'gem', count: 1000000 }], start: JSON.stringify({ ...settings, gift: [{ kind: 'gem', count: 1000 }] }) }))
signed('other-key', about(wasm, 1), crypto.generateKeyPairSync('ed25519').privateKey)
// Plugins that say who they are.
for (const [name, n] of [['one', 1], ['two', 2], ['evil', 666]]) {
  put(name + '.wat', `(module (memory (export "memory") 1) (func (export "who") (result i32) (i32.add (i32.const ${n}) (i32.load (i32.const 16)))))`)
  execFileSync('wasm-tools', ['parse', path.join(out, name + '.wat'), '-o', path.join(out, name + '.wasm')])
  for (const version of [1, 2]) put(`${name}.${version}.wasm`, tool.about('plugin', String(version), fs.readFileSync(path.join(out, name + '.wasm'))))
  for (const version of [1, 2]) put(`${name}.${version}.signed.wasm`, tool.sign(privateKey, 'plugin', String(version), fs.readFileSync(path.join(out, name + '.wasm'))))
}

const lines = [], same = (name, is, want, what = '') => lines.push([name, is === want ? 'good' : 'bad', String(what || is).replace(/\s+/g, ' ')].join('\t'))
// What approve.mjs gives, signed at once and signed later by somebody else, for a module that nobody changes any more.
const root = path.join(out, 'events'), { events } = await load('tools/scripts/mcp/events.mjs'), all = events(root, at('samples/scripts')), what = { wasm, functions: [], optional: [], start: {} }, text = (...p) => fs.readFileSync(path.join(root, ...p), 'utf8')
const fits = (json) => { const o = JSON.parse(json), body = json.slice(0, json.length - 110); return hash(fs.readFileSync(path.join(root, 'live', o.module.file))) === o.module.sha256 && crypto.verify(null, Buffer.from(body), crypto.createPublicKey(privateKey), Buffer.from(o.signature, 'base64')) }
all.publish('now', { script: '' }, what, null, null, { key: privateKey }); same('an event that approve.mjs signs', fits(text('live', 'now.json')), true)
all.publish('later', { script: '' }, what, null, null, { toSign: true }); same('nothing is live before somebody signs', fs.existsSync(path.join(root, 'live', 'later.json')), false)
// A person at a terminal says yes: python's pty makes one.
execFileSync('python3', ['-c', 'import os,pty,sys\nsent=[0]\ndef read(fd):\n    b=os.read(fd,65536)\n    if b"to sign it" in b and not sent[0]:\n        sent[0]=1; os.write(fd,b"later\\n")\n    return b\nsys.exit(os.waitstatus_to_exitcode(pty.spawn(sys.argv[1:],read,lambda fd: b"")))', process.execPath, at('tools/sign.mjs'), 'order', path.join(out, 'key.pem'), path.join(root, 'to-sign', 'later.json'), path.join(root, 'live', 'later.json')]); same('a file that is signed after approve.mjs fits its NAME.json', fits(text('live', 'later.json')), true)
all.publish('now', { script: '' }, what, null, null, { key: privateKey }); all.again(all.ordered('now', 1), null, null, { key: privateKey }); { const o = JSON.parse(text('live', 'now.json')); same('version 1 again under a new number', `${o.version} ${o.serial} ${fits(text('live', 'now.json'))}`, '1 3 true') }
const signedLater = tool.sign(privateKey, 'gift', '1', wasm)
// The page signs with code of its own.
let alike = 0
const odd = [wasm, fs.readFileSync(path.join(out, 'one.wasm')), signedLater, Buffer.concat([fs.readFileSync(path.join(out, 'one.wasm')), Buffer.from([0, 6, 5, 97, 98, 111, 117, 116])])]
for (const file of odd) for (const [name, version] of [['a', 0], ['gift-2', 127], ['x'.repeat(130), 128], ['a', 999999999]]) if (Buffer.compare(Buffer.from(await page.sign(pem, name, version, new Uint8Array(file))), tool.sign(privateKey, name, String(version), Buffer.from(file))) === 0) alike++
same('the panel signs as tools/sign.mjs does', alike, odd.length * 4)
for (const more of [{}, { start: 'Ayşe \u2028 🎁 }\n}\n' }]) same('the panel signs orders as tools/sign.mjs does' + (more.start ? ', with strange texts' : ''), await page.signOrder(pem, about(wasm, 1, more)) === tool.signOrder(privateKey, about(wasm, 1, more)), true)
same('an order that is signed again has one signature', tool.signOrder(privateKey, tool.signOrder(privateKey, about(wasm, 1))) === tool.signOrder(privateKey, about(wasm, 1)), true)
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
