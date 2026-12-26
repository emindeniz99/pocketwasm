// The page: what a person writes or fills in, the preview, the check, and the files to save. The compilers and the engine are in workers.
import { compare, expectations, lines, parse } from '../../compare.mjs'
import { defaults, empty, given, isName, mistakes, say } from '../../settings.mjs'
import { over } from 'rules'
import { editor } from './editor.js'
import { sign } from './sign.js'

const at = (id) => document.getElementById(id), make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
const kit = await (await fetch('kit.json')).json(), code = await (await fetch('browser.js')).text()

// ---- languages: languages/NAME.json has a text for each English one. What is not there stays English.

const known = localStorage.getItem('language') ?? navigator.language.slice(0, 2)
let language = kit.languages[known] ? known : 'en'
const t = (text, values) => say(kit.languages[language]?.[text] ?? text, values), number = (n) => n.toLocaleString(language)
const still = [], walk = document.createTreeWalker(document.body, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT)
while (walk.nextNode()) { const n = walk.currentNode; if (n.nodeType === 3 ? n.data.trim() : n.ariaLabel) still.push([n, n.nodeType === 3 ? n.data.trim() : n.ariaLabel]) }
function translate() {
  document.documentElement.lang = language
  for (const [n, text] of still) if (n.nodeType === 3) n.data = n.data.replace(n.data.trim(), () => t(text)); else n.ariaLabel = t(text)
}
at('language').append(...[['en', 'English'], ...Object.entries(kit.languages).map(([k, all]) => [k, all['']])].map(([value, textContent]) => make('option', { value, textContent, selected: value === language })))
translate()

// ---- workers

function worker(file, show = () => { }) {
  let w, ready, waiting, count = 0
  const open = () => {
    waiting = new Map(); w = new Worker(file, { type: 'module' })
    ready = new Promise((yes, no) => { w.onerror = (e) => no(new Error(`${file} did not load: ${e.message}`)); w.onmessage = ({ data }) => { if (data.ready) yes(); else if (data.show) show(data); else { waiting.get(data.id)?.(data); waiting.delete(data.id) } } })
  }
  open()
  return {
    get ready() { return ready },
    async ask(job) { await ready; const id = ++count; return new Promise(yes => { waiting.set(id, yes); w.postMessage({ id, ...job }) }) },
    // What was asked before gets no answer.
    again() { w.terminate(); for (const yes of waiting.values()) yes({ error: 'stopped' }); open() },
  }
}
const tools = worker('tools.js'), engine = worker('engine.js', ({ show, value, time }) => sees[show](value, time)), checker = worker('engine.js')
const limits = () => ({ fuel: at('fuel').valueAsNumber * 1e6, bytes: at('megabytes').valueAsNumber * 2 ** 20 })

// ---- the preview

