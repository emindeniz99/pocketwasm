// The page: a script or a plugin goes to the engine in its worker, and what tools/run says about it comes back as lines.
import { javascript } from '@codemirror/lang-javascript'
import { StreamLanguage } from '@codemirror/language'
import { lua } from '@codemirror/legacy-modes/mode/lua'
import { EditorView } from '@codemirror/view'
import { editor } from '../../scripts/panel/page/editor.js'
import { worker } from '../../scripts/panel/page/worker.js'
import { fromAddress, toAddress } from './address.js'

const at = (id) => document.getElementById(id), make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
const kit = await (await fetch('kit.json')).json(), engine = worker('engine.js')
const highlights = { js: javascript(), lua: StreamLanguage.define(lua) }, written = (language) => [highlights[language], EditorView.lineWrapping]
engine.ready.then(() => { document.documentElement.dataset.ready = 'yes'; at('state').textContent = 'Ready' }, e => { at('state').textContent = e.message; at('state').className = 'error' })

// ---- what tools/run says: one fact in a line, "result: 5". A line without such a word goes on with the one before.

const facts = (said) => {
  const r = []
  for (const line of said.replace(/\n$/, '').split('\n')) { const [, name, text] = /^(prints|calls|result|cost|error|wrong|waits|wants|has): (.*)$/s.exec(line) ?? []; if (name) r.push({ name, text }); else if (r.length) r.at(-1).text += '\n' + line; else r.push({ name: 'error', text: line }) }
  return r
}
const mostLines = 300
function show(list, all) {
  // The last lines say how it ended.
  const ends = all.slice(mostLines).filter(f => f.name !== 'prints' && f.name !== 'calls'), hidden = Math.max(0, all.length - mostLines - ends.length)
  const shown = hidden ? [...all.slice(0, mostLines), { name: '', text: `${hidden.toLocaleString('en')} more lines` }, ...ends] : all
  list.replaceChildren(...shown.map(({ name, text }) => make('li', { className: name }, make('span', { textContent: name }), make('div', { textContent: text }))))
  list.dataset.ended = all.some(f => f.name === 'error' || f.name === 'wrong') ? 'error' : 'yes'
}

// One at a time, for the engine has one thread. The button that began it stops it, and another one takes its place.
let stop = null, busy = null
async function run(button, steps, list, job) {
  if (stop && busy === button) return stop()
  while (stop) { stop(); await new Promise(r => setTimeout(r)) }
  busy = button
  const label = button.textContent, millions = at(steps)
  if (!millions.reportValidity()) return null
  delete list.dataset.ended
  // An engine that starts takes a second, and a short run no time at all: the word would only blink.
  const late = setTimeout(() => { button.textContent = 'Stop'; list.replaceChildren(make('li', { className: 'waits' }, make('span'), make('div', { textContent: document.documentElement.dataset.ready ? 'It runs' : 'The engine loads' }))) }, 150)
  let stopped = false
  stop = () => { stopped = true; engine.again() }
  const { said, error } = await engine.ask({ ...job, words: [...job.words, '-steps', millions.value, '-memory', '64'] }).catch(e => ({ error: e.message }))
  clearTimeout(late); stop = null; button.textContent = label
  const all = stopped ? [{ name: 'error', text: 'You stopped it.' }] : error !== undefined ? [{ name: 'error', text: error }] : facts(said)
  show(list, all)
  return all
}

// ---- a script

let language = 'js', example = null
const script = editor(at('script'), 'Script', () => { script.mark([]); if (example && script.text !== example.text) choose(null) }, null, written('js'))
function speak(next) { language = next; at('language').value = next; script.language = written(next) }
function choose(next) { example = next; for (const b of at('examples').children) b.ariaPressed = String(b.example === next) }
function open(next, text) { choose(null); speak(next); script.text = text; at('said').replaceChildren(); delete at('said').dataset.ended }
const begin = (e) => { open(e.language, e.text); choose(e) }
at('examples').append(...kit.examples.map(e => Object.assign(make('button', { type: 'button', textContent: e.title, onclick() { history.replaceState(null, '', location.pathname + location.search); at('shared').textContent = ''; begin(e) } }), { example: e })))
at('language').onchange = () => speak(at('language').value)
at('steps').value = at('plugin-steps').value = kit.steps

async function runScript() {
  const name = 'script.' + language, all = await run(at('run'), 'steps', at('said'), { name, file: script.text, words: [], engine: `engines/${language === 'js' ? 'quickjs' : 'lua'}.wasm` })
  const wrong = all?.find(f => f.name === 'error'), [, line, column] = wrong?.text.match(/script\.(?:js|lua):(\d+)(?::(\d+))?/) ?? []
  script.mark([])
  if (line) {
    const place = { line: +line, column: +(column ?? script.first(+line)), level: 'error', text: wrong.text.split('\n')[0].replace(/^script: /, '') }
    script.mark([place]); script.show(place)
  }
  // On a phone the result stands below the screen.
  if (all) at('said').scrollIntoView({ block: 'nearest' })
}
at('run').onclick = runScript
at('write').addEventListener('keydown', e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); e.stopPropagation(); if (!stop) runScript() } }, true)

