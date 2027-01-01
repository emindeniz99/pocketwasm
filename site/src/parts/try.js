// A field for a script, and what the engine says, for any page: elements with data-try. The engine is the one of the page play/, and loads when somebody presses Run.
import { worker } from '../../../tools/scripts/panel/page/worker.js'
import { toAddress } from '../../../tools/page/page/address.js'
import { facts } from '../../../tools/page/page/said.js'
import { ask, compare, question, words } from '../../../tools/page/page/server.js'

const at = name => document.querySelector(`[data-try="${name}"]`), box = at('box'), { files, play, server } = box.dataset, script = at('script'), run = at('run'), too = at('too'), state = at('state')
let engine, busy = false
const make = (tag, props, ...inside) => { const e = Object.assign(document.createElement(tag), props); e.append(...inside); return e }

/** What was printed and the result, and what it cost in the last line. */
function show(list, all, wrong = []) {
  const shown = all.length > 40 ? [...all.slice(0, 30), { name: '', text: `${(all.length - 32).toLocaleString('en')} more lines` }, ...all.slice(-2)] : all
  list.replaceChildren(...shown.map(({ name, text }, i) => make('li', { className: (name || 'more') + (wrong[i] ? ' other' : '') }, text)))
  list.dataset.ended = all.some(f => f.name === 'error') ? 'error' : 'yes'
}
async function here(more = [], limits = {}) {
  engine ??= worker(files + 'engine.js')
  const { said, error } = await engine.ask({ name: 'script.js', file: script.value, words: [...more, '-steps', String(limits.steps ?? 20), '-memory', String(limits.megabytes ?? 64)], engine: 'engines/quickjs.wasm' })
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
  const { answer } = await ask(server, question({ language: 'js', text: script.value }, 2e7)), { mine, its, wrong, same, text } = compare(await here(words(answer), { steps: answer.limit / 1e6, megabytes: answer.megabytes }), answer)
  show(at('here'), mine, wrong); show(at('there'), its, wrong); state.textContent = text + '.'; state.className = same ? 'same' : 'error'
})
for (const e of [run, too]) if (e) e.hidden = false
script.readOnly = false
script.addEventListener('keydown', e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); run.click() } })
// The large editor gets what stands here.
const larger = at('larger'), follow = async () => { larger.href = play + await toAddress('js', script.value) }
if (larger) { script.addEventListener('input', follow); follow() }
