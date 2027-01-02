#!/usr/bin/env node
// publish.mjs: writes live.json, and the plugins and texts beside it, for LivePlugins.cs. Put the folder on your server, live.json last. docs/live-game.md
//   node publish.mjs LIVE shop 5 shop.wasm [--percent 10] [--key key.pem]   a new version, for 1 of a hundred players when you do not say more
//   node publish.mjs LIVE prices 5 prices.ts [--percent 10] [--key key.pem]  the same for a text, which the game runs with ScriptHost or reads: .js, .lua, .json, any. TypeScript loses its types here, and nobody checks them
//   node publish.mjs LIVE shop --percent 100                                the newest version, for more players. LIVE shop 5 --percent 100: that one
//   node publish.mjs LIVE shop 6 old.wasm --only "app-2.1 ios" --percent 100    a version for these phones alone, and the others keep theirs. Words: app-VERSION, from-VERSION for that app and all later ones, ios, android, web, other, and Words of LivePlugins
//   node publish.mjs LIVE shop --megabytes 8 --million-steps 20                the limits of the newest version, in place of those in the app. 0: those of the app. no-limit in place of a number: none. All names stand in "kinds" below
//   node publish.mjs LIVE shop --servers "api.example.com cdn.example.com"     whom the newest version may ask, in place of the list in the app. "*": any server over https. none: nobody. 0: as the app says
//   node publish.mjs LIVE shop --back                                       takes the newest version away: all have the one before
//   node publish.mjs LIVE shop --off | --on                                 this plugin, for everybody
//   node publish.mjs LIVE --off | --on                                      all plugins and texts
//   node publish.mjs LIVE --look-again-seconds 60                           how often the game asks for live.json while it runs. 0: every five minutes
//   node publish.mjs LIVE                                                   says what it is now
// A line also says what the file needs of an app, so that an older app keeps the version before. Nobody writes that: it stands in the file. What a plugin asks for before it calls it, has_gift(), it does not need.
// A plugin that can open files gets the file system of the repository into its own file, 10 KB zipped, for the app may have none. --no-files: as it is.
// Needs Node 18, and tools of the repository, or SIGN=PATH of its tools/sign.mjs.
import { spawnSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs } from 'node:util'

const stop = (why) => { console.error(why); process.exit(1) }
// A custom section of a module.
const leb = (n) => n < 128 ? [n] : [n & 127 | 128, ...leb(n >>> 7)]
const section = (name, bytes) => { const body = Buffer.concat([Buffer.from([name.length]), Buffer.from(name), bytes]); return Buffer.concat([Buffer.from([0, ...leb(body.length)]), body]) }
// What a limit is called here and in LivePlugins.cs, what stands behind its number, and whether it has to be a whole one.
const kinds = [['megabytes', 'MemoryMegabytes', 'MB', 1], ['million-steps', 'MillionSteps', 'million steps'], ['million-steps-for-long-work', 'MillionStepsForLongWork', 'million steps for long work'], ['download-megabytes', 'MaxDownloadMegabytes', 'MB to download'], ['timeout-seconds', 'TimeoutSeconds', 'seconds for the download', 1],
  ['folder-megabytes', 'FolderMegabytes', 'MB of files', 1], ['milliseconds-per-frame', 'MillisecondsPerFrame', 'ms of a frame'], ['start-milliseconds-per-frame', 'StartMillisecondsPerFrame', 'ms of a frame for the start'], ['depth', 'Depth', 'calls in each other', 1], ['registers', 'Registers', 'registers', 1], ['lines-per-frame', 'LinesPerFrame', 'lines in a frame', 1],
  ['requests-at-once', 'RequestsAtOnce', 'requests at once', 1], ['requests-in-minute', 'RequestsInMinute', 'requests in a minute', 1], ['request-seconds', 'RequestSeconds', 'seconds for a request'], ['bytes-sent', 'BytesSent', 'bytes in a request', 1], ['bytes-received', 'BytesReceived', 'bytes in an answer', 1], ['bytes-held', 'BytesHeld', 'bytes that wait', 1], ['letters-in-url', 'LettersInUrl', 'letters in an address', 1], ['bytes-of-headers', 'BytesOfHeaders', 'bytes of headers', 1],
  ['sockets', 'MaxSockets', 'sockets', 1], ['socket-buffer', 'MaxBuffer', 'bytes in the buffer of a socket', 1]]
