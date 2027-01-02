#!/usr/bin/env node
// publish.mjs: writes live.json and the plugins beside it, for LivePlugins.cs. Put the folder on your server, live.json last. docs/live-game.md
//   node publish.mjs LIVE shop 5 shop.wasm [--percent 10] [--key key.pem]   a new version, for 1 of a hundred players when you do not say more
//   node publish.mjs LIVE shop --percent 100                                the newest version, for more players. LIVE shop 5 --percent 100: that one
//   node publish.mjs LIVE shop 6 old.wasm --only "app-2.1 ios" --percent 100    a version for these phones alone, and the others keep theirs. Words: app-VERSION, ios, android, web, other, and Words of LivePlugins
//   node publish.mjs LIVE shop --megabytes 8 --million-steps 20                the limits of the newest version, in place of those in the app. 0: those of the app. Also --million-steps-for-long-work, --download-megabytes and --timeout-seconds. no-limit in place of a number of steps: as many as it takes
//   node publish.mjs LIVE shop --servers "api.example.com cdn.example.com"     whom the newest version may ask, in place of the list in the app. "*": any server over https. none: nobody. 0: as the app says
//   node publish.mjs LIVE shop --back                                       takes the newest version away: all have the one before
//   node publish.mjs LIVE shop --off | --on                                 this plugin, for everybody
//   node publish.mjs LIVE --off | --on                                      all plugins
//   node publish.mjs LIVE                                                   says what it is now
// A line also says what the file needs of an app, so that an older app keeps the version before. Nobody writes that: it stands in the file. What a plugin asks for before it calls it, has_gift(), it does not need.
// Needs Node 18, and tools of the repository, or SIGN=PATH of its tools/sign.mjs.
import { spawnSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs } from 'node:util'

const stop = (why) => { console.error(why); process.exit(1) }
const { values, positionals: [live, name, version, module] } = parseArgs({ allowPositionals: true, options: { percent: { type: 'string' }, key: { type: 'string' }, only: { type: 'string' }, megabytes: { type: 'string' }, 'million-steps': { type: 'string' }, 'million-steps-for-long-work': { type: 'string' }, 'download-megabytes': { type: 'string' }, 'timeout-seconds': { type: 'string' }, servers: { type: 'string' }, back: { type: 'boolean' }, off: { type: 'boolean' }, on: { type: 'boolean' } } })
if (!live) stop('publish.mjs LIVE [NAME [VERSION FILE.wasm]] [--percent N] [--only WORDS] [--megabytes N] [--million-steps N|no-limit] [--million-steps-for-long-work N|no-limit] [--download-megabytes N] [--timeout-seconds N] [--servers NAMES] [--key KEY.pem] [--back] [--off] [--on]')
const file = path.join(live, 'live.json'), plan = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')) : { live: 1, off: false, plugins: [] }
if (plan.live !== 1) stop(`${file} is not from here. Somebody wrote {"off":true} at night? Put the file of before back, and go on from there`)
const percent = Number(values.percent ?? 1)
if (!Number.isInteger(percent) || percent < 0 || percent > 100) stop('--percent is a whole number from 0 to 100')
const only = values.only?.split(' ').filter(Boolean) ?? []
if (values.only !== undefined && (!only.length || !module)) stop('--only belongs to a new version, and says for which phones it is: --only "app-2.1 ios"')
// The limits that were named, for a line. A line has no 0.
const limits = {}, kinds = [['megabytes', 'megabytes', 'MB', 'whole '], ['million-steps', 'millionSteps', 'million steps', ''], ['million-steps-for-long-work', 'millionStepsForLongWork', 'million steps for long work', ''], ['download-megabytes', 'downloadMegabytes', 'MB to download', ''], ['timeout-seconds', 'timeoutSeconds', 'seconds for the download', 'whole ']]
for (const [option, field, , whole] of kinds) {
  if (!values[option]) continue
  // The component takes a number below 0 for it.
  if (values[option] === 'no-limit' && option.startsWith('million')) { limits[field] = -1; continue }
  const number = Number(values[option])
  if (!(number >= 0 && number < Infinity) || whole && !Number.isInteger(number)) stop(`--${option} is a ${whole}number`)
  limits[field] = number || undefined
}
// A line that is no server allows nothing on the phone, and nobody would see why. One empty line: nobody.
if (values.servers !== undefined) {
  const all = values.servers.split(/[ ,]+/).filter(Boolean), odd = all.find(one => !/^(https?:\/\/)?(\*|([a-z0-9-]+(\.[a-z0-9-]+)*|\[[0-9a-f:.]+\])(:\d+)?)$/i.test(one))
  if (!all.length || odd) stop(`--servers has names with blanks between them, such as "api.example.com http://localhost:8080", or "*" for any, none for nobody, 0 for what the app says${odd ? `. This is no server: ${odd}` : ''}`)
  limits.servers = values.servers === '0' ? undefined : values.servers === 'none' ? [''] : all
}
// What x wants and y does not.
const lacks = (x, y) => (x.needs ?? []).filter(one => !y?.needs?.includes(one))
const mine = name ? plan.plugins.filter(x => x.name === name) : [], others = plan.plugins.filter(x => x.name !== name)
let lines = mine, said = '', write = () => {}

