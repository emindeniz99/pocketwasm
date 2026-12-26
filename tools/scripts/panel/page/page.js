// The page: what a person writes or fills in, the preview, the check, and the files to save. The compilers and the engine are in workers.
import { compare, expectations, lines, parse } from '../../compare.mjs'
import { defaults, mistakes } from '../../settings.mjs'
import { editor } from './editor.js'
import { sign } from './sign.js'

const at = (id) => document.getElementById(id), make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
const kit = await (await fetch('kit.json')).json(), code = await (await fetch('browser.js')).text()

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
const tools = worker('tools.js'), engine = worker('engine.js', ({ show, value }) => sees[show](value)), checker = worker('engine.js')
const limits = () => ({ fuel: at('fuel').valueAsNumber * 1e6, bytes: at('megabytes').valueAsNumber * 2 ** 20 })

// ---- the preview

let time = 0, begun = 0, last = 0, player, clocks = {}
const log = (text, level = '') => { at('log').append(make('li', { textContent: `${clock(time / 1000)}  ${text}`, className: level })); at('log').scrollTop = 1e9 }
const clock = (s) => { s = Math.max(0, Math.round(s)); const two = (n) => String(n).padStart(2, '0'); return (s >= 86400 ? Math.floor(s / 86400) + 'd ' : '') + two(Math.floor(s / 3600) % 24) + ':' + two(Math.floor(s / 60) % 60) + ':' + two(s % 60) }
const remote = () => { try { return JSON.parse(at('remote').value || '{}') } catch (e) { log('the settings of the server are no JSON: ' + e.message, 'error') } }
const fresh = () => { player = { name: 'Ayşe', level: at('level').valueAsNumber || 0, coins: at('coins').valueAsNumber || 0, bought: [], things: [], saved: null, rewards: [], settings: remote() ?? {} } }
const thing = (i) => `${i?.count} ${i?.kind}`
function tick() {
  for (const [id, c] of Object.entries(clocks)) if (c) { const place = at(id).querySelector('.clock'); if (place) place.textContent = clock(c.left - (time - c.since) / 1000) }
}
function seconds(id, value) { clocks[id] = typeof value?.secondsLeft === 'number' ? { left: value.secondsLeft, since: time } : null; return clocks[id] ? [make('span', { className: 'clock' })] : [] }
const sees = {
  log: ({ level, line }) => log(line, level === 'log' ? '' : level),
  call: ({ name, with: a }) => log(`${name}(${a.map(v => JSON.stringify(v)).join(', ')})`),
  player: (p) => { player = p; at('player').textContent = `${p.name}, level ${p.level}, ${p.coins} coins${p.things.length ? '. Has ' + p.things.join(', ') : ''}` },
  shop(v) { at('shop').hidden = !v; const left = seconds('shop', v); if (v) at('shop').replaceChildren(make('b', { textContent: v.title }), `${(v.items ?? []).map(thing).join(', ')} for ${v.price} coins `, ...left); tick() },
  badge(v) { at('badge').hidden = !v; const left = seconds('badge', v); if (v) at('badge').replaceChildren(v.text + ' ', ...left); tick() },
  dialog(v) {
    at('dialog').hidden = !v
    if (!v) return
    at('dialog').firstElementChild.replaceChildren(...(v.title ? [make('h3', { textContent: v.title })] : []), ...(v.picture ? [make('div', { className: 'picture', textContent: `picture: ${v.picture}` })] : []), make('p', { textContent: v.text }), make('div', { className: 'row' }, ...(v.buttons ?? []).map((b, i) => make('button', { textContent: b, onclick: () => touch(i) })), make('button', { textContent: '✕', ariaLabel: 'Close', onclick: () => touch(null) })))
    at('dialog').querySelector('button').focus()
  },
}
function says(r, what) {
  if (r.steps !== undefined) { at('price').textContent = `This event took ${r.steps.toLocaleString('en')} steps so far, ${what} ${(r.steps - last).toLocaleString('en')}. A call may take ${limits().fuel.toLocaleString('en')}.`; last = r.steps }
  if (r.error) log(r.error, 'error')
  else if (r.gives !== undefined && r.gives !== null) log(`${what} gives ${JSON.stringify(r.gives)}`)
}
let made = null, now = null
async function start() {
  const current = chosen ? { wasm: chosen.wasm, functions: chosen.functions } : made, with_ = settings()
  if (!current?.wasm || with_ === undefined) return
  now = current; time = 0; last = 0; begun = Date.now(); at('log').replaceChildren()
  if (!player) fresh()
  player.settings = remote() ?? {}
  const r = await engine.ask({ do: 'open', wasm: current.wasm, functions: current.functions, player, now: begun, ...limits() })
  says(r, 'the beginning')
  if (!r.error) await call('start', current.functions.ours.find(f => f.name === 'start')?.parameters.length ? [with_] : [])
}
async function call(name, a = []) {
  if (!now?.functions.ours.some(f => f.name === name)) { log(`the script exports no function ${name}`, 'error'); return }
  says(await engine.ask({ do: 'call', name, with: a, functions: now.functions }), name)
}
const touch = async (button) => says(await engine.ask({ do: 'touch', button }), 'the answer')
at('shop').onclick = () => call('touched')
at('start').onclick = start
at('again').onclick = () => { fresh(); sees.player(player); start() }
for (const b of document.querySelectorAll('[data-time]')) b.onclick = async () => {
  if (!now) return
  const ms = +b.dataset.time, r = await engine.ask({ do: 'advance', milliseconds: ms })
  time += ms; tick(); says(r, 'the time')
}