let time = 0, begun = 0, last = 0, player, clocks = {}
const log = (text, level = '', when = time) => {
  // Also where the fold is closed.
  if (level === 'error') at('trouble').textContent = text
  unseen.push([`${clock(when / 1000)}  ${text}`, level])
  if (unseen.length === 1) setTimeout(showLines, 50)
}
// A script can write thousands of lines in one call. They come together, and the last ones stay.
let unseen = [], gone = 0
const mostLines = 500
function showLines() {
  const list = at('log'), all = unseen.slice(-mostLines)
  gone += unseen.length - all.length; unseen = []
  list.querySelector('.gone')?.remove()
  list.append(...all.map(([textContent, className]) => make('li', { textContent, className })))
  while (list.childElementCount > mostLines) { list.firstElementChild.remove(); gone++ }
  if (gone) list.prepend(make('li', { className: 'gone', textContent: t('{n} lines before these are not shown', { n: number(gone) }) }))
  list.scrollTop = 1e9
}
function forget() { unseen = []; gone = 0; at('log').replaceChildren() }
const clock = (s) => { s = Math.max(0, Math.round(s)); const two = (n) => String(n).padStart(2, '0'); return (s >= 86400 ? Math.floor(s / 86400) + 'd ' : '') + two(Math.floor(s / 3600) % 24) + ':' + two(Math.floor(s / 60) % 60) + ':' + two(s % 60) }
const remote = () => { try { return JSON.parse(at('remote').value || '{}') } catch (e) { log(t('the settings of the server are no JSON: {why}', { why: e.message }), 'error') } }
const fresh = () => { player = { name: 'Ayşe', level: at('level').valueAsNumber || 0, coins: at('coins').valueAsNumber || 0, bought: [], things: [], saved: null, rewards: [], settings: remote() ?? {}, names: thingNames() } }
const thingNames = () => Object.fromEntries(Object.keys(kit.rules.MostOfKind).map(k => [k, [t(k), t(k + 's')]]))
const thing = (i) => `${number(i?.count)} ${t(i?.count === 1 ? i.kind : i?.kind + 's')}`
function tick() {
  for (const [id, c] of Object.entries(clocks)) if (c) { const place = at(id).querySelector('.clock'); if (place) place.textContent = clock(c.left - (time - c.since) / 1000) }
}
function seconds(id, value, when) { clocks[id] = typeof value?.secondsLeft === 'number' ? { left: value.secondsLeft, since: when } : null; return clocks[id] ? [make('span', { className: 'clock' })] : [] }
const sees = {
  log: ({ level, line }, when) => log(line, level === 'log' ? '' : level, when),
  call: ({ name, with: a }, when) => log(`${name}(${a.map(v => JSON.stringify(v)).join(', ')})`, '', when),
  player: (p) => { player = p; at('player').textContent = `${p.name}, ${t('level {n}', { n: p.level })}, ${t('{n} coins', { n: number(p.coins) })}${p.things.length ? '. ' + t('Has {things}', { things: p.things.map(thing).join(', ') }) : ''}` },
  shop(v, when) { at('shop').hidden = !v; const left = seconds('shop', v, when); if (v) at('shop').replaceChildren(make('b', { textContent: v.title }), t('{things} for {n} coins', { things: (v.items ?? []).map(thing).join(', '), n: number(v.price) }) + ' ', ...left); tick() },
  // Not every event does something when the player touches it.
  badge(v, when) { at('badge').hidden = !v; at('badge').disabled = !now?.functions.ours.some(f => f.name === 'touched'); const left = seconds('badge', v, when); if (v) at('badge').replaceChildren(v.text + ' ', ...left); tick() },
  dialog(v) {
    at('dialog').hidden = !v
    if (!v) return
    at('dialog').firstElementChild.replaceChildren(...(v.title ? [make('h3', { textContent: v.title })] : []), ...(v.picture ? [kit.pictures.includes(v.picture) ? make('img', { src: `pictures/${v.picture}.png`, alt: '' }) : make('div', { className: 'picture', textContent: t('picture: {name}', { name: v.picture }) })] : []), make('p', { textContent: v.text }), make('div', { className: 'row' }, ...(v.buttons ?? []).map((b, i) => make('button', { textContent: b, onclick: () => touch(i) })), make('button', { textContent: '✕', ariaLabel: t('Close'), onclick: () => touch(null) })))
    at('dialog').querySelector('button').focus()
  },
}
function says(r, what) {
  if (r.steps !== undefined) { at('price').textContent = t('This event took {all} steps so far, {what} {last}. A call may take {most}.', { all: number(r.steps), what, last: number(r.steps - last), most: number(limits().fuel) }); last = r.steps }
  if (r.error) log(r.error, 'error')
  else if (r.gives !== undefined && r.gives !== null) log(t('{what} gives {value}', { what, value: JSON.stringify(r.gives) }))
}
let made = null, now = null
async function start() {
  const current = chosen ? { wasm: chosen.wasm, functions: chosen.functions } : made, with_ = settings()
  if (!current?.wasm || with_ === undefined) return
  now = current; time = 0; last = 0; begun = Date.now(); forget(); at('trouble').textContent = ''
  if (!player) fresh()
  player.settings = remote() ?? {}; player.names = thingNames()
  const r = await engine.ask({ do: 'open', wasm: current.wasm, functions: current.functions, player, rules: kit.rules, now: begun, ...limits() })
  says(r, t('the beginning'))
  if (!r.error) await call('start', current.functions.ours.find(f => f.name === 'start')?.parameters.length ? [with_] : [])
}
async function call(name, a = []) {
  if (!now?.functions.ours.some(f => f.name === name)) { log(t('the script exports no function {name}', { name }), 'error'); return }
  says(await engine.ask({ do: 'call', name, with: a, functions: now.functions }), name)
}
const touch = async (button) => says(await engine.ask({ do: 'touch', button }), t('the answer'))
at('shop').onclick = at('badge').onclick = () => call('touched')
at('start').onclick = start
at('again').onclick = () => { fresh(); sees.player(player); start() }
for (const b of document.querySelectorAll('[data-time]')) b.onclick = async () => {
  if (!now) return
  const ms = +b.dataset.time, r = await engine.ask({ do: 'advance', milliseconds: ms })
  time += ms; tick(); says(r, t('the time'))
}

