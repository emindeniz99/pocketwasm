// A field for a script in each of some languages, and what the engine says, for any page: elements with data-try. The engine is the one of the page play/. It loads when somebody presses Run, and what Lua or TypeScript need besides only when somebody runs such a one.
import { worker } from '../../../tools/scripts/panel/page/worker.js'
import { toAddress } from '../../../tools/page/page/address.js'
import { facts } from '../../../tools/page/page/said.js'
import { ask, compare, question, words } from '../../../tools/page/page/server.js'

const at = name => document.querySelector(`[data-try="${name}"]`), box = at('box'), { play, server } = box.dataset, scripts = [...document.querySelectorAll('[data-try=script]')], run = at('run'), too = at('too'), state = at('state')
let engine, busy = false
/** The field that one sees, and the name of its text. */
const script = () => { const { value } = document.querySelector('[data-try=language]:checked'); return scripts.find(e => e.dataset.language === value) }, named = () => 'script.' + script().dataset.language
const make = (tag, props, ...inside) => { const e = Object.assign(document.createElement(tag), props); e.append(...inside); return e }

/** What was printed and the result, and what it cost in the last line. */
function show(list, all, wrong = []) {
  const shown = all.length > 40 ? [...all.slice(0, 30), { name: '', text: `${(all.length - 32).toLocaleString('en')} more lines` }, ...all.slice(-2)] : all
  list.replaceChildren(...shown.map(({ name, text }, i) => make('li', { className: (name || 'more') + (wrong[i] ? ' other' : '') }, text)))
  list.dataset.language = script().dataset.language; list.removeAttribute('data-other'); list.dataset.ended = all.some(f => f.name === 'error') ? 'error' : 'yes'
}
async function here(more = [], limits = {}) {
  engine ??= worker(box.dataset.engine)
  const { said, error } = await engine.ask({ name: named(), file: script().value, words: [...more, '-steps', String(limits.steps ?? 20), '-memory', String(limits.megabytes ?? 64)], engine: named() === 'script.lua' ? 'lua' : 'quickjs' })
  return error === undefined ? facts(said) : [{ name: 'error', text: error }]
}
/** One thing after the other, with a word on what is going on. */
const job = (button, what) => button.addEventListener('click', async () => {
  if (busy) return
  busy = true; button.setAttribute('aria-disabled', 'true'); state.className = ''; state.textContent = engine ? 'It runs' : `The engine loads, ${box.dataset.size}`
  try { await what(); if (/^(It runs|The engine loads)/.test(state.textContent)) state.textContent = '' } catch (e) { state.textContent = e.message; state.className = 'error' }
  busy = false; button.removeAttribute('aria-disabled')
})
job(run, async () => { at('there')?.replaceChildren(); show(at('here'), await here()) })
if (too) job(too, async () => {
  // The server first: it may allow less than this page, and the run here gets the same.
  engine ??= worker(box.dataset.engine)
  const { script: text_, error } = await engine.ask({ name: named(), file: script().value, strip: true })
  if (error !== undefined) throw new Error(error)
  const { answer } = await ask(server, question({ language: named() === 'script.lua' ? 'lua' : 'js', text: text_ }, 2e7)), { mine, its, wrong, same, text } = compare(await here(words(answer), { steps: answer.limit / 1e6, megabytes: answer.megabytes }), answer)
  show(at('here'), mine, wrong); show(at('there'), its, wrong); state.textContent = text + '.'; state.className = same ? 'same' : 'error'
})
for (const e of [run, too]) if (e) e.hidden = false
// The large editor gets what stands here.
const larger = at('larger'), follow = async () => { larger.href = play + await toAddress(script().dataset.language, script().value) }
for (const e of scripts) {
  e.readOnly = false; e.addEventListener('input', follow)
  e.addEventListener('keydown', e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); run.click() } })
}
for (const e of document.querySelectorAll('[data-try=language]')) e.addEventListener('change', () => { for (const list of [at('here'), at('there')]) list?.toggleAttribute('data-other', list.dataset.language !== script().dataset.language && 'ended' in list.dataset); follow() })
document.querySelector('[data-try=language]').checked = true; follow()
