// The page on which somebody changes the events of a small game: a form, what goes to the players, and the game itself, the sample Event demo built by Unity. The commands are those of EventDemo.cs, class Command.
import { fills, home, isApp } from './full.js'
import { garden } from './garden.js'
import { below, compose, restOf, shown, size, told } from './wire.js'

const at = id => document.getElementById(id), make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
// What build.mjs put into the page: { script, values, pictures, colours, build }, all from the sample as it is in the repository now, and the names of the files that Unity made.
const kit = JSON.parse(at('kit').textContent), values = structuredClone(kit.values)
const NAMES = { coin: 'Coins', seed: 'Seeds', sprout: 'Sprouts', tulip: 'Tulips', sunflower: 'Sunflowers', grapes: 'Grapes', pumpkin: 'Pumpkins', tree: 'Apple trees' }, KINDS = Object.keys(NAMES)
const SLICES = ['#e5484d', '#f7853b', '#e3ad0c', '#3fae5a', '#3b82f6', '#8b5cf6'] // of the wheel in the game
const number = n => n.toLocaleString('en')
// The script below the lines that the form writes, and all of it.
const own = below(kit.script)
let player = 'new', tab = 'offer', rest = own, script = compose(values, rest)

// ---- the game

const progress = document.querySelector('progress')
const { ready: isReady, ask, timed } = garden(kit, at('unity-canvas'), '../game/', (kind, text) => {
  if (kind === 'open') choose(text)
  else if (kind === 'print') report(text)
  else say(text, kind === 'error')
}, part => { progress.value = part })
isReady.then(() => document.querySelector('.loads').remove(), why => { progress.remove(); at('loads').textContent = 'The game did not load.'; say(String(why), true) })

function say(text, isError) {
  at('message').textContent = text; at('message').className = isError ? 'error' : ''
}

const screen_ = fills(document.querySelector('.screen'), document.querySelector('.below'), at('message'))
home(document.querySelector('.tool'))
if (isApp) screen_.whole()

// ---- what goes to the players

let before = kit.values, busy = false, wanted = tab, drawn = {}, drawnFor
const open = new Set()

/** The text that goes, letter for letter. A part that the open tab does not have is folded. */
function show() {
  const all = shown(script, values, kit.values, tab, player), old = drawn, isSame = drawnFor === tab + player && Object.keys(old).join() === all.map(one => one.name).join()
  drawn = Object.fromEntries(all.map(({ name, html }) => [name, html])); drawnFor = tab + player
  // Only what changed is drawn again, and a value that is new jumps.
  if (isSame) for (const { name, html } of all.filter(one => one.html !== old[one.name])) {
    const part = at('sent').querySelector(`[data-part=${name}]`), marks = () => [...part.querySelectorAll('mark')], was = new Set(marks().map(m => m.textContent))
    part.innerHTML = html; for (const m of marks()) if (!was.has(m.textContent)) m.classList.add('new')
  } else at('sent').replaceChildren(...all.flatMap(({ name, html, says }) => {
    const part = make('span', { className: says ? 'folded' : '', innerHTML: html }); part.dataset.part = name
    if (!says) return [part]
    const fold = make('button', { type: 'button', className: 'fold', textContent: says, onclick() { open[open.has(name) ? 'delete' : 'add'](name); mark() } }), mark = () => { part.classList.toggle('open', open.has(name)); fold.setAttribute('aria-expanded', open.has(name)) }
    mark(); return [fold, part]
  }))
  const data = JSON.stringify(values), text = script; at('values').textContent = data; at('values-size').textContent = number(size(data)); at('bytes').textContent = number(size(text))
  zipped(text).then(n => { if (text === script) at('what').textContent = `${number(n)} of them zipped,` })
}

async function zipped(text) { return (await new Response(new Blob([text]).stream().pipeThrough(new CompressionStream('gzip'))).arrayBuffer()).byteLength }
const took = answer => at('took').replaceChildren('on the screen after ', make('b', { textContent: `${answer.took} ms` }))

