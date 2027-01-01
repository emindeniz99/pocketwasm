// "Run it on a server too": the script of the page in the Worker of samples/server/worker, and again here with the same limits, clock and seed. Both results stand beside each other. Only in a page that build.mjs made with --server; without it nothing of this file is in the page.

const cut = (text, most) => text.length <= most ? text : text.slice(0, /[\ud800-\udbff]/.test(text[most - 1]) ? most - 1 : most) + '\u2026'

/** What the Worker gave, as the lines that tools/run writes: { name, text } each. */
export function theirs({ prints = [], dropped, error, text, steps, kilobytes }) {
  const end = error === undefined ? [{ name: 'result', text }, { name: 'cost', text: `${steps} steps, ${kilobytes} KB of memory` }] : [{ name: 'error', text: error }]
  return [...prints.map(text => ({ name: 'prints', text })), ...dropped ? [{ name: '', text: `${dropped} more lines` }] : [], ...end]
}

/** The lines of this page, with what the Worker leaves out of a long answer left out too: Engine.cs of tools/server has the numbers. */
export function ours(facts, { prints = [], dropped }) {
  const printed = facts.filter(f => f.name === 'prints'), end = facts.filter(f => f.name !== 'prints').map(({ name, text }) => ({ name, text: cut(text, name === 'error' ? 4000 : 65536) }))
  return dropped ? [...printed.slice(0, prints.length), { name: '', text: `${printed.length - prints.length} more lines` }, ...end] : [...printed, ...end]
}

/** Asks the Worker at address. An exception says in plain words why there is no answer. */
export async function ask(address, question) {
  const from = performance.now()
  let r
  try { r = await fetch(address, { method: 'POST', body: JSON.stringify(question), signal: AbortSignal.timeout(30000) }) } catch { throw new Error('The server gave no answer. It may have reached its limit for today.') }
  const answer = await r.json().catch(() => ({ wrong: `it answered ${r.status}` }))
  if (answer.wrong) throw new Error('The server says: ' + answer.wrong)
  return { answer, time: performance.now() - from }
}
/** What the Worker is asked for a script, and then the run here with what it allowed. Both get the same clock and seed. */
export const question = ({ language, text }, steps) => ({ language, script: text, name: 'script.' + language, clock: Date.now(), seed: Math.random() * 2 ** 31 | 0, steps, megabytes: 64 })
export const words = (answer) => ['-clock', String(answer.clock), '-seed', String(answer.seed)]

/** Both results beside each other: the lines of each, which of them differ, and what to say of it. */
export function compare(facts, answer) {
  const mine = ours(facts, answer), its = theirs(answer), other = (a, b) => a?.name !== b?.name || a?.text !== b?.text, wrong = Array.from({ length: Math.max(mine.length, its.length) }, (_, i) => other(mine[i], its[i])), same = !wrong.includes(true)
  // Behind an error the page does not say how many steps it took, so nobody compared them.
  return { mine, its, wrong, same, text: !same ? 'Not equal: the marked lines differ' : answer.error === undefined ? `Equal, to the last letter and after the same ${answer.steps.toLocaleString('en')} steps` : 'Equal, to the last letter' }
}

const style = `
  .beside { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--gap); margin-top: 12px; } .beside > section { padding-top: 8px; border-top: 2px solid var(--look-ink); }
  .beside h3 { font: 500 .85rem/1.4 var(--look-words); color: var(--look-text); } .beside .said { min-height: 0; margin-top: 4px; }
  .beside .other { background: color-mix(in srgb, var(--look-bad) 13%, transparent); } #both { margin-top: var(--gap); } #both .head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 16px; } #equal { font-weight: 600; } #equal.yes { color: var(--look-good); }
  @media (max-width: 40rem) { .beside { grid-template-columns: minmax(0, 1fr); } }`

/** Puts the button and the place for both results into the page. page: what page.js has: at, make, show, run, ready, script(), which gives { language, text } as the engine takes them or throws what is wrong. address: that of the Worker. */
export function alsoOnServer({ at, make, show, run, ready, script }, address) {
  const list = (id) => make('ul', { id, className: 'said' }), side = (name, id) => { const time = make('span'); return { time, list: list(id), whole: make('section', {}, make('h3', {}, name + ' ', time)) } }
  const here = side('In your browser', 'here'), there = side('On a server of Cloudflare', 'there'), equal = make('span', { id: 'equal', role: 'status' }), less = make('span', { id: 'less', className: 'quiet' })
  // The limit that the server took, for the run here: page.js reads it from a field.
  const steps = make('input', { id: 'server-steps', hidden: true }), button = make('button', { id: 'too', type: 'button', className: 'btn line slim', textContent: 'Run it on a server too' })
  const both = make('div', { id: 'both', className: 'answer', hidden: true }, make('div', { className: 'head' }, make('h2', { textContent: 'The same script in two places' }), equal, less), make('div', { className: 'beside' }, here.whole, there.whole))
  here.whole.append(here.list); there.whole.append(there.list)
  document.head.append(make('style', { textContent: style }))
  at('share').before(button, steps); document.querySelector('#write > .columns').after(both)

  const say = (text, good) => { equal.textContent = text; equal.className = good ? 'yes' : 'error' }, ms = (time) => `${Math.max(1, Math.round(time))} ms`

  button.onclick = async () => {
    both.hidden = false; delete both.dataset.ended; equal.className = less.textContent = ''; equal.textContent = 'The server runs it'
    for (const one of [here, there]) { one.list.replaceChildren(); one.time.textContent = '' }
    button.disabled = true
    try {
      const { language, text } = await script()
      // The server first: it may allow less than the visitor asks for, and the run here gets the same.
      const asked = at('steps').value * 1e6 || 2e7, { answer, time } = await ask(address, question({ language, text }, asked))
      await ready()
      button.disabled = false; equal.textContent = 'Now your browser'; steps.value = answer.limit / 1e6
      const from = performance.now(), facts = await run(button, 'server-steps', here.list, { name: 'script.' + language, file: text, words: words(answer), megabytes: String(answer.megabytes), engine: `engines/${language === 'js' ? 'quickjs' : 'lua'}.wasm` })
      if (!facts) return
      const { mine, its, wrong, same, text: says } = compare(facts, answer)
      here.time.textContent = ms(performance.now() - from); there.time.textContent = ms(time) + ', with the way there and back'
      show(here.list, mine); show(there.list, its)
      for (const one of [here, there]) [...one.list.children].forEach((li, i) => li.classList.toggle('other', !!wrong[i]))
      say(says, same)
      less.textContent = answer.limit < asked ? `This server allows ${answer.limit.toLocaleString('en')} steps, so your browser got no more.` : ''
    } catch (e) { say(e.message, false) }
    finally { button.disabled = false; both.dataset.ended = 'yes'; both.scrollIntoView({ block: 'nearest' }) }
  }
}