// ---- the script or the template

// edits counts each change of the script, its tests, its settings and its limits: a check that began before one says nothing.
let chosen = null, filled = null, passed = null, edits = 0
const settings = () => {
  if (chosen) return filled
  try { return at('settings').value.trim() ? JSON.parse(at('settings').value) : null } catch (e) { log(t('the settings are no JSON: {why}', { why: e.message }), 'error') }
}
function changed() { edits++; passed = null; at('save').disabled = true; at('checked').textContent = ''; delete at('checked').dataset.passed; at('result').replaceChildren() }
function messages(list) {
  write.mark(list.filter(m => m.line && m.file === 'event.ts'))
  at('messages').replaceChildren(...list.map(m => {
    const text = `${m.file ?? ''}${m.line ? ':' + m.line : ''} ${m.level}: ${m.text}`, li = make('li', { className: m.level })
    if (m.line && m.file === 'event.ts') li.append(make('button', { type: 'button', textContent: text, onclick: () => write.go(m) }))
    else li.textContent = text
    return li
  }))
}
let turn = 0, pause
async function compile() {
  // One that waits for the end of the typing is this one.
  clearTimeout(pause)
  const mine = ++turn
  changed(); at('state').textContent = t('Compiling'); at('start').disabled = at('check').disabled = true
  // A script can keep the compilers busy without end.
  let slow = false
  const late = setTimeout(() => { slow = true; tools.again() }, 60000)
  const r = await tools.ask({ script: write.text, game: kit.game, tests: at('tests').value })
  clearTimeout(late)
  // Another one was too slow, and this one waited behind it.
  if (r.error && !slow) return mine === turn && compile()
  if (slow) r.messages = [{ level: 'error', text: t('The compilers did not end within a minute. Write it with simpler types and smaller functions.') }]
  if (mine !== turn || chosen) return
  made = r.wasm ? r : null
  messages(r.messages)
  at('start').disabled = !made; at('check').disabled = !made?.plan
  // For test.mjs.
  document.documentElement.dataset.compiled = mine
  at('state').textContent = t(made ? 'Ready' : 'The script has a mistake')
}
const typed = () => { changed(); at('start').disabled = at('check').disabled = true; clearTimeout(pause); pause = setTimeout(compile, 500) }
at('tests').oninput = typed
const write = editor(at('script'), t('Script in TypeScript'), typed, (job) => tools.ask({ ...job, game: kit.game }))
at('settings').oninput = changed
for (const id of ['fuel', 'megabytes']) at(id).oninput = changed

