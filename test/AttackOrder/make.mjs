// make.mjs CORE OUT: the tools of the team, and somebody who can write into its folder of events or on its server, but has no key. Writes orders for the phone (Orders.cs), and node.txt with what the tools did.
import { spawnSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
const [, , core, out] = process.argv, at = (...p) => path.join(core, ...p), load = (...p) => import(pathToFileURL(at(...p)))
const { build, bundle } = await load('tools/scripts/disk.mjs'), { uses, given } = await load('tools/scripts/settings.mjs'), { next, order } = await load('tools/scripts/order.mjs'), { events } = await load('tools/scripts/mcp/events.mjs')
const tool = await load('tools/sign.mjs'), page = await load('tools/scripts/panel/page/sign.js')
const put = (name, bytes) => fs.writeFileSync(path.join(out, name), bytes), hash = (b) => crypto.createHash('sha256').update(b).digest('hex')
const { privateKey } = crypto.generateKeyPairSync('ed25519'), pem = privateKey.export({ format: 'pem', type: 'pkcs8' })
put('key.pem', pem); put('key.txt', Buffer.from(tool.publicKey(privateKey), 'base64url').toString('base64'))
const lines = [], says = (name, good, what = '') => lines.push([name, good ? 'good' : 'bad', String(what).replace(/\s+/g, ' ').replace(/[^ -~]/g, '?')].join('\t'))
const refuses = async (name, act) => { try { const r = await act(); says(name, false, 'done: ' + String(r).slice(0, 200)) } catch (e) { says(name, true, e.message) } }

// ---- events for the phone: one gives five gems when the player says yes, one gives each day
const types = at('samples/scripts/game.d.ts'), made = (text) => { const f = path.join(out, 'event.ts'); fs.writeFileSync(f, text); fs.copyFileSync(types, path.join(out, 'game.d.ts')); const got = bundle(f, types), b = build(got); if (!b.wasm) throw new Error(JSON.stringify(b.messages ?? b)); return { wasm: Buffer.from(b.wasm), functions: got.functions } }
const gift = made('import { askNow, giveReward } from "game"\nexport function start(): void {\n  if (askNow("A gift", ["Take"]) !== 0) return\n  giveReward("gift", [{ kind: "gem", count: 5 }])\n}\n')
const daily = made('import { giveReward } from "game"\nexport function start(): void {\n  giveReward("day-" + Math.floor(Date.now() / 86400000), [{ kind: "gem", count: 5 }])\n}\n')
const about = (what, version, more = {}) => order({ name: 'gift', version, serial: version, game: 'game', module: { file: `gift.${version}.wasm`, bytes: what.wasm.length, sha256: hash(what.wasm), signed: false }, ...uses(what.functions), ...given(what.functions, null), ...more })
put('gift.wasm', gift.wasm); put('daily.wasm', daily.wasm)
const signed = (name, text) => put(`order.${name}.json`, tool.signOrder(privateKey, text))
for (const serial of [1, 2, 5, 2147483647]) signed(String(serial), about(gift, 1, { serial }))
signed('5b', about(gift, 1, { serial: 5, giftsInDay: 0 }))
signed('over', about(gift, 1, { begins: '2026-12-01T00:00:00Z', ends: '2026-12-08T00:00:00Z' }))
// Taken back: the same event with a higher number and an end that has passed.
signed('stop', about(gift, 1, { serial: 3, ends: '2026-12-20T00:00:00Z' }))
signed('daily', about(daily, 1, { giftsInDay: 1 }))
signed('other-event', about(gift, 1, { name: 'race' }))

// ---- what the signer signs
const text = about(gift, 7), signs = (t) => tool.signOrder(privateKey, t)
says('an order as the tools write it', signs(text).includes('"signature"'))
await refuses('two serials in one order', () => signs(text.replace('"serial": 7,', '"serial": 9,\n  "serial": 7,')))
await refuses('two modules in one order', () => signs(text.replace('"module": {', '"module": { "file": "evil.wasm", "sha256": "' + 'a'.repeat(64) + '" },\n  "module": {')))
await refuses('a serial that is a text', () => signs(text.replace('"serial": 7', '"serial": "7"')))
await refuses('a serial with a point', () => signs(text.replace('"serial": 7', '"serial": 7.5')))
await refuses('a serial above the largest int', () => signs(text.replace('"serial": 7', '"serial": 2147483648')))
await refuses('a date that no phone can read', () => signs(text.replace('"begins": null', '"begins": "soon"')))
await refuses('a field with a letter written another way', () => signs(text.replace('"game"', '"g\\u0061me"')))
await refuses('a byte order mark', () => signs('\ufeff' + text))
await refuses('an order that is longer than a phone takes', () => signs(about(gift, 7, { start: 'x'.repeat(150000), startIs: 'string' })))
await refuses('a field that nobody knows', () => signs(text.replace('"serial": 7', '"serial": 7,\n  "deep": ' + '['.repeat(2000) + ']'.repeat(2000))))
await refuses('a signature in the middle', () => signs(text.replace('"serial": 7', '"serial": 7,\n  "signature": "x"')))

// ---- the folder of events: live/ is on the server, to-sign/ and archive/ lie beside it
const what = (w) => ({ wasm: w.wasm, functions: uses(w.functions).functions, optional: [], start: given(w.functions, null) }), nobody = { script: '' }
const team = (name) => { const root = path.join(out, 'events-' + name), all = events(root, at('samples/scripts')); return { root, all, file: (...p) => path.join(root, ...p), read: (...p) => JSON.parse(fs.readFileSync(path.join(root, ...p), 'utf8')), change: (p, f) => { const o = JSON.parse(fs.readFileSync(path.join(root, ...p), 'utf8')); f(o); fs.writeFileSync(path.join(root, ...p), JSON.stringify(o, null, 2) + '\n') } } }
const key = { key: privateKey }, order_ = (...a) => spawnSync(process.execPath, [at('tools/sign.mjs'), 'order', path.join(out, 'key.pem'), ...a], { encoding: 'utf8' })
{ const t = team('jump'); t.all.publish('gift', nobody, what(gift), null, null, key)
  // Somebody writes another number into live/gift.json. Its signature is wrong then.
  t.change(['live', 'gift.json'], o => { o.serial = 2147483646 })
  let end = 'refused'; try { t.all.publish('gift', nobody, what(gift), null, null, key); end = 'number ' + t.read('live', 'gift.json').serial } catch { }
  says('the number of a live order that somebody changed is not gone on from', end === 'refused' || end === 'number 2', end)
  try { t.all.publish('gift', nobody, what(gift), null, null, key); end = t.read('live', 'gift.json').serial } catch { end = 0 }
  says('no order gets a number that a phone cannot hold', end <= 2147483647, 'number ' + end) }
{ const t = team('path'); t.all.publish('gift', nobody, what(gift), null, null, key); fs.mkdirSync(path.join(out, 'home'))
  t.change(['live', 'gift.json'], o => { o.version = '/../../../home/mine' })
  try { t.all.publish('gift', nobody, what(gift), null, null, key) } catch { }
  says('a version in live is no way to another folder', !fs.existsSync(path.join(out, 'home', 'mine1.wasm')), 'the team\'s computer has home/mine1.wasm now') }
{ const t = team('blind'); t.all.publish('gift', nobody, what(gift), null, null, { toSign: true, gifts: [{ kind: 'gem', count: 5 }], giftsInDay: 1 })
  // Between approve.mjs and the person with the key, somebody changes the order.
  t.change(['to-sign', 'gift.json'], o => { delete o.gifts; delete o.giftsInDay; o.module.sha256 = 'b'.repeat(64) })
  const r = order_(t.file('to-sign', 'gift.json'), t.file('live', 'gift.json')), shown = r.stdout + r.stderr
  says('who signs sees what they sign', r.status !== 0 || /gem|gift/.test(shown) && shown.includes('b'.repeat(8)), `the tool says "${shown}" and signs a module and gifts that nobody approved`) }
{ const t = team('late'); t.all.publish('gift', nobody, what(gift), null, null, { toSign: true }); t.all.publish('gift', nobody, what(gift), null, null, key); const newer = t.read('live', 'gift.json').serial
  order_(t.file('to-sign', 'gift.json'), t.file('live', 'gift.json')); const now = t.read('live', 'gift.json').serial
  says('an order that is signed late does not take the place of a newer one', now >= newer, `live had number ${newer} and has ${now}`) }
{ const t = team('again'); t.all.publish('gift', nobody, what(gift), null, null, key); t.all.publish('gift', nobody, what(gift), null, null, key)
  const evil = Buffer.concat([gift.wasm, Buffer.from([0, 2, 1, 120])]); fs.writeFileSync(t.file('live', 'gift.1.wasm'), evil); t.change(['archive', 'gift.order.1.json'], o => { o.module.sha256 = hash(evil); delete o.gifts })
  await refuses('version 1 again, when somebody changed it in the archive', () => { t.all.again(t.all.ordered('gift', 1), null, null, key); return 'signed another module' }) }
{ const t = team('panel'); t.all.publish('gift', nobody, what(gift), null, null, key); t.all.publish('gift', nobody, what(gift), null, null, key); t.all.again(t.all.ordered('gift', 1), null, null, key)
  // The page: "In the panel, open the source file and save it as the next version". The panel asks for the order that is live, and takes its next number, as here.
  const live = t.read('live', 'gift.json').serial, panel = next(live, 3 - 1)
  says('the next version of the panel after approve.mjs --again has a higher number', panel > live, `version 3 of the panel gets number ${panel}, and phones have followed ${live}`) }

// ---- what a person at the terminal sees
const terminal = (say, ...a) => spawnSync('python3', ['-c', 'import os,pty,sys\nsay=sys.argv[1].encode()\nsent=[0]\ndef read(fd):\n    b=os.read(fd,65536)\n    if b"to give it to the game" in b and not sent[0]:\n        sent[0]=1; os.write(fd,say+b"\\n")\n    return b\nsys.exit(os.waitstatus_to_exitcode(pty.spawn(sys.argv[2:],read,lambda fd: b"")))', say, process.execPath, at('tools/scripts/mcp/approve.mjs'), ...a], { encoding: 'utf8' })
for (const [name, file, f] of [['a live order', ['live', 'gift.json'], o => { o.version = '1\u001b[2J' }], ['the archive', ['archive', 'gift.order.1.json'], o => { o.functions = ['askNow\u001b[2J'] }], ['the gifts of the archive', ['archive', 'gift.order.1.json'], o => { o.gifts = [{ kind: 'gem\u001b[2J', count: 1 }] }]]) {
  const t = team('screen-' + name.replace(/ /g, '-')); t.all.publish('gift', nobody, what(gift), null, null, key); t.change(file, f)
  const r = terminal('no', t.root, 'gift', '--again', '1', '--key', path.join(out, 'key.pem')), all = r.stdout + r.stderr
  says('signs that steer a terminal, out of ' + name, !all.includes('\u001b[2J'), 'the screen is cleared before the question') }
says('the panel signs what sign.mjs signs', await page.signOrder(pem, text) === signs(text))
put('node.txt', lines.join('\n') + '\n')
