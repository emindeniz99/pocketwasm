#!/usr/bin/env node
// approve.mjs EVENTS NAME [--begins 2027-01-01T18:00:00Z] [--ends ..] [--gifts "5 gem, 100 gold"] [--times 1] [--channel store] [--key KEY.pem | --to-sign] [--again VERSION | --stop] [--game FOLDER]
// Shows a person what an event is, checks it again, and gives it to the game when the person types its name. It asks at a terminal only.
// --gifts and --times: the most that the event may give at a time, and how often in a day. --key signs the order as the last step; --to-sign leaves it in EVENTS/to-sign for a person who has the key. --again: an older version once more. --stop: takes the event back, by an order whose end is now.
import crypto from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import readline from 'node:readline/promises'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { gifts, times } from '../order.mjs'
import { mistakes } from '../settings.mjs'
import { events } from './events.mjs'
import { listed, plain } from './plain.mjs'

const text = { type: 'string' }, { values, positionals } = parseArgs({ allowPositionals: true, options: { begins: text, ends: text, gifts: text, times: text, channel: { type: 'string', default: 'store' }, key: text, 'to-sign': { type: 'boolean' }, again: text, stop: { type: 'boolean' }, game: { type: 'string', default: fileURLToPath(new URL('../../../samples/scripts', import.meta.url)) } } })
const stop = (why, code = 1) => { console.error(why); process.exit(code) }
if (positionals.length !== 2) stop(fs.readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\n')[1].slice(3), 2)
if (!process.stdin.isTTY || !process.stdout.isTTY) stop('a person has to say yes at a terminal')
const { begins = null, ends = null, channel, 'to-sign': toSign } = values
for (const [k, v] of [['begins', begins], ['ends', ends]]) if (v !== null) { const wrong = mistakes({ type: 'string', format: 'date-time' }, v, k); if (wrong.length) stop(wrong[0]) }
if (begins && ends && begins >= ends) stop('the event ends before it begins')
if (values.key && toSign) stop('--key signs now, and --to-sign later: take one')

const name = positionals[1], all = events(path.resolve(positionals[0]), path.resolve(values.game))
try {
  // Read before anybody answers: a wrong file is no reason to begin again.
  const key = values.key ? crypto.createPrivateKey(fs.readFileSync(values.key)) : undefined, most = gifts(values.gifts ?? '', all.rules), inDay = times(values.times, all.rules)
  const before = all.live(name, key), how = { channel, gifts: most.length ? most : undefined, giftsInDay: inDay, key, toSign }
  if (before?.signature && !key && !toSign) stop('Players have a signed order, and phones with a key take no other one: add --key KEY.pem or --to-sign.')
  const table = (o) => `${(o.gifts ?? Object.entries(all.rules.MostOfKind).map(([kind, count]) => ({ kind, count }))).map(g => `${g.count} ${g.kind}`).join(', ')} at a time, ${o.giftsInDay ?? all.rules.RewardsInDay} times a day`
  const agrees = async (question) => {
    const ask = readline.createInterface({ input: process.stdin, output: process.stdout }), said = await ask.question(`Type ${name} to ${question}: `)
    ask.close()
    if (said.trim() !== name) stop('Nothing is saved.')
  }, sign = `  node tools/sign.mjs order KEY.pem ${path.join(positionals[0], 'to-sign', name + '.json')} ${path.join(positionals[0], 'live', name + '.json')}`
  if (values.stop) {
    if (!before) stop(`live/ has no event ${name}`)
    if (Object.keys(values).some(k => !['stop', 'key', 'to-sign', 'game', 'channel'].includes(k))) stop('--stop takes only --key or --to-sign beside it')
    console.log(plain(`Players have version ${before.version} of ${name}, by order number ${before.serial ?? before.version}. The new order is the same with an end that is now. No game begins the event after it, and an open one that looks for orders ends it.`))
    await agrees('take it back')
    const o = all.stop(name, new Date().toISOString().slice(0, 19) + 'Z', how)
    console.log(toSign ? `Saved to-sign/${name}.json, number ${o.serial}. It counts when somebody signs it:\n${sign}` : `Saved live/${name}.json, number ${o.serial}. Put it on your server now.`)
    process.exit(0)
  }
  let d, r, last
  if (values.again !== undefined) {
    if (values.gifts !== undefined || values.times !== undefined) stop('--again keeps the gifts of that time')
    last = all.ordered(name, +values.again, how)
    console.log(`${name}: version ${last.version} again, as it was. The source is in archive/${name}.${last.version}.source.json.\n\nstart gets\n${listed(last.start ?? 'nothing')}`)
  } else {
    d = all.draft(name)
    console.log(d.template ? `${name}: the template ${plain(d.template)} with\n${listed(JSON.stringify(d.settings, null, 2))}` : `${name}: a script of its own\n${listed(d.script)}\n\nIts tests:\n${listed(d.tests ?? '')}\n\nstart gets\n${listed(d.settings === null ? 'nothing' : JSON.stringify(d.settings, null, 2))}`)
    r = await all.check(d, how.gifts)
    console.log('\nThe check says:\n' + listed(r.lines.join('\n')))
    if (!r.good) stop('Not good: nothing is saved.')
    // Last, so that nothing which somebody wrote stands below it.
    if (d.script) console.log(`\nThe script has ${d.script.split('\n').length} lines, and its tests ${(d.tests ?? '').split('\n').length}. All of them stand above.`)
  }
  const next = last?.version ?? (before?.version ?? 0) + 1, serial = all.coming(name, next, key), many = all.archived(name)
  console.log(plain(`\nThe game has ${before ? `version ${before.version} of it now, and gets ${next}` : 'no event with this name'}. This is order number ${serial}.${serial > 2 * many + 100 ? ` That is far more than the ${many} that the archive has: somebody may have changed a number. No phone takes a lower one after it.` : ''} Begins ${begins ?? 'at once'}, ends ${ends ?? 'when somebody takes it away'}. For the channel ${channel}, ${key ? 'signed with your key' : toSign ? 'to be signed by somebody else' : 'not signed'}.\nIt may give ${table(last ?? how)}.\n\nIt can call: ${(last ?? r).functions?.join(', ') || 'nothing'}`))
  await agrees('give it to the game')
  const about = last ? all.again(last, begins, ends, how) : all.publish(name, d, r, begins, ends, how)
  if (!toSign) console.log(`Saved live/${name}.json, number ${about.serial}, and live/${about.module.file}.`)
  else console.log(`Saved live/${about.module.file}, and to-sign/${name}.json, number ${about.serial}. The game gets it when somebody signs it:\n${sign}`)
} catch (e) { stop(plain(e?.message ?? e)) }