const word = { type: 'string' }, flag = { type: 'boolean' }
const { values, positionals: [live, name, version, module] } = parseArgs({ allowPositionals: true, options: { percent: word, key: word, only: word, servers: word, 'look-again-seconds': word, back: flag, off: flag, on: flag, 'no-files': flag, ...Object.fromEntries(kinds.map(([option]) => [option, word])) } })
if (!live) stop(`publish.mjs LIVE [NAME [VERSION FILE]] [--percent N] [--only WORDS] [--servers NAMES] [--key KEY.pem] [--no-files] [--back] [--off] [--on] [--look-again-seconds N], and a limit: ${kinds.map(([option]) => `--${option} N`).join(', ')}. no-limit in place of N is none, and 0 is that of the app`)
const file = path.join(live, 'live.json'), plan = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')) : { live: 1, off: false, plugins: [] }
if (plan.live !== 1) stop(`${file} is not from here. Somebody wrote {"off":true} at night? Put the file of before back, and go on from there`)
const percent = Number(values.percent ?? 1)
if (!Number.isInteger(percent) || percent < 0 || percent > 100) stop('--percent is a whole number from 0 to 100')
const only = values.only?.split(' ').filter(Boolean) ?? []
if (values.only !== undefined && (!only.length || !module)) stop('--only belongs to a new version, and says for which phones it is: --only "app-2.1 ios"')
if (only.some(one => /^from-(?!\d+(\.\d+){0,3}$)/.test(one))) stop('from- has the version of an app behind it: from-2.1')
// The limits that were named, for a line. null: no more of the plan's own. none of a folder is a 0 on the phone.
const limits = {}, own = {}
const read = (option, whole) => {
  const number = Number(values[option])
  if (!(number >= 0 && number < Infinity) || whole && !Number.isInteger(number)) stop(`--${option} is a ${whole ? 'whole ' : ''}number`)
  return number
}
for (const [option, field, , whole] of kinds)
  if (values[option]) limits[field] = values[option] === 'no-limit' ? -1 : option === 'folder-megabytes' && values[option] === 'none' ? 0 : read(option, whole) || null
// A line that is no server allows nothing on the phone, and nobody would see why. One empty line: nobody.
if (values.servers !== undefined) {
  const all = values.servers.split(/[ ,]+/).filter(Boolean), odd = all.find(one => !/^(https?:\/\/)?(\*|([a-z0-9-]+(\.[a-z0-9-]+)*|\[[0-9a-f:.]+\])(:\d+)?)$/i.test(one))
  if (!all.length || odd) stop(`--servers has names with blanks between them, such as "api.example.com http://localhost:8080", or "*" for any, none for nobody, 0 for what the app says${odd ? `. This is no server: ${odd}` : ''}`)
  own.servers = values.servers === '0' ? undefined : values.servers === 'none' ? [''] : all
}
const numbers = (line) => Object.fromEntries((line.limits ?? []).map(one => one.split(' ')))
// A line with what was said now, and with its own limits beside it.
const changed = (line) => {
  const all = { ...numbers(line), ...limits }, list = Object.keys(all).filter(one => all[one] !== null).map(one => `${one} ${all[one]}`)
  return { ...line, ...own, limits: list.length ? list : undefined }
}
const isSaid = Object.keys(limits).length + Object.keys(own).length > 0
// What x wants and y does not.
const lacks = (x, y) => (x.needs ?? []).filter(one => !y?.needs?.includes(one))
const mine = name ? plan.plugins.filter(x => x.name === name) : [], others = plan.plugins.filter(x => x.name !== name)
let lines = mine, said = '', write = () => {}
// What is no module is a text.
const bytes = module && fs.readFileSync(module), isText = module ? !/\.wasm$/i.test(module) && !bytes.subarray(0, 4).equals(Buffer.from('\0asm')) : !!mine[0]?.sha256
if (isText && (isSaid || values['no-files'])) stop('a text has no limits and no servers: those of the engine that runs it stand in your game')