function field(schema, value, set, id) {
  if (schema.type === 'boolean') return make('input', { id, type: 'checkbox', checked: value, onchange() { set(this.checked) } })
  if (schema.enum) return make('select', { id, onchange() { set(this.value) } }, ...schema.enum.map(v => make('option', { value: v, textContent: t(v), selected: v === value })))
  if (schema.type === 'integer' || schema.type === 'number') return make('input', { id, type: 'number', min: schema.minimum ?? '', max: schema.maximum ?? '', step: schema.type === 'integer' ? 1 : 'any', value, oninput() { set(this.valueAsNumber) } })
  if (schema.format === 'date-time') return make('input', { id, type: 'datetime-local', step: 1, value: value.slice(0, 19), oninput() { set(this.value ? this.value.padEnd(19, ':00') + 'Z' : '') } })
  if (schema.type === 'string') return make('input', { id, value, maxLength: schema.maxLength ?? 1000, oninput() { set(this.value) } })
  // More than two parts have their names beside them, and those with a text or a list a line of their own.
  if (schema.type === 'object' && Object.keys(schema.properties).length > 2) return make('div', { className: Object.values(schema.properties).some(s => s.type === 'array' || s.type === 'string' && !s.enum) ? 'item parts' : 'item' }, ...Object.entries(schema.properties).map(([k, s]) => { const name = `${id}-${k}`; return make('div', {}, make('label', { htmlFor: name, textContent: t(s.title) }), field(s, value[k], (v) => { value[k] = v; set(value) }, name)) }))
  if (schema.type === 'object') return make('div', { className: 'item' }, ...Object.entries(schema.properties).map(([k, s]) => { const f = field(s, value[k], (v) => { value[k] = v; set(value) }, `${id}-${k}`); f.ariaLabel = t(s.title); return f }))
  // A list: one line for each, and buttons for more and fewer.
  const box = make('div', { id, tabIndex: -1 }), draw = () => box.replaceChildren(...value.map((v, i) => {
    const row = make('div', { className: 'item' }, field(schema.items, v, (x) => { value[i] = x; set(value) }, `${id}-${i}`))
    if (value.length > (schema.minItems ?? 0)) row.append(make('button', { type: 'button', textContent: '✕', ariaLabel: t('Remove number {n}', { n: i + 1 }), onclick() { value.splice(i, 1); set(value); draw() } }))
    return row
  }), ...(value.length < (schema.maxItems ?? 100) ? [make('button', { type: 'button', textContent: t('Add'), onclick() { value.push(empty(schema.items)); set(value); draw() } })] : []))
  draw()
  return box
}
function form() {
  const show = () => {
    changed()
    const wrong = mistakes(chosen.schema, filled, '', t)
    at('result').replaceChildren(...wrong.map(w => make('li', { className: 'error', textContent: w })))
    at('start').disabled = at('check').disabled = wrong.length > 0
  }
  at('about').textContent = t(chosen.schema.description)
  at('form').replaceChildren(...Object.entries(chosen.schema.properties).map(([k, s]) => make('div', { className: 'field' }, make('label', { htmlFor: 'f-' + k, textContent: t(s.title) }), field(s, filled[k], (v) => { filled[k] = v; show() }, 'f-' + k), ...(s.description ? [make('small', { textContent: t(s.description) })] : []))))
  show()
}
at('form').onsubmit = (e) => e.preventDefault()
const names = () => { for (const o of at('template').options) if (o.value) o.textContent = t(kit.templates[o.value].schema.title) }
for (const name of Object.keys(kit.templates)) at('template').append(make('option', { value: name }))
names()
at('language').onchange = () => {
  // What nobody has changed yet speaks the new language too.
  const same = chosen && JSON.stringify(filled) === JSON.stringify(defaults(chosen.schema, t))
  language = at('language').value; localStorage.setItem('language', language)
  if (same) filled = defaults(chosen.schema, t)
  translate(); names(); at('state').textContent = ''; changed()
  if (chosen) form(); else compile()
  if (player) sees.player(player)
}
at('template').onchange = async () => {
  const name = at('template').value
  ++turn; changed(); chosen = null; now = null
  at('write').hidden = !!name; at('fill').hidden = !name; at('inside').open = !name
  if (!name) return compile()
  const one = kit.templates[name], wasm = new Uint8Array(await (await fetch(`templates/${name}.wasm`)).arrayBuffer())
  if (at('template').value !== name) return
  chosen = { ...one, name, wasm }; filled = defaults(one.schema, t); at('state').textContent = t('Ready')
  form()
}

