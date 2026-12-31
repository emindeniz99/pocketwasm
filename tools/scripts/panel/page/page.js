// The page: what a person writes or fills in, the preview, the check, and the files to save. The compilers and the engine are in workers.
import { compare, expectations, lines, parse } from '../../compare.mjs'
import { archive, find, grouped, opened, plainly, report, told } from '../../failures.mjs'
import { place } from '../../lines.mjs'
import { defaults, empty, given, isName, mistakes, say, uses } from '../../settings.mjs'
import { over } from 'rules'
import { editor } from './editor.js'
import { isSigned, sign, signOrder } from './sign.js'
import { gifts, isLabel, isNumber, next as number_, order, tighter, times, within } from '../../order.mjs'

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
at('language').append(...[['en', 'English'], ...Object.entries(kit.languages).filter(([k]) => k !== 'en').map(([k, all]) => [k, all['']])].map(([value, textContent]) => make('option', { value, textContent, selected: value === language })))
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

let time = 0, begun = 0, last = 0, ahead = 0, player, clocks = {}
const log = (text, level = '', when = time) => {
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
const fresh = () => { player = { name: 'Ayşe', level: at('level').valueAsNumber || 0, coins: at('coins').valueAsNumber || 0, bought: at('before').checked ? ['before'] : [], things: [], saved: null, rewards: [], settings: remote() ?? {}, names: thingNames(), id: String(Math.random()) } }
const theFacts = () => ({ language, days: at('days').valueAsNumber || 0, country: at('country').value.trim().toUpperCase() })
const thingNames = () => Object.fromEntries(Object.keys(kit.rules.MostOfKind).map(k => [k, [t(k), t(k + 's')]]))
const thing = (i) => `${number(i?.count)} ${t(i?.count === 1 ? i.kind : i?.kind + 's')}`
function tick() {
  for (const c of viewClocks) c.at.textContent = clock(c.left - (time - c.since) / 1000)
  for (const [id, c] of Object.entries(clocks)) if (c) { const place = at(id).querySelector('.clock'); if (place) place.textContent = clock(c.left - (time - c.since) / 1000) }
}
// The coin of the preview.
const priced = (text, price) => price > 0 ? [make('span', { textContent: text }), make('b', { textContent: ` 🪙 ${number(price)}` })] : [text]
function seconds(id, value, when) { clocks[id] = typeof value?.secondsLeft === 'number' ? { left: value.secondsLeft, since: when } : null; return clocks[id] ? [make('span', { className: 'clock' })] : [] }
const sees = {
  log: ({ level, line, place, values }, when) => level === 'preview' ? log(t(line, values), 'warn', when) : place === undefined || level !== 'error' ? log(line, level === 'log' ? '' : level, when) : failed(line, place, when),
  call: ({ name, with: a }, when) => log(`${name}(${a.map(v => JSON.stringify(v)).join(', ')})`, '', when),
  player: (p) => { player = p; at('player').textContent = `${p.name}, ${t('level {n}', { n: p.level })}, ${t('{n} coins', { n: number(p.coins) })}${p.things.length ? '. ' + t('Has {things}', { things: p.things.map(thing).join(', ') }) : ''}` },
  shop(v, when) { at('shop').hidden = !v; const left = seconds('shop', v, when); if (v) at('shop').replaceChildren(make('b', { textContent: v.title }), t('{things} for {n} coins', { things: (v.items ?? []).map(thing).join(', '), n: number(v.price) }) + ' ', ...left); tick() },
  // Not every event does something when the player touches it.
  badge(v, when) { at('badge').hidden = !v; at('badge').disabled = !now?.functions.ours.some(f => f.name === 'touched'); const left = seconds('badge', v, when); if (v) at('badge').replaceChildren(v.text + ' ', ...left); tick() },
  view(parts, when) {
    const box = at('view'), wasHidden = box.hidden, before = new Set(drawnIds), focus = document.activeElement?.dataset?.part, from = document.activeElement?.selectionStart, typing = document.activeElement?.value
    box.hidden = !parts; viewClocks = []; drawnIds = parts?.map(p => p.id) ?? []
    if (!parts) return
    const use = (id, text) => usePart(id, text), inside = (id) => parts.filter(p => (p.in ?? '') === id)
    const make_ = (p) => {
      const one = drawPart(p)
      if (p.style) one.classList.add(...['title', 'small', 'main', 'quiet'].filter(s => s === p.style))
      if (['fade', 'grow', 'slide'].includes(p.move) && (wasHidden || p.id && !before.has(p.id))) one.classList.add(p.move)
      if (p.id) one.dataset.part = p.id
      return one
    }
    const drawPart = (p) => {
      const all = p.id ? inside(p.id) : []
      if (p.kind === 'column' || p.kind === 'scroll') return make('div', { className: p.kind === 'scroll' ? 'column scrolls' : 'column' }, ...all.map(make_))
      if (p.kind === 'row') return make('div', { className: 'lies' }, ...all.map(x => { const one = make_(x); one.style.flex = `${x.share > 0 ? x.share : 1} 1 0`; return one }))
      if (p.kind === 'tabs') { const open = Math.max(0, Math.min(p.value ?? 0, all.length - 1)); return make('div', { className: 'column' }, make('div', { className: 'lies' }, ...all.map((x, i) => make('button', { type: 'button', textContent: x.text ?? '', className: i === open ? 'main' : '', ariaPressed: i === open, onclick: () => use(p.id, String(i)) }))), ...(all[open] ? [make_(all[open])] : [])) }
      if (p.kind === 'picture') return kit.pictures.includes(p.picture) ? make('img', { src: `pictures/${p.picture}.png`, alt: '' }) : make('div', { className: 'picture', textContent: t('picture: {name}', { name: p.picture ?? '' }) })
      if (p.kind === 'button') return make('button', { type: 'button', onclick: () => use(p.id, '') }, ...priced(p.text ?? '', p.price))
      if (p.kind === 'bar') return make('progress', { value: Math.max(0, Math.min(1, p.value ?? 0)), max: 1 })
      if (p.kind === 'field') {
        // The player may have typed on since the script answered: only a text of the script's own takes the place of that.
        const mine = p.id === focus && typing !== undefined && (typedInto.get(p.id)?.has(p.text ?? '') ?? true)
        return make('input', { value: mine ? typing : p.text ?? '', maxLength: kit.rules.LettersInField, oninput() { if (!typedInto.has(p.id)) typedInto.set(p.id, new Set([p.text ?? ''])); typedInto.get(p.id).add(this.value); use(p.id, this.value) } })
      }
      if (p.kind === 'clock') { const e = make('p'); viewClocks.push({ at: e, left: p.value ?? 0, since: clockSince(p, when) }); return e }
      return make('p', { textContent: p.text ?? '', style: 'white-space: pre-line' })
    }
    box.replaceChildren(...inside('').map(make_), make('button', { type: 'button', textContent: t('Close'), className: 'quiet', onclick: () => use('close', '') }))
    const again = focus && box.querySelector(`[data-part="${focus}"]`)
    if (again) { again.focus(); if (from !== undefined && from !== null && again.setSelectionRange) again.setSelectionRange(from, from) }
    tick()
  },
  things(all) {
    at('things').hidden = !all?.length
    at('things').replaceChildren(...(all ?? []).map(one => make('button', { type: 'button', title: one.asset, onclick: () => usePart(one.id, '', true) }, kit.pictures.includes(one.asset) ? make('img', { src: `pictures/${one.asset}.png`, alt: one.asset }) : make('span', { textContent: one.asset }), make('small', { textContent: one.place + (one.animation ? ', ' + one.animation : '') }))))
  },
  dialog(v) {
    at('dialog').hidden = !v
    if (!v) return
    at('dialog').firstElementChild.replaceChildren(...(v.title ? [make('h3', { textContent: v.title })] : []), ...(v.picture ? [kit.pictures.includes(v.picture) ? make('img', { src: `pictures/${v.picture}.png`, alt: '' }) : make('div', { className: 'picture', textContent: t('picture: {name}', { name: v.picture }) })] : []), make('p', { textContent: v.text }), make('div', { className: 'row' }, ...(v.buttons ?? []).map((b, i) => make('button', { onclick: () => touch(i) }, ...priced(b, i === 0 ? v.price : 0))), make('button', { textContent: '✕', ariaLabel: t('Close'), onclick: () => touch(null) })))
    at('dialog').querySelector('button').focus()
  },
}
// A failure in plain words, also where the fold of the log is closed, with the line in the editor when the script stands there.
function failed(error, note, when = time) {
  log(error, 'error', when)
  const where = now && !chosen && place(note, now.names ?? [])
  at('trouble').textContent = (where ? t('Line {n}:', { n: where.line }) + ' ' : '') + plainly(error, t)
  if (where) { const mark = { ...where, column: write.first(where.line), level: 'error', text: plainly(error, t) }; write.mark([mark]); write.show(mark) }
}
function says(r, what) {
  at('nothing').hidden = !!r.error || ['shop', 'badge', 'dialog', 'view', 'things'].some(id => !at(id).hidden)
  if (r.steps !== undefined) { at('price').textContent = t('This event took {all} steps so far, {what} {last}. A call may take {most}.', { all: number(r.steps), what, last: number(r.steps - last), most: number(limits().fuel) }); last = r.steps }
  if (r.error) failed(r.error, r.place)
  else if (r.gives !== undefined && r.gives !== null) log(t('{what} gives {value}', { what, value: JSON.stringify(r.gives) }))
}
// The clocks of the view, each from the moment at which the script gave it.
let viewClocks = [], drawnIds = [], given_since = new Map(), typedInto = new Map()
const clockSince = (p, when) => { const key = p.id ?? 'x' + (p.in ?? ''), old = given_since.get(key); if (old && old.value === p.value) return old.when; given_since.set(key, { value: p.value, when }); return when }
const usePart = async (id, text, isThing = false) => says(await engine.ask({ do: 'used', id, text, isThing, functions: now.functions }), t('the answer'))
at('tell').onclick = async () => { if (now) says(await engine.ask({ do: 'happen', name: at('what').value, value: at('value').valueAsNumber || 0, functions: now.functions }), 'happened') }
let made = null, now = null
async function start() {
  const current = chosen ? { wasm: chosen.wasm, functions: chosen.functions } : made, with_ = settings()
  if (!current?.wasm || with_ === undefined) return
  // The days that passed stay passed, until a new player comes.
  ahead += time
  now = current; time = 0; last = 0; begun = Date.now() + ahead; forget(); at('trouble').textContent = ''
  if (!player) fresh()
  player.settings = remote() ?? {}; player.names = thingNames(); player.facts = theFacts()
  given_since = new Map(); typedInto = new Map(); at('happens').hidden = !current.functions.ours.some(f => f.name === 'happened')
  const r = await engine.ask({ do: 'open', wasm: current.wasm, functions: current.functions, player, rules: kit.rules, now: begun, ...limits() })
  says(r, t('the beginning'))
  const first = r.error ? r : await call('start', current.functions.ours.find(f => f.name === 'start')?.parameters.length ? [with_] : [])
  if (first?.error && chosen) { const which = await culprit(current.wasm, current.functions, with_); if (which && now === current) at('trouble').textContent += ' ' + t('It is about the setting "{name}".', { name: which }) }
}
async function call(name, a = []) {
  if (!now?.functions.ours.some(f => f.name === name)) { log(t('the script exports no function {name}', { name }), 'error'); return }
  const r = await engine.ask({ do: 'call', name, with: a, functions: now.functions })
  says(r, name)
  return r
}
const touch = async (button) => says(await engine.ask({ do: 'touch', button }), t('the answer'))
at('shop').onclick = at('badge').onclick = () => call('touched')
at('start').onclick = start
at('again').onclick = () => { fresh(); ahead = time = 0; sees.player(player); start() }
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
  // Somebody chose a template while this one waited, or before the page was ready: that has its buttons already.
  if (at('template').value) return
  const mine = ++turn
  changed(); at('state').textContent = t('Compiling'); at('start').disabled = at('check').disabled = true
  // A script can keep the compilers busy without end.
  let slow = false
  const late = setTimeout(() => { slow = true; tools.again() }, 60000)
  const { text } = write, r = await tools.ask({ script: text, game: kit.game, tests: at('tests').value, oldest: kit.oldest })
  clearTimeout(late)
  // Another one was too slow, and this one waited behind it.
  if (r.error && !slow) return mine === turn && compile()
  if (slow) r.messages = [{ level: 'error', text: t('The compilers did not end within a minute. Write it with simpler types and smaller functions.') }]
  if (mine !== turn || chosen) return
  made = r.wasm ? { ...r, text } : null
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
  // A long text can have more than one line.
  if (schema.type === 'string' && schema.maxLength >= 200) return make('textarea', { id, value, rows: 3, maxLength: schema.maxLength, oninput() { set(this.value) } })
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
    let isWrong = false
    for (const [k, s] of Object.entries(chosen.schema.properties)) { const wrong = mistakes(s, filled[k], t(s.title), t, true); at('wrong-' + k).textContent = wrong.join('\n'); isWrong ||= wrong.length > 0 }
    at('start').disabled = at('check').disabled = isWrong
    at('state').textContent = t(isWrong ? 'Something below is not right yet' : 'Ready')
  }
  at('about').textContent = t(chosen.schema.description)
  at('form').replaceChildren(...Object.entries(chosen.schema.properties).map(([k, s]) => make('div', { className: 'field' }, make('label', { htmlFor: 'f-' + k, textContent: t(s.title) }), field(s, filled[k], (v) => { filled[k] = v; show() }, 'f-' + k), make('div', { id: 'wrong-' + k, className: 'wrong', role: 'status', style: 'white-space: pre-line' }), ...(s.description ? [make('small', { textContent: t(s.description) })] : []))))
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
  translate(); names(); here(); at('state').textContent = ''; changed()
  if (chosen) form(); else compile()
  if (player) sees.player(player)
}
// The name that the page chose itself.
let named = at('name').value
at('template').onchange = async () => {
  const name = at('template').value
  ++turn; changed(); chosen = null; now = null; ahead = time = 0; at('nothing').hidden = true
  at('write').hidden = !!name; at('fill').hidden = !name; at('inside').open = !name
  if (!name) return compile()
  if (at('name').value === named) at('name').value = named = name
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
  const player = { name: 'Test', level: 1000, coins: 1000000, bought: value.buyers === 'buyers' ? ['before'] : [], things: [], saved: null, rewards: [], settings: {}, facts: { days: 10000, country: value.countries?.[0] ?? '' } }, r = await checker.ask({ do: 'open', wasm, functions, player, rules: kit.rules, now: Date.now(), ...limits() })
  if (r.error) return r
  const start = functions.ours.find(f => f.name === 'start')
  return start ? checker.ask({ do: 'call', name: 'start', with: start.parameters.length ? [value] : [], functions }) : { error: t('the script exports no function {name}', { name: 'start' }) }
}
// The setting for which a template does not begin: the one that lets it begin when it has its first value again. Null: none, or not one alone.
async function culprit(wasm, functions, value) {
  const { schema } = chosen, first = defaults(schema, t)
  if (!(await begins(wasm, functions, value)).error) return null
  for (const [k, s] of Object.entries(schema.properties)) {
    if (JSON.stringify(value[k]) === JSON.stringify(first[k])) continue
    if (!(await begins(wasm, functions, { ...value, [k]: first[k] })).error) return t(s.title)
  }
  return null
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
      if (r.error) { const which = await culprit(wasm, functions, value); return tell([plainly(r.error, t) + (which ? ' ' + t('It is about the setting "{name}".', { name: which }) : '')], 'error') }
      if (mine !== edits) return
      passed = { wasm, functions, settings: value, template: chosen.name, files: [{ name: chosen.name + '.ts', text: chosen.text }] }; tell([t('The event begins with these settings and takes {n} steps.', { n: number(r.steps) })], 'good')
      const unknown = Object.entries(value).filter(([k, v]) => /picture$/i.test(k) && v && !kit.pictures.includes(v)).map(([, v]) => v)
      if (unknown.length) tell([t('This panel has no picture {names}. The game needs one with this name.', { names: unknown.join(', ') })], 'warn')
      return
    }
    const mademe = made, job = { plan: mademe.plan, modules: mademe.modules, imports: mademe.imports, wasm: mademe.own }
    const stop = new AbortController(), beside = inBrowser(job, stop.signal), r = await checker.ask({ do: 'play', plan: mademe.plan, wasm: mademe.wasm, ...limits() })
    if (r.error || r.lines.startsWith('!')) { stop.abort(); return tell([r.error ?? r.lines.slice(1)], 'error') }
    const own = parse(r.lines, mademe.names), tests = JSON.parse(at('tests').value), wrong = [...expectations(tests, own), ...over(tests, own, kit.rules)]
    // Here it may run without end.
    if (own.flat().some(step => step.some(e => e[0] === 'breaks'))) stop.abort()
    const other = await beside
    const all = other.error ? null : { 'this browser': parse(other.text, mademe.names), 'JZ on PocketWasm': own, 'JZ on V8': parse(other.jz, mademe.names) }, found = all ? compare(mademe.plan, all, 'this browser') : { differences: [], digits: [] }
    if (mine !== edits) return
    const steps = Math.max(0, ...own.flat().map(s => s.steps ?? 0))
    tell(lines({ ...found, wrong, missing: other.error ? ['this browser: ' + other.error] : [] }, 'this browser'), wrong.length || found.differences.length ? 'error' : 'warn')
    if (!tests.tests.length) return tell([t('There is no test: the check says nothing about this script.')], 'error')
    if (wrong.length || found.differences.length) return
    // The tests bring settings of their own. Those that the game gets are tried too.
    const first = await begins(mademe.wasm, mademe.functions, value ?? null)
    if (mine !== edits) return
    if (first.error) { const where = place(first.place, mademe.names); return tell([t('The event does not begin with its settings: {why}', { why: (where ? t('Line {n}:', { n: where.line }) + ' ' : '') + plainly(first.error, t) })], 'error') }
    passed = { tests_: tests, own, wasm: mademe.wasm, functions: mademe.functions, settings: value ?? undefined, tests: at('tests').value, files: [{ name: 'event.ts', text: mademe.text }] }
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
  const bad = !isName(name) ? 'The name needs small letters from a to z, digits and -, 40 at most. Some short names such as nul or con do not work.' : !(Number.isInteger(version) && version > 0) ? 'The version is a whole number.' : begins && ends && begins >= ends ? 'The event ends before it begins.' : null
  at('unsaved').textContent = bad ? t(bad) : ''
  // No older "Saved" beside it.
  if (bad) { at('checked').textContent = ''; return }
  try {
    const most = gifts(at('gifts').value, kit.rules), giftsInDay = times(at('times').value.trim(), kit.rules), channel = at('channel').value.trim()
    const much = passed.template ? mistakes(within(kit.templates[passed.template].schema, most), passed.settings, '', t, true)[0] : over(passed.tests_, passed.own, tighter(kit.rules, most))[0]
    if (much) throw new Error(much)
    if (!isLabel(channel)) throw new Error(t('a channel has small letters, digits and .-_'))
    const key = at('key').files[0], wasm = key ? await sign(await key.text(), name, version, passed.wasm) : passed.wasm
    const hash = [...new Uint8Array(await crypto.subtle.digest('SHA-256', wasm))].map(b => b.toString(16).padStart(2, '0')).join('')
    if (key && !isLabel(kit.id)) throw new Error(t('a signed event says for which game it is: write "game" into apps.json beside game.d.ts, and make this panel again'))
    // The number of an order has to grow, and only the last order says how far it is.
    const last = at('last').files[0], old = last && await last.text(), before = old && JSON.parse(old)
    if (key && version > 1 && !last) throw new Error(t('choose the NAME.json that your server has now: the number of a signed event has to be higher than the last one'))
    if (last && !(before?.name === name && isNumber(before.serial))) throw new Error(t('the last NAME.json is of another event'))
    if (key && before?.signature && !await isSigned(await key.text(), old)) throw new Error(t('the last NAME.json is not signed with this key: somebody changed it'))
    const about = { name, version, serial: number_(before?.serial ?? 0, version - 1), game: kit.id, channel, gifts: most.length ? most : undefined, giftsInDay, begins, ends, module: { file: `${name}.${version}.wasm`, bytes: wasm.length, sha256: hash, signed: !!key, compiler: kit.compiler }, ...uses(passed.functions), ...(passed.template ? { template: passed.template } : {}), ...given(passed.functions, passed.settings) }
    save(`${name}.${version}.wasm`, wasm, 'application/wasm'); save(name + '.json', key ? await signOrder(await key.text(), order(about)) : order(about), 'application/json')
    save(`${name}.${version}.source.json`, archive({ ...about, sha256: hash, tests: passed.tests, files: passed.files }), 'application/json')
    at('checked').textContent = t('Saved {name}.{version}.wasm and {name}.json, and {name}.{version}.source.json for your team', { name, version })
    // It is not the last one any more.
    at('last').value = ''
  } catch (e) { at('unsaved').textContent = t('Not saved: {why}', { why: e?.message ?? e }) }
}