if (module) {
  // shop.ts and Unity's shop.ts.txt become shop.5.js.
  const end = isText ? path.extname(module.replace(/\.txt$/i, '')).toLowerCase().replace(/^\.ts$/, '.js') || '.txt' : '.wasm'
  const number = Number(version), to = `${name}.${number}${end}`
  if (!Number.isInteger(number) || number < 1 || number > 999999999) stop('a version is a whole number from 1 on')
  // An app has one engine for a name, or none.
  if (mine.length && path.extname(mine[0].file) !== end) stop(`${name} is ${mine[0].file} for the apps that ask for it, and not ${end}: take another name`)
  if (fs.existsSync(path.join(live, to))) stop(`${to} is there already. Phones and a CDN keep the old one: take the next number`)
  let from = module
  const sign = process.env.SIGN ?? fileURLToPath(new URL('../../tools/sign.mjs', import.meta.url))
  const tools = path.join(path.dirname(path.resolve(sign)), 'scripts')
  let wants = [], asked = [], sums = {}, opens = false
  if (isText) {
    if (!/^[a-z0-9-]+$/.test(name)) stop('a name has small letters, digits and -')
    let text
    try { text = new TextDecoder('utf-8', { fatal: true }).decode(bytes) } catch { stop(`${module} is no text in UTF-8`) }
    if (/\.ts(\.txt)?$/i.test(module)) {
      const types = path.join(tools, '../typescript'), { stripper } = await import(pathToFileURL(path.join(types, 'typescript.mjs')))
      try { text = stripper(fs.readFileSync(path.join(types, 'typescript.wasm')))(text, path.basename(module)) } catch (e) { stop(e.message) }
    }
    if (!text.trim()) stop(`${module} is empty`)
    // A phone takes this text and no other: not half of it, and not another one under the same name.
    const file = Buffer.from(text), sha256 = crypto.createHash('sha256').update(file).digest('hex')
    sums = { bytes: file.length, sha256, signature: values.key && crypto.sign(null, Buffer.from(`${name}/${number} ${sha256}`), fs.readFileSync(values.key)).toString('base64') }
    write = () => { fs.mkdirSync(live, { recursive: true }); fs.writeFileSync(path.join(live, to), file) }
  } else {
    const { needs, asks } = await import(pathToFileURL(path.join(tools, 'lower.mjs')))
    try { const both = [fs.readFileSync(path.join(tools, 'lower.wasm')), bytes]; wants = needs(...both); asked = asks(...both) } catch (e) { stop(`${module}: ${e.message.split('\n')[0]}`) }
    // The import app.open, and the section that WasmBehaviour looks for.
    opens = bytes.includes('\x03app\x04open') && !bytes.includes('\x0afiles.wasm') && !values['no-files']
    // When all else is right: a file that stays behind takes its number away.
    write = () => {
      fs.mkdirSync(live, { recursive: true })
      const work = fs.mkdtempSync(path.join(os.tmpdir(), 'publish-'))
      if (opens) fs.writeFileSync(from = path.join(work, 'with-files.wasm'), Buffer.concat([bytes, section('files.wasm', fs.readFileSync(path.join(tools, '../../plugins/files/files.wasm')))]))
      const r = spawnSync(process.execPath, [sign, values.key ?? 'about', name, String(number), from, path.join(live, to)], { encoding: 'utf8' })
      fs.rmSync(work, { recursive: true })
      if (r.status !== 0) stop(r.stderr || r.stdout)
    }
  }
  // Below it everything stays, up to the first version that all players have: that is the way back. With what an older app lacks it is not for all, and the one for that app stays too.
  const goes = mine.filter((x, i) => mine.slice(0, i).some(y => y.percent === 100 && lacks(y, x).length === 0))
  lines = [changed({ name, version: number, file: to, percent, off: false, ...sums, needs: [...only, ...wants.filter(one => !only.includes(one))] }), ...mine.filter(x => !goes.includes(x))]
  said = [asked.length && `${name} ${number} asks before it uses ${asked.join(', ')}: an app without can have it too`, opens && `${name} ${number} can open files, so it brings a file system, 10 KB zipped. --no-files leaves that out`].filter(Boolean).join('\n')
} else if (name) {
  if (!mine.length) stop(`nothing is called ${name}`)
  // The newest one, when nobody says which.
  const which = version ? mine.find(x => x.version === Number(version)) : mine[0]
  if (!which) stop(`the plan has no version ${version} of ${name}. A new one needs its file too`)
  if (version && !values.percent && !isSaid) stop('what about this version? --percent N, or a limit such as --megabytes N')
  if (values.back && mine.length < 2) stop('there is no version before: --off takes this one away')
  if (values.back) lines = mine.slice(1)
  if (values.percent || isSaid) lines = mine.map(x => x === which ? changed({ ...x, percent: values.percent ? percent : x.percent }) : x)
  if (values.back && lines.at(-1).percent !== 100) stop('no version is for all players')
  if (values.off || values.on) lines = lines.map(x => ({ ...x, off: !!values.off }))
} else if (values.off || values.on) plan.off = !!values.off
if (values['look-again-seconds']) {
  if (name) stop('--look-again-seconds is for all: leave out the name')
  plan.lookAgainSeconds = read('look-again-seconds', true) || undefined
}