// ---- the script or the template

let chosen = null, filled = null, passed = null
const settings = () => {
  if (chosen) return filled
  try { return at('settings').value.trim() ? JSON.parse(at('settings').value) : null } catch (e) { log('the settings are no JSON: ' + e.message, 'error') }
}
function changed() { passed = null; at('save').disabled = true; at('checked').textContent = ''; at('result').replaceChildren() }
function messages(list) {
  write.mark(list.filter(m => m.line && m.file === 'event.ts'))
  at('messages').replaceChildren(...list.map(m => {
    const text = `${m.file ?? ''}${m.line ? ':' + m.line : ''} ${m.level}: ${m.text}`, li = make('li', { className: m.level })
    if (m.line && m.file === 'event.ts') li.append(make('button', { type: 'button', textContent: text, onclick: () => write.go(m) }))
    else li.textContent = text
    return li
  }))
}
let turn = 0
async function compile() {
  const mine = ++turn
  changed(); at('state').textContent = 'Compiling'; at('start').disabled = at('check').disabled = true
  const r = await tools.ask({ script: write.text, game: kit.game, tests: at('tests').value })
  if (mine !== turn || chosen) return
  made = r.wasm ? r : null
  messages(r.messages)
  at('start').disabled = !made; at('check').disabled = !made?.plan
  // For test.mjs.
  document.documentElement.dataset.compiled = mine
  at('state').textContent = made ? `${made.wasm.length.toLocaleString('en')} bytes` : 'The script has a mistake'
}
let pause
const typed = () => { changed(); at('start').disabled = at('check').disabled = true; clearTimeout(pause); pause = setTimeout(compile, 500) }
at('tests').oninput = typed
const write = editor(at('script'), 'Script in TypeScript', typed, (job) => tools.ask({ ...job, game: kit.game }))
at('settings').oninput = changed
for (const id of ['fuel', 'megabytes']) at(id).oninput = changed

