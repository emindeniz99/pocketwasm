#!/usr/bin/env node
// gather.mjs FOLDER [https://.../all.json]: writes FOLDER/all.json, which has each NAME.json of that folder as text: a game with many events asks for this one file. approve.mjs and sign.mjs do it for live/ by themselves; do it by hand for files of the panel.
// With the address of the all.json that players have now it writes nothing, and says what that one has and FOLDER has not: ask before each upload, for somebody else may have published meanwhile.
// An order that ended more than a week ago is left out. Until then it is there, so that open games hear of an event that was taken back.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { plain } from './mcp/plain.mjs'

const text = (folder, now) => {
  const list = []
  for (const f of fs.readdirSync(folder).filter(f => f.endsWith('.json') && f !== 'all.json').sort()) {
    const order = fs.readFileSync(path.join(folder, f), 'utf8'), { name, ends } = JSON.parse(order)
    if (name === f.slice(0, -5) && !(Date.parse(ends) < now - 7 * 86400000)) list.push({ name, order })
  }
  return JSON.stringify({ list }, null, 1) + '\n'
}

export function gather(folder, now = Date.now()) {
  const part = path.join(folder, `all.${process.pid}.part`)
  // Once more when somebody else gave an event while this one wrote.
  for (let all; (all = text(folder, now));) {
    fs.writeFileSync(part, all); fs.renameSync(part, path.join(folder, 'all.json'))
    if (text(folder, now) === all) return JSON.parse(all).list.length
  }
}

/** What the all.json at this address has and the folder has not, a line for each. */
export async function behind(folder, address) {
  const got = await fetch(address, { cache: 'no-store' })
  if (got.status === 404) return []
  if (!got.ok) throw new Error(`${address} says ${got.status}`)
  const { list = [], stop } = await got.json()
  return [...stop ? ['the server says "stop": it has ended all events'] : [], ...list.filter(({ name, order }) => {
    const file = path.join(folder, path.basename(name) + '.json'), own = fs.existsSync(file) ? fs.readFileSync(file, 'utf8') : '{}', mine = JSON.parse(own).serial ?? 0, theirs = JSON.parse(order).serial
    return mine < theirs || mine === theirs && own !== order
  }).map(({ name, order }) => `${name}: players have order ${JSON.parse(order).serial}, and this folder has ${fs.existsSync(path.join(folder, path.basename(name) + '.json')) ? 'another one with this number or an older one' : 'none'}`)]
}

if (process.argv[1] && fs.realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) {
  if (![3, 4].includes(process.argv.length)) { console.error('gather.mjs FOLDER [https://.../all.json]'); process.exit(2) }
  // No await out here: sign.mjs loads this file with require.
  if (!process.argv[3]) console.log(`all.json: ${gather(process.argv[2])} events`)
  else behind(process.argv[2], process.argv[3]).then(says => { console.log(says.map(plain).join('\n') || 'Nobody else has published: upload it.'); process.exitCode = says.length ? 1 : 0 }, e => { console.error(plain(e?.message ?? e)); process.exitCode = 2 })
}