at('stop').onclick = async () => {
  at('unsaved').textContent = ''
  try {
    const last = at('last').files[0], key = at('key').files[0], old = last && await last.text(), before = old && JSON.parse(old)
    if (!before) throw new Error(t('choose the NAME.json that your server has now'))
    if (!isName(before.name) || !isNumber(before.version) || !isNumber(before.serial)) throw new Error(t('this is no NAME.json of an event'))
    if (before.signature && !key) throw new Error(t('the event is signed: choose the key too'))
    if (key && before.signature && !await isSigned(await key.text(), old)) throw new Error(t('the last NAME.json is not signed with this key: somebody changed it'))
    const now = new Date().toISOString().slice(0, 19) + 'Z', text = order({ ...before, serial: number_(before.serial), begins: before.begins && before.begins < now ? before.begins : null, ends: now })
    save(before.name + '.json', key ? await signOrder(await key.text(), text) : text, 'application/json')
    at('stopped').textContent = t('Saved {name}.json, number {n}. Put it on your server now: no game begins this event after it.', { name: before.name, n: before.serial + 1 }); at('last').value = ''
  } catch (e) { at('unsaved').textContent = t('Not saved: {why}', { why: e?.message ?? e }) }
}

// ---- an event that was saved before

const settingsOf = (one) => one?.start === undefined ? '' : one.startIs === 'string' ? JSON.stringify(one.start) : one.start
at('open').onchange = async () => {
  const f = at('open').files[0], one = f && opened(await f.text())
  if (!f) return
  if (!one || one.template && !kit.templates[one.template]) { at('state').textContent = t(one ? 'This panel does not have the template of this event.' : 'This is no source file of the panel.'); return }
  at('template').value = one.template ?? ''; await at('template').onchange()
  // A setting that is new since then keeps its first value.
  if (one.template) { filled = { ...filled, ...Object.fromEntries(Object.entries(JSON.parse(one.start)).filter(([k]) => k in filled)) }; form() }
  else { write.text = one.files[0].text; at('tests').value = one.tests ?? '{ "tests": [] }'; at('settings').value = settingsOf(one); await compile() }
  next(one)
  for (const id of ['begins', 'ends']) at(id).value = one[id]?.slice(0, 16) ?? ''
  here(); at('state').textContent = t('Opened. The next version is {n}.', { n: one.version + 1 }); at('open').value = ''
}
// What is saved now takes the place of this one.
const next = (one) => { at('name').value = one.name; at('version').value = one.version + 1 }
const here = () => { at('here').textContent = ['begins', 'ends'].filter(id => at(id).value).map(id => t(id === 'begins' ? 'Begins here: {time}' : 'Ends here: {time}', { time: new Date(at(id).value + 'Z').toLocaleString(language, { dateStyle: 'full', timeStyle: 'short' }) })).join('. ') }
at('begins').oninput = at('ends').oninput = here