/** Sends the script with what the form says now, and the game shows the window that belongs to this part of the form. While the game works the last one counts. */
async function send(name = tab) {
  wanted = name; script = compose(values, rest); show()
  if (editor) editor.text = script
  if (busy) return
  busy = true
  for (let sent; sent !== script;) {
    sent = script; const its = structuredClone(values), answer = await timed({ do: 'script', name: wanted, code: sent })
    took(answer)
    if (!answer.ok) { wrong(answer.text); continue }
    const what = told(its, before); before = its; say('')
    if (what) at('told').textContent = `${what} ${number(size(sent))} bytes went to the phone. The app is the same as before.`
  }
  busy = false
}

const spins = {}
/** A line of the script, as a game would send it to a server of numbers. */
function report(text) {
  const [, spin, prize] = /^(Seed \d+, spin \d+): (.*)/.exec(text) ?? []
  if (spin) { if (spins[spin] === prize) text += ', as before'; spins[spin] = prize }
  at('said').prepend(make('li', { textContent: text }))
  while (at('said').children.length > 5) at('said').lastChild.remove()
  if (/^Bought|ran out/.test(text)) at('over').hidden = false
}

// ---- the form

const picture = name => {
  const rows = kit.pictures[name], c = make('canvas', { width: 12, height: 12, className: 'plant' }), g = c.getContext('2d')
  rows.forEach((row, y) => [...row].forEach((letter, x) => { if (letter !== '.') { g.fillStyle = kit.colours[letter]; g.fillRect(x, y, 1, 1) } }))
  return c
}
const kinds = (now, label) => { const s = make('select', { className: 'box', ariaLabel: label }, ...KINDS.map(k => make('option', { value: k, textContent: NAMES[k] }))); s.value = now; return s }
const count = (now, max, label) => make('input', { type: 'number', className: 'box', min: 1, max, step: 1, required: true, value: now, ariaLabel: label })
const checked = (name, value) => { for (const one of document.getElementsByName(name)) one.checked = one.value === String(value) }

/** The line of the slider is green up to its handle. */
function line() { const { min, max, value } = at('pull'); at('pull').style.setProperty('--fill', `${(value - min) / (max - min) * 100}%`) }
/** Writes the values into the form. What somebody writes into it goes to values by itself. */
function fill() {
  const { title, picture: which, count: many, price, seconds } = values.offers[player]
  at('title').value = title; at('price').value = price; checked('picture', which); at('many-of-it').value = many; checked('seconds', seconds)
  // To a price of twice what it is now, so that a finger can pull both ways.
  at('pull').max = Math.max(100, price * 2); at('pull').step = price >= 1000 ? 50 : 1; at('pull').value = price; line()
  checked('missed', values.missed); at('spin').value = values.wheel.price; at('seed').value = values.wheel.seed
}

for (const kind of KINDS) at('picture').append(make('label', { title: NAMES[kind] }, make('input', { type: 'radio', name: 'picture', value: kind, ariaLabel: NAMES[kind] }), picture(kind)))
at('offer').addEventListener('input', e => {
  const it = values.offers[player], { id, name, value } = e.target
  if (!e.target.validity.valid) return
  if (id === 'pull') at('price').value = it.price = Number(value)
  if (id === 'price') { it.price = Number(value); if (it.price > at('pull').max) at('pull').max = it.price * 2; at('pull').value = it.price }
  line()
  if (id === 'title') it.title = value
  if (id === 'many-of-it') it.count = Number(value)
  if (name === 'picture') it.picture = value
  if (name === 'seconds') it.seconds = Number(value)
  at('over').hidden = true
  send()
})

/** What a thousand spins gave is not true any more. */
function forget() {
  const all = values.wheel.prizes.reduce((sum, [, , chance]) => sum + chance, 0)
  for (const one of document.querySelectorAll('.came')) one.textContent = ''
  at('proof').textContent = `The chances add up to ${number(all)}${all === 100 ? '' : ', and the wheel shows each in percent'}. The same seed gives the same spins, so a server can check what a player won.`
}