// ---- the check

// The same tests in the browser's own engine, in a frame without rights. An endless script ends with the frame.
function inBrowser(job, stop) {
  return new Promise(yes => {
    const frame = make('iframe', { src: 'frame.html', hidden: true }), done = (r) => { clearTimeout(late); removeEventListener('message', hear); frame.remove(); yes(r) }
    const hear = (e) => { if (e.source === frame.contentWindow) done(e.data) }, late = setTimeout(() => done({ error: 'took longer than 20 seconds' }), 20000)
    frame.setAttribute('sandbox', 'allow-scripts')
    stop.addEventListener('abort', () => done({ error: 'stopped, because our engine stopped the script' }))
    frame.onload = () => frame.contentWindow.postMessage({ code, job }, '*')
    addEventListener('message', hear); document.body.append(frame)
  })
}
// A player who fits begins the event with its settings.
async function begins(wasm, functions, value) {
  const player = { name: 'Test', level: 1000, coins: 1000000, bought: [], things: [], saved: null, rewards: [], settings: {} }, r = await checker.ask({ do: 'open', wasm, functions, player, rules: kit.rules, now: Date.now(), ...limits() })
  if (r.error) return r
  const start = functions.ours.find(f => f.name === 'start')
  return start ? checker.ask({ do: 'call', name: 'start', with: start.parameters.length ? [value] : [], functions }) : { error: t('the script exports no function {name}', { name: 'start' }) }
}
async function check() {
  changed(); at('check').disabled = true; at('checked').textContent = t('Checking')
  const tell = (list, className) => at('result').append(...list.map(textContent => make('li', { className, textContent }))), mine = edits, value = structuredClone(settings()), late = setTimeout(() => checker.again(), 60000)
  try {
    // The preview may take more, to try something. What passes has to run in the game.
    if (limits().fuel > kit.rules.Steps || limits().bytes > kit.rules.Megabytes * 2 ** 20) return tell([t('The game gives an event {n} steps for a call and {mb} MB. Check it with that or less.', { n: number(kit.rules.Steps), mb: kit.rules.Megabytes })], 'error')
    if (chosen) {
      // The script of a template was tested when this panel was built. Here the settings are what is new.
      const { wasm, functions } = chosen, r = await begins(wasm, functions, value)
      if (r.error) return tell([r.error], 'error')
      if (mine !== edits) return
      passed = { wasm, functions, settings: value, template: chosen.name }; tell([t('The event begins with these settings and takes {n} steps.', { n: number(r.steps) })], 'good')
      return
    }
    const mademe = made, job = { plan: mademe.plan, modules: mademe.modules, imports: mademe.imports, wasm: mademe.wasm }
    const stop = new AbortController(), beside = inBrowser(job, stop.signal), r = await checker.ask({ do: 'play', plan: mademe.plan, wasm: mademe.wasm, ...limits() })
    if (r.error || r.lines.startsWith('!')) { stop.abort(); return tell([r.error ?? r.lines.slice(1)], 'error') }
    const own = parse(r.lines), tests = JSON.parse(at('tests').value), wrong = [...expectations(tests, own), ...over(tests, own, kit.rules)]
    // Here it may run without end.
    if (own.flat().some(step => step.some(e => e[0] === 'breaks'))) stop.abort()
    const other = await beside
    const all = other.error ? null : { 'this browser': parse(other.text), 'JZ on WasmCore': own, 'JZ on V8': parse(other.jz) }, found = all ? compare(mademe.plan, all, 'this browser') : { differences: [], digits: [] }
    if (mine !== edits) return
    const steps = Math.max(0, ...own.flat().map(s => s.steps ?? 0))
    tell(lines({ ...found, wrong, missing: other.error ? ['this browser: ' + other.error] : [] }, 'this browser'), wrong.length || found.differences.length ? 'error' : 'warn')
    if (!tests.tests.length) return tell([t('There is no test: the check says nothing about this script.')], 'error')
    if (wrong.length || found.differences.length) return
    // The tests bring settings of their own. Those that the game gets are tried too.
    const first = await begins(mademe.wasm, mademe.functions, value ?? null)
    if (mine !== edits) return
    if (first.error) return tell([t('The event does not begin with its settings: {why}', { why: first.error })], 'error')
    passed = { wasm: mademe.wasm, functions: mademe.functions, settings: value ?? undefined }
    tell([t(all ? '{n} tests give what they should, in our engine and in this browser.' : '{n} tests give what they should, in our engine.', { n: tests.tests.length }) + ' ' + t('The longest step took {n} steps of {most}.', { n: number(steps), most: number(limits().fuel) })], 'good')
  } catch (e) { tell([String(e?.message ?? e)], 'error') }
  finally {
    clearTimeout(late)
    if (mine !== edits) { passed = null; at('result').replaceChildren(); tell([t('Something changed while the check ran. Check it again.')], 'error') }
    // While somebody types, and with a mistake, both buttons stay shut.
    at('check').disabled = at('start').disabled || !chosen && !made?.plan
    at('checked').textContent = t(passed ? 'Passed' : 'Not passed'); at('checked').dataset.passed = !!passed; at('save').disabled = !passed
  }
}
at('check').onclick = check

