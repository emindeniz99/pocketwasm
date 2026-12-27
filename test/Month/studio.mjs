// studio.mjs CORE OUT: a month of a studio. Two people publish events from one folder, a third one has the key. Every order goes through the tools of tools/scripts, and the server gets what lies in live/ after each step.
// Writes OUT/server/N/all.json with OUT/timeline.json, which says when each of them is on the server; OUT/files with the modules; OUT/calendar.json, what the team wants, written down here and not read from the tools; and OUT/events, the folder of the team.
import { execFileSync, spawnSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
const [, , core, out] = process.argv, at = (...p) => path.join(core, ...p), load = (...p) => import(pathToFileURL(at(...p)))
const { build, bundle } = await load('tools/scripts/disk.mjs'), { uses, given } = await load('tools/scripts/settings.mjs'), { events } = await load('tools/scripts/mcp/events.mjs'), { publicKey } = await load('tools/sign.mjs')
const { privateKey } = crypto.generateKeyPairSync('ed25519'), pem = path.join(out, 'key.pem'); fs.writeFileSync(pem, privateKey.export({ format: 'pem', type: 'pkcs8' })); fs.writeFileSync(path.join(out, 'key.txt'), Buffer.from(publicKey(privateKey), 'base64url').toString('base64'))

// ---- the drafts
const templates = at('samples/scripts/templates'), first = (t) => Object.fromEntries(Object.entries(JSON.parse(fs.readFileSync(path.join(templates, t + '.schema.json'), 'utf8')).properties).map(([k, s]) => [k, s.default])), made = {}
const compile = (key, file) => { if (made[key]) return made[key]; const got = bundle(file, at('samples/scripts/game.d.ts')), b = got.modules && build(got); if (!b?.wasm) throw new Error(JSON.stringify(got.messages)); return made[key] = { got, wasm: Buffer.from(b.wasm) } }
// An event of a colleague. In the first version it asks a list that is too short for some players, after they said yes.
const own = (text) => `import { giveReward, level, showWindow } from "game"\nexport async function start(names: string[]): Promise<void> {\n  if (await showWindow({ title: "Gift", text: "A gift", picture: null, buttons: ["Take"] }) !== 0) return\n  const name = ${text}\n  giveReward("gift", [{ kind: "gem", count: name.length }])\n}\n`
fs.copyFileSync(at('samples/scripts/game.d.ts'), path.join(out, 'game.d.ts'))
const draft = ({ template, settings, script }) => {
  const file = script ? path.join(out, 'event.ts') : path.join(templates, template + '.ts')
  if (script) fs.writeFileSync(file, script)
  const { got, wasm } = compile(script ?? template, file), value = script ? settings : { ...first(template), ...settings }
  return [script ? { script } : { template }, { wasm, ...uses(got.functions), start: given(got.functions, value) }]
}

// ---- the calendar: t and the times in hours since 2027-01-01T00:00:00Z
const moment = (h) => new Date(Date.UTC(2027, 0, 1) + h * 3600000).toISOString().slice(0, 19) + 'Z', day = 24, gold = (count) => [{ kind: 'gold', count }], gem = (count) => [{ kind: 'gem', count }]
const store = 'store', test = 'test', calendar = []
/** An event as the team wants it. by: a or b; b has no key, and the third person signs some hours later. */
const plans = [
  { name: 'daily', template: 'daily', t: 0, times: 1, gifts: [{ kind: 'gold', count: 300 }, { kind: 'gem', count: 50 }], by: 'a' },
  { name: 'wheel', template: 'wheel', t: 1, times: 1, by: 'b' },
  { name: 'balloon', template: 'balloon', t: 2 * day, begins: 3 * day, ends: 28 * day, times: 2, settings: { items: gold(40) }, by: 'a' },
  { name: 'race-one', template: 'race', t: 4 * day, begins: 5 * day, ends: 8 * day, settings: { id: 'race-one', until: moment(8 * day), items: gem(41) }, by: 'a' },
  { name: 'race-two', template: 'race', t: 11 * day, begins: 12 * day, ends: 15 * day, settings: { id: 'race-two', until: moment(15 * day), items: gem(42), levels: 8 }, by: 'b' },
  { name: 'hunt', template: 'hunt', t: 5 * day, begins: 6 * day, ends: 13 * day, settings: { find: gem(2), treasure: gem(43) }, by: 'a' },
  { name: 'questions', template: 'questions', t: 2 * day, ends: 20 * day, settings: { gift: gem(9) }, by: 'b' },
  { name: 'offer-a', template: 'offer', t: 4 * day, ends: 6 * day, settings: { id: 'chest-a', items: gem(31), price: 200, laterPrice: 150 }, by: 'a' },
  { name: 'offer-b', template: 'offer', t: 10 * day, ends: 13 * day, settings: { id: 'chest-b', items: gem(32), price: 300, laterPrice: 220 }, by: 'a' },
  { name: 'offer-c', template: 'offer', t: 18 * day, ends: 21 * day, settings: { id: 'chest-c', items: gem(33), price: 250, laterPrice: 250, minutes: 5 }, by: 'b' },
  { name: 'new-year', template: 'treasure', t: 0, ends: 3 * day, settings: { id: 'new-year', items: gold(77) }, by: 'a' },
  { name: 'chest-day', template: 'treasure', t: 14 * day, begins: 15 * day, ends: 17 * day, settings: { id: 'chest-day', items: gold(78) }, by: 'b' },
  { name: 'cup', template: 'countdown', t: 18 * day, begins: 19 * day, ends: 21 * day, settings: { until: moment(20 * day) }, by: 'a' },
  { name: 'hello', template: 'message', t: 1 * day, settings: { gift: gem(4) }, by: 'a' },
  { name: 'gem-days', template: 'message', t: 7 * day, begins: 8 * day, ends: 10 * day, settings: { gift: gem(1), once: false, text: 'A gem a day' }, by: 'b' },
  // Published five days before anybody may see it.
  { name: 'secret', template: 'treasure', t: 20 * day, begins: 25 * day, ends: 27 * day, settings: { id: 'secret', items: gold(79) }, by: 'a' },
  { name: 'gift', script: own('names[level()]!'), settings: ['a', 'b'], t: 9 * day, ends: 16 * day, by: 'a' },
  // Too much, seen after three hours.
  { name: 'mistake', template: 'treasure', t: 13 * day, settings: { id: 'mistake', items: gold(1000) }, by: 'a' },
  { name: 'last-day', template: 'message', t: 29 * day, ends: 30 * day, settings: { gift: gem(3) }, by: 'b' },
  { name: 'overlap', template: 'message', t: 5 * day, ends: 9 * day, settings: { gift: gem(6) }, by: 'a' },
]
const steps = plans.map(p => ({ do: 'publish', ...p }))
steps.push(
  // Repaired a day later, by the other one.
  { do: 'publish', name: 'gift', script: own('names[level() % names.length]!'), settings: ['abc'], t: 10 * day, ends: 16 * day, by: 'b' },
  // Taken back with the key, and once without: the third person signs it half an hour later.
  { do: 'stop', name: 'offer-b', t: 11 * day, by: 'a' }, { do: 'again', version: 1, name: 'offer-b', t: 11 * day + 12, ends: 13 * day, by: 'a' },
  { do: 'stop', name: 'mistake', t: 13 * day + 3, by: 'b', signedAfter: 0.5 }, { do: 'publish', name: 'mistake', template: 'treasure', t: 14 * day, ends: 16 * day, settings: { id: 'mistake', items: gold(80) }, by: 'a' },
  // Both publish the same event within the hour, before anybody has signed the first one.
  { do: 'publish', name: 'hello', template: 'message', settings: { gift: gem(4), text: 'Hello from b' }, t: 6 * day, by: 'b', signedAfter: 2, isLate: true }, { do: 'publish', name: 'hello', template: 'message', settings: { gift: gem(4), text: 'Hello from a' }, t: 6 * day + 1, by: 'a' },
  // The daily reward gets better, and goes back to what it was.
  { do: 'publish', name: 'daily', template: 'daily', times: 1, settings: { sound: '' }, t: 16 * day, by: 'b' }, { do: 'again', version: 1, name: 'daily', t: 17 * day, by: 'a' },
  // Somebody tries an event for testers in the folder of the players.
  { do: 'publish', name: 'daily', template: 'daily', channel: test, inFolder: store, t: 17 * day + 1, by: 'a', isRefused: 'Take another folder' },
  { do: 'publish', name: 'trial', template: 'message', channel: test, settings: { gift: gem(7) }, t: 3 * day, by: 'a' })
fs.writeFileSync(path.join(out, 'calendar.json'), JSON.stringify(steps.filter(s => !s.isRefused && !s.isLate).map(({ do: act, name, template = 'own', t, begins, ends, signedAfter, by, channel = store, version = 0, settings, times = -1 }) => ({ act, name, kind: template, t: t + (by === 'b' ? signedAfter ?? 5 : 0), begins: begins ?? 0, ends: ends ?? 99999, channel, version, times, settings: JSON.stringify({ ...(template === 'own' ? { gift: settings } : template && act === 'publish' ? { ...first(template), ...settings } : {}) }) })), null, 1))

// ---- the work
const folder = { [store]: path.join(out, 'events'), [test]: path.join(out, 'events-test') }, all = Object.fromEntries(Object.entries(folder).map(([k, f]) => [k, events(f, at('samples/scripts'))])), queue = steps.map((s, i) => ({ ...s, i })), timeline = [], bad = []
fs.mkdirSync(path.join(out, 'files')); fs.mkdirSync(path.join(out, 'server'))
const show = (t, channel) => { const from = path.join(folder[channel], 'live'), n = timeline.length; if (!fs.existsSync(path.join(from, 'all.json'))) return; const text = fs.readFileSync(path.join(from, 'all.json')); fs.writeFileSync(path.join(out, 'server', n + '.json'), text); timeline.push({ t, channel, file: n + '.json' }); for (const f of fs.readdirSync(from).filter(f => f.endsWith('.wasm'))) { const to = path.join(out, 'files', channel + '.' + f); if (!fs.existsSync(to)) fs.copyFileSync(path.join(from, f), to) } }
const signs = (name, channel) => spawnSync('python3', ['-c', 'import os,pty,sys\nsay=sys.argv[1].encode()\nsent=[0]\ndef read(fd):\n    b=os.read(fd,65536)\n    if b"to sign it" in b and not sent[0]:\n        sent[0]=1; os.write(fd,say+b"\\n")\n    return b\nsys.exit(os.waitstatus_to_exitcode(pty.spawn(sys.argv[2:],read,lambda fd: b"")))', name, process.execPath, at('tools/sign.mjs'), 'order', pem, path.join(folder[channel], 'to-sign', name + '.json'), path.join(folder[channel], 'live', name + '.json')], { encoding: 'utf8', input: '' })
let turn = 1000
while (queue.length) {
  queue.sort((a, b) => a.t - b.t || a.i - b.i)
  const s = queue.shift(), channel = s.channel ?? store, team = all[s.inFolder ?? channel], how = { channel, gifts: s.gifts, giftsInDay: s.times, ...(s.by === 'b' ? { toSign: true } : { key: privateKey }) }
  const [begins, ends] = [s.begins, s.ends].map(h => h === undefined ? null : moment(h))
  try {
    if (s.do === 'sign') { const r = signs(s.name, channel); if (r.status !== 0) throw new Error(r.stdout.trim().split('\n').at(-1)) }
    else if (s.do === 'publish') team.publish(s.name, ...draft(s), begins, ends, how)
    else if (s.do === 'stop') team.stop(s.name, moment(s.t), how)
    else team.again(team.ordered(s.name, s.version, how), begins, ends, how)
    if (s.isRefused) bad.push(`${s.name}: ${s.isRefused} was not said`)
    if (s.isLate && s.do === 'sign') bad.push(`${s.name}: the older order took the place of the newer one`)
  } catch (e) { if (s.isLate && s.do === 'sign' && e.message.includes('older order')) continue; if (!s.isRefused || !e.message.includes(s.isRefused)) bad.push(`${s.do} ${s.name} at ${moment(s.t)}: ${e.message}`) }
  if (s.do !== 'sign' && s.by === 'b') queue.push({ do: 'sign', name: s.name, channel: s.channel, isLate: s.isLate, t: s.t + (s.signedAfter ?? 5), i: turn++ })
  show(s.t, channel)
}
fs.writeFileSync(path.join(out, 'timeline.json'), JSON.stringify(timeline, null, 1)); fs.writeFileSync(path.join(out, 'studio.txt'), bad.map(b => b + '\n').join(''))
console.log(`the studio: ${steps.length} steps, ${timeline.length} states of the server, ${bad.length} surprises`); for (const b of bad) console.log('  ' + b)