function rows(list, name) {               // a picture, how many, and for the wheel a chance: rewards and prizes are such lists
  return list.map((one, i) => {
    const label = name(i), plant = make('span', {}, picture(one[0])), chance = one.length > 2 && count(one[2], 1000, `${label}, chance`)
    const came = chance && make('output', { className: 'came' })
    const row = make('div', { className: 'row' }, one.length > 2 ? make('span', { className: 'colour', style: `background:${SLICES[i]}` }) : make('span', { textContent: label }), plant, kinds(one[0], `${label}, what`), count(one[1], 10000, `${label}, how many`), ...chance ? [chance, came] : [])
    if (chance) chance.min = 0
    row.addEventListener('input', () => {
      const [what, ...numbers] = row.querySelectorAll('select, input')
      if (numbers.some(n => !n.validity.valid)) return
      one.splice(0, 3, what.value, ...numbers.map(n => Number(n.value))); plant.replaceChildren(picture(what.value)); if (chance) forget(); send()
    })
    return row
  })
}
at('rewards').append(...rows(values.days, i => `Day ${i + 1}`))
at('prizes').append(make('div', { className: 'row head' }, ...['', '', 'Prize', 'Count', 'Chance', 'Came'].map(textContent => make('span', { textContent }))), ...rows(values.wheel.prizes, i => `Prize ${i + 1}`))
at('missed').addEventListener('input', e => { values.missed = e.target.value; send() })
for (const [id, key] of [['spin', 'price'], ['seed', 'seed']]) at(id).addEventListener('input', () => { if (at(id).validity.valid) { values.wheel[key] = Number(at(id).value); forget(); send() } })

at('players').addEventListener('input', async e => {
  player = e.target.value; at('over').hidden = true
  fill(); show(); report(player === 'new' ? 'The new player is there' : 'The big spender is there')
  const answer = await timed({ do: 'player', code: player, name: tab })
  at('took').replaceChildren('the same script, another player'); at('told').textContent = 'Nothing new went to the phone. The script in the game chose another offer for this player.'; if (!answer.ok) wrong(answer.text)
})

/** A part of the form. The game shows its window, or has done so already. */
function choose(name) {
  tab = name
  for (const one of ['offer', 'days', 'wheel']) { const t = at('to-' + one), isIt = one === name; t.setAttribute('aria-selected', isIt); t.tabIndex = isIt ? 0 : -1; at(one).hidden = !isIt }
  show()
}
for (const [i, t] of [...document.querySelectorAll('[role=tab]')].entries()) {
  t.onclick = () => { choose(t.id.slice(3)); ask({ do: 'open', name: tab }) }
  t.onkeydown = e => { const way = { ArrowRight: 1, ArrowLeft: 2 }[e.key], other = way && document.querySelectorAll('[role=tab]')[(i + way) % 3]; if (other) { other.focus(); other.click() } }
}

at('back-again').onclick = () => { at('over').hidden = true; ask({ do: 'player', code: player, name: 'offer' }) }
for (const b of document.querySelectorAll('[data-days]')) b.onclick = () => { report(b.textContent + (b.dataset.days === '2' ? ', and nobody came between' : '')); ask({ do: 'later', x: b.dataset.days * 86400, name: 'days' }) }
at('begin').onclick = () => {             // as if nobody had played or changed anything, but the script stays
  say(''); at('said').replaceChildren(); at('over').hidden = true; player = 'new'; checked('player', 'new'); fill(); show(); ask({ do: 'again', name: tab === 'offer' ? '' : tab })
}

at('same').onclick = async () => { await ask({ do: 'call', name: 'again' }); at('proof').textContent = `Spin in the game: seed ${values.wheel.seed} begins with its first spin again.` }
at('many').onclick = async () => {
  const { ok, text, took } = await timed({ do: 'call', name: 'many', x: 1000 }), came = text.split(',').map(Number)
  if (!ok) return wrong(text)
  document.querySelectorAll('.came').forEach((one, i) => { one.textContent = `${came[i] / 10}%` })
  at('proof').textContent = `1,000 spins in ${took} ms, in the script of the game. The same seed gives the same numbers each time.`
}

// ---- the script. The editor of this page comes when somebody opens this part

