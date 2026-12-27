#!/usr/bin/env node
// gather.mjs FOLDER: writes FOLDER/all.json, which has each NAME.json of that folder as text: a game with many events asks for this one file. approve.mjs and sign.mjs do it for live/ by themselves; do it by hand for files of the panel.
// An order that ended more than a week ago is left out. Until then it is there, so that open games hear of an event that was taken back.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

export function gather(folder, now = Date.now()) {
  const list = []
  for (const f of fs.readdirSync(folder).filter(f => f.endsWith('.json') && f !== 'all.json').sort()) {
    const order = fs.readFileSync(path.join(folder, f), 'utf8'), { name, ends } = JSON.parse(order)
    if (name === f.slice(0, -5) && !(Date.parse(ends) < now - 7 * 86400000)) list.push({ name, order })
  }
  const part = path.join(folder, `all.${process.pid}.part`)
  fs.writeFileSync(part, JSON.stringify({ list }, null, 1) + '\n'); fs.renameSync(part, path.join(folder, 'all.json'))
  return list.length
}

if (process.argv[1] && fs.realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) {
  if (process.argv.length !== 3) { console.error('gather.mjs FOLDER'); process.exit(2) }
  console.log(`all.json: ${gather(process.argv[2])} events`)
}
