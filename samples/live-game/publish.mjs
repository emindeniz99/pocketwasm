#!/usr/bin/env node
// publish.mjs: writes live.json and the plugins beside it, for LivePlugins.cs. Put the folder on your server, live.json last. docs/live-game.md
//   node publish.mjs LIVE shop 5 shop.wasm [--percent 10] [--key key.pem]   a new version, for 1 of a hundred players when you do not say more
//   node publish.mjs LIVE shop --percent 100                                the newest version, for more players
//   node publish.mjs LIVE shop --back                                       takes the newest version away: all have the one before
//   node publish.mjs LIVE shop --off | --on                                 this plugin, for everybody
//   node publish.mjs LIVE --off | --on                                      all plugins
//   node publish.mjs LIVE                                                   says what it is now
// A line also says what the file needs of an app, so that an older app keeps the version before. Nobody writes that: it stands in the file.
// Needs Node 18, and tools of the repository, or SIGN=PATH of its tools/sign.mjs.
import { spawnSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs } from 'node:util'

const stop = (why) => { console.error(why); process.exit(1) }
const { values, positionals: [live, name, version, module] } = parseArgs({ allowPositionals: true, options: { percent: { type: 'string' }, key: { type: 'string' }, back: { type: 'boolean' }, off: { type: 'boolean' }, on: { type: 'boolean' } } })
if (!live) stop('publish.mjs LIVE [NAME [VERSION FILE.wasm]] [--percent N] [--key KEY.pem] [--back] [--off] [--on]')
const file = path.join(live, 'live.json'), plan = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')) : { live: 1, off: false, plugins: [] }
if (plan.live !== 1) stop(`${file} is not from here. Somebody wrote {"off":true} at night? Put the file of before back, and go on from there`)
const percent = Number(values.percent ?? 1)
if (!Number.isInteger(percent) || percent < 0 || percent > 100) stop('--percent is a whole number from 0 to 100')
// What x wants and y does not.
const lacks = (x, y) => (x.needs ?? []).filter(one => !y.needs?.includes(one))
const mine = name ? plan.plugins.filter(x => x.name === name) : [], others = plan.plugins.filter(x => x.name !== name)
let lines = mine

if (module) {
  const number = Number(version), to = `${name}.${number}.wasm`
  if (!Number.isInteger(number) || number < 1) stop('a version is a whole number from 1 on')
  if (fs.existsSync(path.join(live, to))) stop(`${to} is there already. Phones and a CDN keep the old one: take the next number`)
  fs.mkdirSync(live, { recursive: true })
  const sign = process.env.SIGN ?? fileURLToPath(new URL('../../tools/sign.mjs', import.meta.url))
  const tools = path.join(path.dirname(path.resolve(sign)), 'scripts'), { needs } = await import(pathToFileURL(path.join(tools, 'lower.mjs')))
  let wants
  try { wants = needs(fs.readFileSync(path.join(tools, 'lower.wasm')), fs.readFileSync(module)) } catch (e) { stop(`${module}: ${e.message.split('\n')[0]}`) }
  const r = spawnSync(process.execPath, [sign, values.key ?? 'about', name, String(number), module, path.join(live, to)], { encoding: 'utf8' })
  if (r.status !== 0) stop(r.stderr || r.stdout)
  // Below it everything stays, up to the first version that all players have: that is the way back. With what an older app lacks it is not for all, and the one for that app stays too.
  const goes = mine.filter((x, i) => mine.slice(0, i).some(y => y.percent === 100 && lacks(y, x).length === 0))
  lines = [{ name, version: number, file: to, percent, off: false, needs: wants }, ...mine.filter(x => !goes.includes(x))]
} else if (version) stop('and the .wasm file?')
else if (name) {
  if (!mine.length) stop(`no plugin is called ${name}`)
  if (values.back && mine.length < 2) stop('there is no version before: --off takes the plugin away')
  if (values.back) lines = mine.slice(1)
  if (values.percent) lines = [{ ...mine[0], percent }, ...mine.slice(1)]
  if (values.back && lines.at(-1).percent !== 100) stop('no version is for all players')
  if (values.off || values.on) lines = lines.map(x => ({ ...x, off: !!values.off }))
} else if (values.off || values.on) plan.off = !!values.off

plan.plugins = [...others, ...lines]
const text = JSON.stringify(plan, null, 2) + '\n'
if (text.length > 100000) stop(`${file} would have ${text.length} letters, and a phone takes 100,000`)
if (name || values.off || values.on) fs.writeFileSync(file, text)
if (plan.off) console.log('ALL PLUGINS ARE OFF')
plan.plugins.forEach((x, i, all) => {
  const below = all[i + 1]?.name === x.name ? all[i + 1] : null, more = below ? lacks(x, below) : []
  console.log(`${x.name} ${x.version}: ${x.off ? 'OFF' : `${x.percent} percent`}${more.length ? `. An app without ${more.join(', ')} has version ${below.version}` : ''}`)
})