plan.plugins = [...others, ...lines]
const text = JSON.stringify(plan, null, 2) + '\n'
if (text.length > 100000) stop(`${file} would have ${text.length} letters, and a phone takes 100,000`)
write()
if (said) console.log(said)
if (name || values.off || values.on || values['look-again-seconds']) fs.writeFileSync(file, text)
if (plan.off) console.log('ALL PLUGINS AND TEXTS ARE OFF')
if (plan.lookAgainSeconds) console.log(`the game asks again every ${plan.lookAgainSeconds} seconds`)
plan.plugins.forEach((x, i, all) => {
  // A word is about the phone, and what has a blank is a function. An app that does not know the class of a method takes the file all the same: nobody can have such an object there.
  const below = all[i + 1]?.name === x.name ? all[i + 1] : null, more = lacks(x, below), words = more.filter(one => !one.includes(' ')), methods = more.filter(one => one.includes(' [method]')), functions = more.filter(one => !one.includes(' [method]') && !one.includes(' [resource-drop]'))
  const has = numbers(x), own = kinds.filter(([, field]) => has[field]).map(([, field, unit]) => has[field] < 0 ? `no limit of ${unit.replace('million ', '')}` : `${has[field]} ${unit}`)
  if (x.servers) own.push(x.servers[0] === '' ? 'no server to ask' : x.servers[0] === '*' ? 'any server to ask' : `${x.servers.join(', ')} to ask`)
  console.log(`${x.name} ${x.version}: ${x.off ? 'OFF' : `${x.percent} percent`}${own.length ? `, with ${own.join(' and ')}` : ''}${words.length ? `, only for phones with ${words.join(' and ')}. The others have ${below ? 'version ' + below.version : 'no ' + x.name}`
    : functions.length && below ? `. An app without ${functions.concat(methods).join(', ')} has version ${below.version}`
    : methods.length && below ? `. An app that has the class without ${methods.join(', ')} has version ${below.version}` : ''}`)
})