// ---- the files

const save = (name, content, type) => { const a = make('a', { href: URL.createObjectURL(new Blob([content], { type })), download: name }); a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 10000) }
at('save').onclick = async () => {
  const name = at('name').value, version = at('version').valueAsNumber, utc = (id) => at(id).value ? at(id).value.slice(0, 16) + ':00Z' : null, begins = utc('begins'), ends = utc('ends')
  const bad = !isName(name) ? 'The name needs small letters, digits and -, 40 at most, and is no device of Windows such as nul.' : !(Number.isInteger(version) && version > 0) ? 'The version is a whole number.' : begins && ends && begins >= ends ? 'The event ends before it begins.' : null
  if (bad) { at('checked').textContent = t(bad); return }
  try {
    const key = at('key').files[0], wasm = key ? await sign(await key.text(), name, version, passed.wasm) : passed.wasm
    const hash = [...new Uint8Array(await crypto.subtle.digest('SHA-256', wasm))].map(b => b.toString(16).padStart(2, '0')).join('')
    const about = { name, version, begins, ends, module: { file: name + '.wasm', bytes: wasm.length, sha256: hash, signed: !!key, compiler: kit.compiler }, functions: passed.functions.theirs.map(f => f.name), ...(passed.template ? { template: passed.template } : {}), ...given(passed.functions, passed.settings) }
    save(name + '.wasm', wasm, 'application/wasm'); save(name + '.json', JSON.stringify(about, null, 2) + '\n', 'application/json')
    at('checked').textContent = t('Saved {name}.wasm and {name}.json', { name })
  } catch (e) { at('checked').textContent = t('Not saved: {why}', { why: e?.message ?? e }) }
}

// ---- the beginning

write.text = kit.example.script; at('tests').value = kit.example.tests; at('settings').value = kit.example.settings; at('game').value = kit.game
at('fuel').value = kit.rules.Steps / 1e6; at('megabytes').value = kit.rules.Megabytes
fresh(); sees.player(player)
try { await Promise.all([tools.ready, engine.ready, checker.ready]); await compile(); document.documentElement.dataset.ready = 'yes' }
catch (e) { at('state').textContent = e.message }