at('share').onclick = async () => {
  history.replaceState(null, '', await toAddress(language, script.text))
  at('shared').textContent = await navigator.clipboard.writeText(location.href).then(() => 'The address is copied. The script is in it.', () => 'The script is in the address above: copy it.')
}
async function fromHere() {
  try {
    const shared = await fromAddress(location.hash)
    if (!shared) return false
    open(shared.language, shared.text); at('shared').textContent = 'Somebody shared this script. Read it, then press Run.'; tab('write')
    return true
  } catch { at('shared').textContent = 'The script in this address is broken: a part of it may be missing.'; return false }
}
addEventListener('hashchange', fromHere)

// ---- a plugin

let plugin = null
const functions = () => plugin.has.flatMap(text => { const [, name, types] = /^(.*)\(([^()]*)\)(?: -> .*)?$/s.exec(text) ?? []; return name === undefined ? [] : [{ name, text, types: types ? types.split(', ') : [] }] })
async function take(name, bytes) {
  plugin = null; at('inside').hidden = true
  const all = await run(at('call'), 'plugin-steps', at('answered'), { name: 'plugin.wasm', file: bytes, words: [] })
  if (!all) return
  const named = (word) => all.filter(f => f.name === word).map(f => f.text), list = (texts) => texts.length ? texts.map(textContent => make('li', { textContent })) : [make('li', { textContent: 'nothing' })]
  at('file').textContent = `${name}, ${bytes.length.toLocaleString('en')} bytes`
  if (at('answered').dataset.ended === 'error') return
  at('answered').replaceChildren(); delete at('answered').dataset.ended
  plugin = { bytes, has: named('has') }
  at('wants').replaceChildren(...list(named('wants'))); at('has').replaceChildren(...list(plugin.has))
  at('function').replaceChildren(...functions().map(f => make('option', { value: f.name, textContent: f.name })))
  at('inside').hidden = false; at('call').disabled = !functions().length; ask()
}
function ask() { at('arguments').replaceChildren(...(functions()[at('function').selectedIndex]?.types ?? []).map((type, i) => make('label', {}, `Argument ${i + 1}, ${type} `, make('input', { value: '1', size: 8, inputMode: 'decimal', autocomplete: 'off' })))) }
at('function').onchange = ask
at('call-it').onsubmit = (e) => { e.preventDefault(); if (stop) stop(); else run(at('call'), 'plugin-steps', at('answered'), { name: 'plugin.wasm', file: plugin.bytes, words: [at('function').value, ...[...at('arguments').querySelectorAll('input')].map(i => i.value.trim())] }).then(all => all && at('answered').scrollIntoView({ block: 'nearest' })) }
const read = async (file) => {
  const [, language] = /\.(js|lua)$/.exec(file?.name) ?? []
  tab(language ? 'write' : 'plugin')
  if (language) open(language, await file.text()); else if (file) await take(file.name, new Uint8Array(await file.arrayBuffer()))
}
at('choose').onchange = async () => { await read(at('choose').files[0]); at('choose').value = '' }
at('small').onclick = async () => take('loot.wasm', new Uint8Array(await (await fetch('loot.wasm')).arrayBuffer()))
// Anywhere on the page: a file beside the field would take the browser away from here.
addEventListener('dragover', e => { e.preventDefault(); at('drop').classList.add('over') })
addEventListener('dragleave', e => { if (!e.relatedTarget) at('drop').classList.remove('over') })
addEventListener('drop', e => { at('drop').classList.remove('over'); if (e.dataTransfer.files.length) { e.preventDefault(); e.stopPropagation(); read(e.dataTransfer.files[0]) } }, true)

// ---- the game, a page of its own in a frame. It hears { pocketwasm: 'script', language, text } and says nothing back.

let play = null
const send = (language, text) => at('frame').contentWindow.postMessage({ pocketwasm: 'script', language, text }, location.origin)
function openGame() {
  if (play) return
  play = editor(at('play'), 'Script of the game', () => { }, null, written('js')); play.text = kit.game.script
  at('frame').src = 'game/index.html'
}
at('send').onclick = () => send('js', play.text)

// ---- tabs

const tabs = [...document.querySelectorAll('[role=tab]')].filter(b => kit.game || b.id !== 'to-game')
if (!kit.game) at('to-game').remove()
function tab(name) {
  for (const b of tabs) { const here = b.id === 'to-' + name; b.ariaSelected = String(here); b.tabIndex = here ? 0 : -1; at(b.id.slice(3)).hidden = !here }
  if (name === 'game') openGame()
}
for (const [i, b] of tabs.entries()) { b.onclick = () => tab(b.id.slice(3)); b.onkeydown = (e) => { const to = { ArrowRight: 1, ArrowLeft: -1 }[e.key]; if (to) { const next = tabs[(i + to + tabs.length) % tabs.length]; next.focus(); next.click() } } }

at('offered').textContent = kit.offered
// Behind a broken address too, with what is wrong beside it.
if (!await fromHere()) begin(kit.examples[0])
