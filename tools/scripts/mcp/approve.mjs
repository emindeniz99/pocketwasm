#!/usr/bin/env node
// approve.mjs EVENTS NAME [--begins 2027-01-01T18:00:00Z] [--ends ..] [--game FOLDER]: shows a person what an event is, checks it again, and gives it to the game when the person types its name. It asks at a terminal only.
import path from 'node:path'
import readline from 'node:readline/promises'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { mistakes } from '../settings.mjs'
import { events } from './events.mjs'

const { values, positionals } = parseArgs({ allowPositionals: true, options: { begins: { type: 'string' }, ends: { type: 'string' }, game: { type: 'string', default: fileURLToPath(new URL('../../../samples/scripts', import.meta.url)) } } })
const stop = (why, code = 1) => { console.error(why); process.exit(code) }
if (positionals.length !== 2) stop('approve.mjs EVENTS NAME [--begins 2027-01-01T18:00:00Z] [--ends ..] [--game FOLDER]', 2)
if (!process.stdin.isTTY || !process.stdout.isTTY) stop('a person has to say yes at a terminal')
const { begins = null, ends = null } = values
for (const [k, v] of [['begins', begins], ['ends', ends]]) if (v !== null) { const wrong = mistakes({ type: 'string', format: 'date-time' }, v, k); if (wrong.length) stop(wrong[0]) }
if (begins && ends && begins >= ends) stop('the event ends before it begins')

// What an author wrote could hold signs that hide a line or steer the terminal.
const plain = (s) => String(s).replace(/[^\P{C}\n\t]/gu, c => `\\u{${c.codePointAt(0).toString(16)}}`)
const name = positionals[1], all = events(path.resolve(positionals[0]), path.resolve(values.game))
try {
  const d = all.draft(name), before = all.live(name)
  console.log(d.template ? `${name}: the template ${plain(d.template)} with\n${plain(JSON.stringify(d.settings, null, 2))}` : `${name}: a script of its own\n\n${plain(d.script)}\nstart gets ${plain(JSON.stringify(d.settings))}`)
  const r = await all.check(d)
  console.log('\n' + plain(r.lines.join('\n')))
  if (!r.good) stop('Not good: nothing is saved.')
  console.log(`\nIt can call: ${r.functions.join(', ')}\nThe game has ${before ? `version ${before.version} of it now, and gets ${before.version + 1}` : 'no event with this name'}.\nBegins ${begins ?? 'at once'}, ends ${ends ?? 'when somebody takes it away'}.`)
  const ask = readline.createInterface({ input: process.stdin, output: process.stdout }), said = await ask.question(`Type ${name} to give it to the game: `)
  ask.close()
  if (said.trim() !== name) stop('Nothing is saved.')
  const about = all.publish(name, d, r, begins, ends)
  console.log(`Saved live/${name}.json and live/${about.module.file}.`)
} catch (e) { stop(plain(e?.message ?? e)) }