if (module) {
  const number = Number(version), to = `${name}.${number}.wasm`
  if (!Number.isInteger(number) || number < 1) stop('a version is a whole number from 1 on')
  if (fs.existsSync(path.join(live, to))) stop(`${to} is there already. Phones and a CDN keep the old one: take the next number`)
  const sign = process.env.SIGN ?? fileURLToPath(new URL('../../tools/sign.mjs', import.meta.url))
  const tools = path.join(path.dirname(path.resolve(sign)), 'scripts'), { needs, asks } = await import(pathToFileURL(path.join(tools, 'lower.mjs')))
  let wants, asked
  try { const both = [fs.readFileSync(path.join(tools, 'lower.wasm')), fs.readFileSync(module)]; wants = needs(...both); asked = asks(...both) } catch (e) { stop(`${module}: ${e.message.split('\n')[0]}`) }
  // When all else is right: a file that stays behind takes its number away.
  write = () => {
    fs.mkdirSync(live, { recursive: true })
    const r = spawnSync(process.execPath, [sign, values.key ?? 'about', name, String(number), module, path.join(live, to)], { encoding: 'utf8' })
    if (r.status !== 0) stop(r.stderr || r.stdout)
  }
  // Below it everything stays, up to the first version that all players have: that is the way back. With what an older app lacks it is not for all, and the one for that app stays too.
  const goes = mine.filter((x, i) => mine.slice(0, i).some(y => y.percent === 100 && lacks(y, x).length === 0))
  lines = [{ name, version: number, file: to, percent, off: false, ...limits, needs: [...only, ...wants.filter(one => !only.includes(one))] }, ...mine.filter(x => !goes.includes(x))]
  said = asked.length ? `${name} ${number} asks before it uses ${asked.join(', ')}: an app without can have it too` : ''
} else if (name) {
  if (!mine.length) stop(`no plugin is called ${name}`)
  // The newest one, when nobody says which.
  const which = version ? mine.find(x => x.version === Number(version)) : mine[0]
  if (!which) stop(`the plan has no version ${version} of ${name}. A new one needs its .wasm file too`)
  if (version && !values.percent && !Object.keys(limits).length) stop('what about this version? --percent N, or a limit such as --megabytes N')
  if (values.back && mine.length < 2) stop('there is no version before: --off takes the plugin away')
  if (values.back) lines = mine.slice(1)
  if (values.percent || Object.keys(limits).length) lines = mine.map(x => x === which ? { ...x, percent: values.percent ? percent : x.percent, ...limits } : x)
  if (values.back && lines.at(-1).percent !== 100) stop('no version is for all players')
  if (values.off || values.on) lines = lines.map(x => ({ ...x, off: !!values.off }))
} else if (values.off || values.on) plan.off = !!values.off

plan.plugins = [...others, ...lines]
const text = JSON.stringify(plan, null, 2) + '\n'
if (text.length > 100000) stop(`${file} would have ${text.length} letters, and a phone takes 100,000`)
write()
if (said) console.log(said)
if (name || values.off || values.on) fs.writeFileSync(file, text)
if (plan.off) console.log('ALL PLUGINS ARE OFF')
plan.plugins.forEach((x, i, all) => {
  // A word is about the phone, and what has a blank is a function. An app that does not know the class of a method takes the file all the same: nobody can have such an object there.
  const below = all[i + 1]?.name === x.name ? all[i + 1] : null, more = lacks(x, below), words = more.filter(one => !one.includes(' ')), methods = more.filter(one => one.includes(' [method]')), functions = more.filter(one => !one.includes(' [method]') && !one.includes(' [resource-drop]'))
  const own = kinds.filter(([, field]) => x[field]).map(([, field, unit]) => x[field] < 0 ? `no limit of ${unit.slice(8)}` : `${x[field]} ${unit}`)
  if (x.servers) own.push(x.servers[0] === '' ? 'no server to ask' : x.servers[0] === '*' ? 'any server to ask' : `${x.servers.join(', ')} to ask`)
  console.log(`${x.name} ${x.version}: ${x.off ? 'OFF' : `${x.percent} percent`}${own.length ? `, with ${own.join(' and ')}` : ''}${words.length ? `, only for phones with ${words.join(' and ')}. The others have ${below ? 'version ' + below.version : 'no ' + x.name}`
    : functions.length && below ? `. An app without ${functions.concat(methods).join(', ')} has version ${below.version}`
    : methods.length && below ? `. An app that has the class without ${methods.join(', ')} has version ${below.version}` : ''}`)
})
