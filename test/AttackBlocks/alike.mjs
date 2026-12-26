// alike.mjs PREVIEW RULES HOST OUT SEED: random calls of version 2 for the preview of the panel, with what it says: four lines for each, the name, the arguments, ok or why not, and the view as TestGame writes it.
import fs from 'node:fs'
import { pathToFileURL } from 'node:url'
const [, , preview, rulesFile, host, out, seed] = process.argv
const { game } = await import(pathToFileURL(preview)), { read } = await import(pathToFileURL(rulesFile)), rules = read(fs.readFileSync(host, 'utf8'))
let state = Number(seed) || 1
const next = (n) => { state = (Math.imul(state, 1103515245) + 12345) >>> 0; return Math.floor(state / 65536) % n }, pick = (all) => all[next(all.length)]
const ids = ['a', 'b', 'c', 'd', 'e'], odd = ['close', 'A', 'x y', '', 'ü', 'a'.repeat(61)]
const id = () => next(25) === 0 ? pick(odd) : pick(ids)
const part = (change) => {
  const p = { kind: next(40) === 0 ? pick(['video', '', 'gone', 'Text']) : change && next(5) === 0 ? 'gone' : pick(['column', 'row', 'scroll', 'tabs', 'text', 'button', 'bar', 'field', 'clock', 'column', 'row']) }
  if (next(3) > 0) p.id = id()
  if (next(3) === 0) p.in = id()
  if (next(2) === 0) p.text = next(30) === 0 ? 'x'.repeat(pick([200, 201, 1000, 1001])) : 't' + next(9)
  if (next(4) === 0) p.value = pick([0, 1, 0.5, 2, -1, 1e300])
  if (next(8) === 0) p.style = pick(['title', 'quiet', 'nobody'])
  return p
}
const line = (p, all) => {
  let r = p.kind
  for (const one of [p.id, p.text, p.style]) if (one) r += ' ' + one
  // The game gives a bar from 0 to 1. A clock counts, so its number is left out by neither: 0 ms pass.
  if (p.kind === 'bar') r += ' ' + Math.min(Math.max(p.value ?? 0, 0), 1)
  if (p.kind === 'clock') r += ' ' + Math.min(Math.max(p.value ?? 0, 0), 366 * 86400)
  if (p.kind === 'tabs') r += ' ' + ((p.value ?? 0) === 1e300 ? '1E+300' : p.value ?? 0)
  const inner = all.filter(o => p.id && o.in === p.id)
  return inner.length ? r + '(' + inner.map(o => line(o, all)).join(', ') + ')' : r
}
const lines = [], write = (...a) => lines.push(...a)
for (let round = 0; round < 1200; round++) {
  let view = null
  const { functions } = game({ name: 'A', level: 1, coins: 1000, bought: [], things: [], saved: null, rewards: [], settings: {}, id: 'p' }, (what, v) => { if (what === 'view') view = v }, () => { }, rules)
  write('new', '[]', 'ok', '')
  for (let step = 0; step < 6; step++) {
    const name = pick(['showView', 'changeView', 'changeView', 'changeView', 'hideView', 'track', 'group', 'openScreen']), many = next(20) === 0 ? 70 : 6
    const a = name === 'hideView' ? [] : name.endsWith('View') ? [Array.from({ length: 1 + next(many) }, () => part(name === 'changeView'))]
      : name === 'track' ? [pick(['a', 'done', 'Level Done', 'level_done', 'level.done', '']), Array.from({ length: next(12) }, () => ({ ...(next(20) ? { name: pick(['a', 'group', 'Group', 'x y']) } : {}), text: 'x'.repeat(pick([1, 5, 100, 101])), number: next(9) }))]
      : name === 'group' ? [pick(['a', 'Big Test', 'price-1', '']), pick([2, 4, 100, 101, 0, 1.5, -1])]
      : [pick(['levels', 'Shop', 'shop', 'main menu']), pick([null, 'a', 'x'.repeat(1001)])]
    let says = 'ok'
    try { functions[name](...JSON.parse(JSON.stringify(a))) } catch (e) { says = e.message.replace(/\n/g, ' ') }
    const top = view?.filter(p => !p.in) ?? []
    write(name, JSON.stringify(a), says, view === null ? 'null' : 'column' + (top.length ? '(' + top.map(p => line(p, view)).join(', ') + ')' : ''))
  }
}
fs.writeFileSync(out, lines.join('\n') + '\n')