function field(schema, value, set, id) {
  if (schema.type === 'boolean') return make('input', { id, type: 'checkbox', checked: value, onchange() { set(this.checked) } })
  if (schema.enum) return make('select', { id, onchange() { set(this.value) } }, ...schema.enum.map(v => make('option', { value: v, textContent: v, selected: v === value })))
  if (schema.type === 'integer' || schema.type === 'number') return make('input', { id, type: 'number', min: schema.minimum ?? '', max: schema.maximum ?? '', step: schema.type === 'integer' ? 1 : 'any', value, oninput() { set(this.valueAsNumber) } })
  if (schema.format === 'date-time') return make('input', { id, type: 'datetime-local', step: 1, value: value.slice(0, 19), oninput() { set(this.value ? this.value.padEnd(19, ':00') + 'Z' : '') } })
  if (schema.type === 'string') return make('input', { id, value, maxLength: schema.maxLength ?? 1000, oninput() { set(this.value) } })
  if (schema.type === 'object') return make('div', { className: 'item' }, ...Object.entries(schema.properties).map(([k, s]) => { const f = field(s, value[k], (v) => { value[k] = v; set(value) }, `${id}-${k}`); f.ariaLabel = s.title; return f }))
  // A list: one line for each, and buttons for more and fewer.
  const box = make('div', { id, tabIndex: -1 }), draw = () => box.replaceChildren(...value.map((v, i) => {
    const row = make('div', { className: 'item' }, field(schema.items, v, (x) => { value[i] = x; set(value) }, `${id}-${i}`))
    if (value.length > (schema.minItems ?? 0)) row.append(make('button', { type: 'button', textContent: '✕', ariaLabel: `Remove ${schema.title} ${i + 1}`, onclick() { value.splice(i, 1); set(value); draw() } }))
    return row
  }), ...(value.length < (schema.maxItems ?? 100) ? [make('button', { type: 'button', textContent: 'Add', onclick() { value.push(schema.items.type === 'object' ? Object.fromEntries(Object.entries(schema.items.properties).map(([k, s]) => [k, s.enum?.[0] ?? s.minimum ?? ''])) : ''); set(value); draw() } })] : []))
  draw()
  return box
}
function form() {
  const show = () => {
    changed()
    const wrong = mistakes(chosen.schema, filled)
    at('result').replaceChildren(...wrong.map(w => make('li', { className: 'error', textContent: w })))
    at('start').disabled = at('check').disabled = wrong.length > 0
  }
  at('about').textContent = chosen.schema.description
  at('form').replaceChildren(...Object.entries(chosen.schema.properties).map(([k, s]) => make('div', { className: 'field' }, make('label', { htmlFor: 'f-' + k, textContent: s.title }), field(s, filled[k], (v) => { filled[k] = v; show() }, 'f-' + k), ...(s.description ? [make('small', { textContent: s.description })] : []))))
  show()
}
at('form').onsubmit = (e) => e.preventDefault()
for (const [name, t] of Object.entries(kit.templates)) at('template').append(make('option', { value: name, textContent: t.schema.title }))
at('template').onchange = async () => {
  const name = at('template').value
  ++turn; changed(); chosen = null; now = null
  at('write').hidden = !!name; at('fill').hidden = !name
  if (!name) return compile()
  const t = kit.templates[name], wasm = new Uint8Array(await (await fetch(`templates/${name}.wasm`)).arrayBuffer())
  if (at('template').value !== name) return
  chosen = { ...t, name, wasm }; filled = defaults(t.schema); at('state').textContent = 'Nothing to compile'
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
async function check() {
  changed(); at('check').disabled = true; at('checked').textContent = 'Checking'
  const say = (list, className) => at('result').append(...list.map(textContent => make('li', { className, textContent }))), mine = turn, value = structuredClone(settings()), late = setTimeout(() => checker.again(), 60000)
  try {
    if (chosen) {
      // The script of a template was tested when this panel was built. Here the settings are what is new: a player who fits begins the event.
      const { wasm, functions } = chosen, p = { name: 'Test', level: 1000, coins: 1000000, bought: [], things: [], saved: null, rewards: [], settings: {} }
      let r = await checker.ask({ do: 'open', wasm, functions, player: p, now: Date.now(), ...limits() })
      if (!r.error) r = await checker.ask({ do: 'call', name: 'start', with: [value], functions })
      if (r.error) return say([r.error], 'error')
      if (mine !== turn) return
      passed = { wasm, functions, settings: value }; say([`The event begins with these settings and takes ${r.steps.toLocaleString('en')} steps.`], 'good')
      return
    }
    const mademe = made, job = { plan: mademe.plan, modules: mademe.modules, imports: mademe.imports, wasm: mademe.wasm }
    const stop = new AbortController(), beside = inBrowser(job, stop.signal), r = await checker.ask({ do: 'play', plan: mademe.plan, wasm: mademe.wasm, ...limits() })
    if (r.error || r.lines.startsWith('!')) { stop.abort(); return say([r.error ?? r.lines.slice(1)], 'error') }
    const own = parse(r.lines), tests = JSON.parse(at('tests').value), wrong = expectations(tests, own)
    // Here it may run without end.
    if (own.flat().some(step => step.some(e => e[0] === 'breaks'))) stop.abort()
    const other = await beside
    const all = other.error ? null : { 'this browser': parse(other.text), 'JZ on WasmCore': own, 'JZ on V8': parse(other.jz) }, found = all ? compare(mademe.plan, all, 'this browser') : { differences: [], digits: [] }
    if (mine !== turn) return
    const steps = Math.max(0, ...own.flat().map(s => s.steps ?? 0))
    say(lines({ ...found, wrong, missing: other.error ? ['this browser: ' + other.error] : [] }, 'this browser'), wrong.length || found.differences.length ? 'error' : 'warn')
    if (!tests.tests.length) return say(['There is no test: the check says nothing about this script.'], 'error')
    if (wrong.length || found.differences.length) return
    passed = { wasm: mademe.wasm, functions: mademe.functions, settings: value ?? undefined }
    say([`${tests.tests.length} tests give what they should${all ? ', in our engine and in this browser' : ' in our engine'}. The longest step took ${steps.toLocaleString('en')} steps of ${limits().fuel.toLocaleString('en')}.`], 'good')
  } catch (e) { say([String(e?.message ?? e)], 'error') }
  finally { clearTimeout(late); at('check').disabled = false; at('checked').textContent = passed ? 'Passed' : 'Not passed'; at('save').disabled = !passed }
}
at('check').onclick = check

// ---- the files

const save = (name, content, type) => { const a = make('a', { href: URL.createObjectURL(new Blob([content], { type })), download: name }); a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 10000) }
at('save').onclick = async () => {
  const name = at('name').value, version = at('version').valueAsNumber, utc = (id) => at(id).value ? at(id).value.slice(0, 16) + ':00Z' : null, begins = utc('begins'), ends = utc('ends')
  const bad = !/^[a-z0-9-]+$/.test(name) ? 'The name needs small letters, digits and -.' : !(Number.isInteger(version) && version > 0) ? 'The version is a whole number.' : begins && ends && begins >= ends ? 'The event ends before it begins.' : null
  if (bad) { at('checked').textContent = bad; return }
  try {
    const key = at('key').files[0], wasm = key ? await sign(await key.text(), name, version, passed.wasm) : passed.wasm
    const hash = [...new Uint8Array(await crypto.subtle.digest('SHA-256', wasm))].map(b => b.toString(16).padStart(2, '0')).join('')
    const about = { name, version, begins, ends, module: { file: name + '.wasm', bytes: wasm.length, sha256: hash, signed: !!key, compiler: kit.compiler }, functions: passed.functions.theirs.map(f => f.name), ...(chosen ? { template: chosen.name } : {}), ...(passed.settings === undefined ? {} : { start: JSON.stringify(passed.settings) }) }
    save(name + '.wasm', wasm, 'application/wasm'); save(name + '.json', JSON.stringify(about, null, 2) + '\n', 'application/json')
    at('checked').textContent = `Saved ${name}.wasm and ${name}.json`
  } catch (e) { at('checked').textContent = 'Not saved: ' + (e?.message ?? e) }
}

// ---- the beginning

write.text = kit.example.script; at('tests').value = kit.example.tests; at('settings').value = kit.example.settings; at('game').value = kit.game
fresh(); sees.player(player)
try { await Promise.all([tools.ready, engine.ready, checker.ready]); await compile(); document.documentElement.dataset.ready = 'yes' }
catch (e) { at('state').textContent = e.message }
