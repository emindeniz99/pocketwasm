// A folder with events: drafts/NAME is what an author or an AI writes, live/NAME.VERSION.wasm and NAME.json is what a game reads. Only approve.mjs writes there.
// A draft has event.ts with event.test.json and settings.json, or template.json with { template, settings }.
import { execFile } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { promisify } from 'node:util'
import { check } from '../check.mjs'
import { lines, withSettings } from '../compare.mjs'
import { archive } from '../failures.mjs'
import { uses } from '../settings.mjs'
import { given, isName, limited, mistakes } from '../settings.mjs'

const most = 200000, seconds = +(process.env.COMPILE_SECONDS ?? 60)
const compiler = 'jz ' + JSON.parse(fs.readFileSync(fileURLToPath(new URL('../node_modules/jz/package.json', import.meta.url)), 'utf8')).version
const read = (file) => fs.existsSync(file) ? fs.readFileSync(file, 'utf8') : null

/** root: the folder with drafts and live. game: that with game.d.ts, rules.mjs and templates. */
export function events(root, game) {
  const { from: table, read: readRules, over } = createRequire(import.meta.url)(path.join(game, 'rules.mjs')), rules = readRules(read(path.join(game, table)))
  const templates = Object.fromEntries(fs.readdirSync(path.join(game, 'templates')).filter(f => f.endsWith('.schema.json')).map(f => [f.slice(0, -12), limited(JSON.parse(read(path.join(game, 'templates', f))), rules)]))
  // A name is never a way to another folder.
  const place = (name) => { if (!isName(name)) throw new Error('a name has small letters, digits and -, 40 at most, and is no device of Windows'); return path.join(root, 'drafts', name) }
  const folders = (where) => fs.existsSync(where) ? fs.readdirSync(where).filter(n => /^[a-z0-9-]+$/.test(n)) : []
  const live = (name) => { const text = read(path.join(root, 'live', name + '.json')); return text ? JSON.parse(text) : null }

  // Everything of a draft as texts, read once: what was checked is what is saved.
  const draft = (name) => {
    const at = place(name), get = (f) => read(path.join(at, f)), template = get('template.json'), script = get('event.ts')
    if (template === null && script === null) throw new Error(`there is no draft ${name}`)
    return template !== null ? JSON.parse(template) : { script, tests: get('event.test.json'), settings: JSON.parse(get('settings.json') ?? 'null') }
  }
  const put = (name, files) => {
    for (const text of Object.values(files)) if (Buffer.byteLength(text) > most) throw new Error(`a file takes ${most} bytes at most`)
    const at = place(name)
    fs.mkdirSync(at, { recursive: true })
    // The other kind of draft goes away.
    for (const f of ['event.ts', 'event.test.json', 'settings.json', 'template.json']) if (files[f] === undefined) fs.rmSync(path.join(at, f), { force: true }); else fs.writeFileSync(path.join(at, f), files[f])
  }

  return {
    templates, types: () => read(path.join(game, 'game.d.ts')), draft, live,
    list: () => ({ drafts: folders(path.join(root, 'drafts')), live: fs.existsSync(path.join(root, 'live')) ? fs.readdirSync(path.join(root, 'live')).filter(f => f.endsWith('.json')).map(f => { const { name, version, begins, ends } = live(f.slice(0, -5)); return { name, version, begins, ends } }) : [] }),
    writeScript(name, script, tests, settings = null) { put(name, { 'event.ts': String(script), 'event.test.json': String(tests), 'settings.json': JSON.stringify(settings) }) },
    writeTemplate(name, template, settings) {
      if (!Object.hasOwn(templates, template)) throw new Error(`there is no template ${String(template).slice(0, 40)}: ${Object.keys(templates).join(', ')}`)
      const wrong = mistakes(templates[template], settings)
      if (wrong.length) throw new Error(wrong.join('\n'))
      put(name, { 'template.json': JSON.stringify({ template, settings }, null, 2) })
    },

    /** { good, lines, wasm, functions } */
    async check(d) {
      const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'event-')), said = []
      try {
        const from = d.template ? path.join(game, 'templates', d.template) : null
        if (from) { const wrong = Object.hasOwn(templates, d.template) ? mistakes(templates[d.template], d.settings) : ['there is no such template']; if (wrong.length) return { good: false, lines: wrong } }
        const file = path.join(folder, 'event.ts'), types = path.join(folder, 'game.d.ts')
        fs.writeFileSync(file, from ? read(from + '.ts') : d.script); fs.copyFileSync(path.join(game, 'game.d.ts'), types)
        if (fs.existsSync(path.join(game, 'apps.json'))) fs.copyFileSync(path.join(game, 'apps.json'), path.join(folder, 'apps.json'))
        let tests
        try { tests = JSON.parse(from ? read(from + '.test.json') : d.tests ?? '{ "tests": [] }') } catch (e) { return { good: false, lines: ['the tests are no JSON: ' + e.message] } }
        const show = (list) => { for (const m of list) said.push(`${m.file ? path.basename(m.file) : ''}${m.line ? ':' + m.line : ''} ${m.level}: ${m.text}`) }
        try { await promisify(execFile)(process.execPath, [fileURLToPath(new URL('make.mjs', import.meta.url)), folder], { timeout: seconds * 1000, killSignal: 'SIGKILL', maxBuffer: 1 << 28 }) }
        catch (e) { return { good: false, lines: [e.killed ? `The compilers did not end within ${seconds} seconds. Write it with simpler types and smaller functions.` : `A fault of the compilers: ${(e.stderr || e.message).match(/^\w*Error: .*$/m)?.[0] ?? 'they ended'}`] } }
        const got = JSON.parse(read(path.join(folder, 'made.json')))
        show(got.messages)
        if (!fs.existsSync(path.join(folder, 'made.wasm'))) return { good: false, lines: said }
        const made = { wasm: fs.readFileSync(path.join(folder, 'made.wasm')) }
        if (!Array.isArray(tests?.tests) || !tests.tests.length || !tests.tests.every(t => Array.isArray(t?.steps))) return { good: false, lines: [...said, 'there is no test: write calls, answers and waiting times with what has to come back'] }
        // One line for each name, or it could look like a line of ours.
        tests.tests.forEach((t, i) => { t.name = String(t.name ?? 'test ' + (i + 1)).replace(/\s+/g, ' ') })
        // Not in Node: the text may come from anybody.
        // The tests bring settings of their own. Those that the game gets are tried too.
        const all = withSettings(tests, d.settings), r = await check(got, made.wasm, all, { node: false, limits: { steps: rules.Steps, megabytes: rules.Megabytes } })
        const end = Object.values(r.all ?? {}).flat(3).find(e => e?.[0] === 'breaks' && e[1] === 'Limit')
        if (end) return { good: false, lines: [...said, `The game stops this event: ${end[2]}. It gives ${rules.Steps.toLocaleString('en')} steps for a call and ${rules.Megabytes} MB.`] }
        r.wrong.push(...over(all, r.all?.['JZ on WasmCore'] ?? [], rules))
        said.push(...lines(r, r.first ?? 'text'))
        const good = !r.wrong.length && !r.differences.length
        if (good) said.push(`${tests.tests.length} tests give what they should, and the event begins with its settings, on ${Object.keys(r.all).join(', ')}.`)
        return { good, lines: said, wasm: made.wasm, ...uses(got.functions), start: given(got.functions, d.settings) }
      } finally { fs.rmSync(folder, { recursive: true }) }
    },

    /** What the game reads. Only approve.mjs calls it, after a person said yes. */
    publish(name, d, { wasm, functions, optional, start }, begins, ends) {
      place(name)
      const to = path.join(root, 'live')
      fs.mkdirSync(to, { recursive: true })
      // The file of a version is made once and never written again. When two persons approve at once, the second one gets the next version.
      let version = (live(name)?.version ?? 0) + 1
      for (; ; version++) try { fs.writeFileSync(path.join(to, `${name}.${version}.wasm`), wasm, { flag: 'wx' }); break } catch (e) { if (e.code !== 'EEXIST') throw e }
      const about = { name, version, begins, ends, module: { file: `${name}.${version}.wasm`, bytes: wasm.length, sha256: crypto.createHash('sha256').update(wasm).digest('hex'), signed: false, compiler }, functions, optional, ...(d.template ? { template: d.template } : {}), ...start }
      // The module is there. Now in one step the file that names it: a game that reads meanwhile gets the old event or the new one.
      // The source for the team, to find the line of a failure later. It stands outside of live: no game needs it.
      const kept = path.join(root, 'archive')
      fs.mkdirSync(kept, { recursive: true })
      fs.writeFileSync(path.join(kept, `${name}.${version}.source.json`), archive({ ...about, sha256: about.module.sha256, tests: d.tests, files: [{ name: (d.template ?? 'event') + '.ts', text: d.template ? read(path.join(game, 'templates', d.template + '.ts')) : d.script ?? '' }] }))
      const part = path.join(to, `${name}.${version}.part`)
      fs.writeFileSync(part, JSON.stringify(about, null, 2) + '\n'); fs.renameSync(part, path.join(to, `${name}.json`))
      return about
    },
  }
}
