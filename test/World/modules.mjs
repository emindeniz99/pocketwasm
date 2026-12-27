// modules.mjs CORE OUT: the events of the simulated studio, made once with the real tools. OUT/NAME.wasm, and OUT/events.json with what an order says of each: its functions, and what its function start gets.
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
const [, , core, out] = process.argv, at = (...p) => path.join(core, ...p), load = (...p) => import(pathToFileURL(at(...p)))
const { build, bundle } = await load('tools/scripts/disk.mjs'), { uses } = await load('tools/scripts/settings.mjs')
const templates = at('samples/scripts/templates'), first = (t) => Object.fromEntries(Object.entries(JSON.parse(fs.readFileSync(path.join(templates, t + '.schema.json'), 'utf8')).properties).map(([k, s]) => [k, s.default]))
const settings = 'interface Settings { id: string; title: string; items: Item[] }', head = (more = '') => `import { giveReward, showWindow${more}, type Item } from "game"\n${settings}\n`
// Scripts of the team itself. Two of them are wrong, each in another way.
const own = {
  // How often the player came. The second version keeps more, and leaves alone what a third one would keep.
  'notes-1': `import { save, saved, showBadge } from "game"\n${settings.replace('items: Item[]', 'items: unknown')}\nexport function start(s: Settings): void {\n  const text = saved(), kept = text === null ? { form: 1, starts: 0 } : JSON.parse(text) as { form: number; starts: number }\n  if (kept.form > 1) return\n  kept.starts++\n  save(JSON.stringify(kept))\n  showBadge(s.title, null)\n}\n`,
  'notes-2': `import { save, saved, showBadge } from "game"\n${settings.replace('items: Item[]', 'items: unknown')}\nexport function start(s: Settings): void {\n  const text = saved(), kept = text === null ? { form: 2, starts: 0, names: ["a"] } : JSON.parse(text) as { form: number; starts: number; names?: string[] }\n  kept.form = 2\n  kept.starts++\n  kept.names = kept.names ?? ["b"]\n  save(JSON.stringify(kept))\n  showBadge(s.title, null)\n}\n`,
  // It fails after the yes, for the list is too short.
  short: `${head()}export async function start(s: Settings): Promise<void> {\n  if (await showWindow({ title: s.title, text: "A gift", picture: null, buttons: ["Take"] }) !== 0) return\n  giveReward("gift", [{ kind: s.items[7]!.kind, count: 1 }])\n}\n`,
  // It gives more than the game allows.
  greedy: `${head()}export async function start(s: Settings): Promise<void> {\n  if (await showWindow({ title: s.title, text: "Much", picture: null, buttons: ["Take"] }) !== 0) return\n  giveReward("much", [{ kind: "gold", count: 1000000 }])\n}\n`,
}
const all = {}
const make = (name, file, start) => {
  const got = bundle(file, at('samples/scripts/game.d.ts')), made = got.modules && build(got)
  if (!made?.wasm) throw new Error(name + ': ' + JSON.stringify(got.messages))
  fs.writeFileSync(path.join(out, name + '.wasm'), Buffer.from(made.wasm)); all[name] = { ...uses(got.functions), start }
}
for (const t of ['daily', 'treasure', 'offer', 'wheel', 'race']) make(t, path.join(templates, t + '.ts'), first(t))
for (const [name, text] of Object.entries(own)) { const file = path.join(out, name + '.ts'); fs.writeFileSync(file, text); make(name, file, { id: '', title: '', items: [] }) }
fs.writeFileSync(path.join(out, 'events.json'), JSON.stringify(all, null, 1))
