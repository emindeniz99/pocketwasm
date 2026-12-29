#!/usr/bin/env node
// reports.mjs FILE... [--events EVENTS] [--more-than 20]: what phones said about events that failed. FILE has one report in each line, as the game sent it. EVENTS: the folder of approve.mjs, for the line of the script.
// Ends with 1 when one failure came more often than --more-than says, for an alarm. Anybody can send a report, so this is a hint and no proof.
import fs from 'node:fs'
import path from 'node:path'
import { parseArgs } from 'node:util'
import { find, grouped, opened, told } from './failures.mjs'
import { plain } from './mcp/plain.mjs'
import { isName } from './settings.mjs'

const { values, positionals } = parseArgs({ allowPositionals: true, options: { events: { type: 'string' }, 'more-than': { type: 'string', default: '0' } } }), most = Number(values['more-than'])
if (!positionals.length || !Number.isInteger(most) || most < 0) { console.error('reports.mjs FILE... [--events EVENTS] [--more-than 20]'); process.exit(2) }
const { all, wrong, groups } = grouped(positionals.map(f => fs.readFileSync(f, 'utf8')).join('\n'))
// Everything in a report comes from outside, the name of the event too.
const source = ({ name, version }) => { const file = values.events && isName(name) && Number.isInteger(version) && path.join(values.events, 'archive', `${name}.${version}.source.json`); return file && fs.existsSync(file) ? opened(fs.readFileSync(file, 'utf8')) : null }
const short = (s) => plain(String(s ?? '?').slice(0, 200)).replace(/\s+/g, ' ')
const counted = (seen, what) => { const all = Object.entries(seen).sort((a, b) => b[1] - a[1]); return all.length ? `\n  ${what}: ${all.slice(0, 3).map(([which, n]) => `${short(which)} (${n})`).join(', ')}${all.length > 3 ? `, and ${all.length - 3} more` : ''}` : '' }
for (const one of groups.slice(0, 50)) {
  const from = one.note && source(one), at = from && find(one.note, from)
  console.log(`${one.count} times: ${short(one.name)}, version ${short(one.version)}. ${short(told(one))} (${short(one.error)})${counted(one.app, 'apps')}${counted(one.phone, 'phones')}${at ? `\n  ${short(at.file)}:${at.line}  ${short(at.text.split('\n')[at.line - 1]?.trim())}` : one.note ? `\n  at ${short(one.note)}` : ''}${one.last ? `\n  its last calls, the newest report:${one.last.split('\n').slice(-8).map(x => `\n    ${short(x)}`).join('')}` : ''}`)
}
if (groups.length > 50) console.log(`and ${groups.length - 50} more kinds of failures`)
console.log(`${all} reports${wrong ? `, ${wrong} of them are none of this game` : ''}.`)
if (most && groups.some(g => g.count > most)) process.exit(1)