// ---- a report from a phone

let kept = null
at('source').onchange = async () => { const f = at('source').files[0]; kept = f ? opened(await f.text()) : null; if (f && !kept) at('found').textContent = t('This is no source file of the panel.'); else look() }
at('report').oninput = look
async function look() {
  const out = at('found'), { groups, all } = grouped(at('report').value)
  out.textContent = ''
  // Many, as the server wrote them down: one in each line. The editor shows the line of the first kind.
  if (all > 1 && groups.length) out.append(...groups.slice(0, 20).map(g => make('p', { textContent: t('{n} times: event {name}, version {version}.', { n: number(g.count), name: g.name ?? '?', version: g.version ?? '?' }) + ' ' + told(g, t) })))
  const one = all > 1 && groups.length ? report(at('report').value.split('\n').find(l => { const r = report(l), g = groups[0]; return r && r.name === g.name && r.version === g.version && r.error === g.error && r.call === g.call && r.note === g.note })) : report(at('report').value)
  if (!at('report').value.trim()) return
  if (!one) { out.textContent = t('This is no report of an event.'); return }
  const found_ = [told(one, t)], says = (text, values) => found_.push(t(text, values))
  if (one.name) says('Event {name}, version {version}.', { name: one.name, version: one.version ?? '?' })
  const other = kept && (one.name && one.name !== kept.name || one.version && one.version !== kept.version)
  if (other) says('The source file is that of {name}, version {version}: take the right one.', { name: kept.name, version: kept.version })
  const from = other ? null : kept ?? (chosen ? { files: [{ name: chosen.name + '.ts', text: chosen.text }] } : { files: [{ name: 'event.ts', text: write.text }] }), found = from && one.note && find(one.note, from)
  if (!one.note) says('It does not say a line.')
  else if (!found && !other) says('Its line is in another file or another version. Choose the source file of this version.')
  if (found) {
    if (!kept) says('Without its source file, this is the line in what stands here now.')
    // The text of that version, and also that of a template, opens in the editor.
    if (at('template').value) { at('template').value = ''; await at('template').onchange() }
    // Its tests and settings belong to it: those of another script would only be wrong.
    if (write.text !== found.text) { write.text = found.text; at('tests').value = kept?.tests ?? '{ "tests": [] }'; at('settings').value = settingsOf(kept); await compile() }
    if (kept) next(kept)
    const mark = { line: found.line, column: write.first(found.line), level: 'error', text: told(one, t) }
    write.mark([mark]); write.show(mark)
    says('Line {n}: {text}', { n: found.line, text: found.text.split('\n')[found.line - 1]?.trim() ?? '' })
  }
  out.append(...found_.map(x => make('p', { textContent: x })), ...(one.calls.length ? [make('pre', { textContent: one.calls.join('\n') })] : []))
}

// ---- the beginning

write.text = kit.example.script; at('tests').value = kit.example.tests; at('settings').value = kit.example.settings; at('game').value = kit.game
at('fuel').value = kit.rules.Steps / 1e6; at('megabytes').value = kit.rules.Megabytes
fresh(); sees.player(player)
try { await Promise.all([tools.ready, engine.ready, checker.ready]); at('what').append(...(await engine.ask({ do: 'happenings' })).names.map(n => make('option', { value: n, textContent: n }))); await compile(); document.documentElement.dataset.ready = 'yes' }
catch (e) { at('state').textContent = e.message }