const writes = { offer: 'function fillOffer() {', days: 'function fillDays() {', wheel: 'function fillWheel() {' }, loop = '  while (true) {}  // without an end'
let editor, timer
const read = () => editor.text

/** An error of the script, and what the game does now. The place in front of it is marked. */
function wrong(text, now = '') {
  const [, line, column] = /events\.js:(\d+)(?::(\d+))?/.exec(text) ?? []
  text = (line ? '' : text[0].toUpperCase()) + text.slice(line ? 0 : 1) + (/[.?]$/.test(text) ? '' : '.') + now
  say(text, true); at('wrong').textContent = text; at('wrong').className = 'error'
  editor?.mark(line ? [{ line: Number(line), column: Number(column) || editor.first(Number(line)), level: 'error', text }] : [])
}

async function change() {
  clearTimeout(timer); script = read(); rest = restOf(script) ?? rest; show()
  const code = script, answer = await timed({ do: 'script', name: tab, code })
  if (code !== script) return
  if (!answer.ok) return wrong(answer.text, ' The game goes on with the script from before.')
  editor?.mark([]); say('The game has your script.'); at('wrong').textContent = 'The game has it. A mistake or an endless loop does not stop the game: it goes on with the script from before.'; at('wrong').className = 'quiet'
  took(answer)
}

at('made').addEventListener('toggle', async () => {
  if (!at('made').open || editor) return
  const beside = file => new URL(file, import.meta.url).href, { writer } = await import('./writer.js').catch(() => ({}))
  if (editor) return
  if (!writer) { at('wrong').textContent = 'The editor did not load. Load the page again.'; at('wrong').className = 'error'; return }
  editor = writer(at('script'), { label: 'The script of the events', types: { ts: [beside('windows.d.ts'), beside('garden.d.ts')], lua: [] }, changed: () => { clearTimeout(timer); if (editor.text !== script) timer = setTimeout(change, 350) } })
  editor.open(script, 'js'); at('foot').append(editor.choice)
}, { passive: true })
at('loop').onclick = () => {
  const text = read(), place = text.indexOf(writes[tab]), behind = place < 0 ? 0 : text.indexOf('\n', place) + 1
  if (!text.includes(loop)) editor.text = text.slice(0, behind) + loop + '\n' + text.slice(behind)
  editor.at = { line: read().slice(0, read().indexOf(loop)).split('\n').length, column: 1, length: loop.length }
  editor.show(editor.at)
  change()
}
at('undo').onclick = () => { rest = own; editor.text = compose(values, rest); change() }

// ---- the keyboard of a phone, which lies over the page. The game stays beside the field that somebody writes in

const isPhone = matchMedia('(max-width: 40rem)'), view = window.visualViewport, root = document.documentElement
let full = view?.height, settled, isOver = false, down = 0

/** Keeps the game at the upper edge of what is seen. Safari moves the page under the keyboard without telling "sticky" all of it, and it counts its own scroll in offsetTop too, so this measures. */
function stay() {
  const was = down; down = isOver ? Math.max(0, Math.round(view.pageTop - scrollY - at('play').getBoundingClientRect().top + was)) : 0
  if (down !== was) root.style.setProperty('--down', `${down}px`)
}

function keyboard() {
  full = Math.max(full, view.height); isOver = isPhone.matches && view.scale < 1.01 && full - view.height > 120
  stay()
  // The script wants all of the room.
  const writes = isOver && at('script').contains(document.activeElement)
  root.classList.toggle('writes', writes); clearTimeout(settled)
  if (!isOver || writes) return
  // In the event itself Safari still scrolls by itself.
  settled = setTimeout(() => {
    const field = document.activeElement.getBoundingClientRect(), above = view.pageTop - scrollY, below = above + view.height
    if (field.top < above || field.bottom > below) scrollBy(0, field.top - above - Math.max(8, (below - above - field.height) / 2))
    stay()
  }, 120)
}
view?.addEventListener('resize', keyboard); view?.addEventListener('scroll', stay); addEventListener('scroll', stay, { passive: true })
isPhone.addEventListener('change', () => { full = view?.height })

fill(); forget(); show()
// The build has a script of its own, without what the form says.
isReady.then(() => send(''), () => { })
