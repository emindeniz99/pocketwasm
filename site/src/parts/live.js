// The running game of the event demo beside a form, for any page: the page has elements with data-live, and this finds them. stage holds a picture, play begins the game, price and title are fields, sent is the text that the server sends, bytes, took and told say what just happened.
// The game stands in a frame, for Unity takes the keys of the whole page that it is in. Its address has /events/ in it, and by that the build knows which of its two demos to show.
import { lines, size, told } from '../../../tools/page/page/wire.js'

const all = name => document.querySelectorAll(`[data-live="${name}"]`), one = name => all(name)[0], stage = one('stage'), number = n => n.toLocaleString('en')
const values = JSON.parse(one('values').textContent)
let before = structuredClone(values), game, began = false, turn = 0
const say = (name, text) => { for (const e of all(name)) e.textContent = text }

function show() {
  const [first, mine] = lines(values, before, 'new')
  mine.append(' …'); one('sent')?.replaceChildren(first, mine)
  say('bytes', number(size(JSON.stringify(values))))
}

async function send() {
  show(); const mine = ++turn, sent = structuredClone(values), what = told(sent, before), code = JSON.stringify(sent)
  if (!game) return begin()
  const answer = await game.timed({ do: 'values', name: 'offer', code })
  if (mine !== turn) return
  before = sent
  if (!answer.ok) return say('state', answer.text)
  say('took', `, on the screen after ${answer.took} ms`); if (what) say('told', `${what} ${number(size(code))} bytes went to the phone. The app is the same as before.`)
}

/** Brings the game into the place of the picture. Until it is there the picture stays, and so it does when the game cannot run here. */
async function begin() {
  if (began || !stage.dataset.game) return
  began = true; stage.dataset.state = 'loads'; say('state', 'The game loads')
  const frame = Object.assign(document.createElement('iframe'), { src: stage.dataset.game, title: 'The game' })
  try {
    await new Promise((yes, no) => { frame.onload = yes; frame.onerror = no; stage.append(frame) })
    const inside = frame.contentWindow
    if (!inside.game) throw new Error('no game')
    inside.heard = (kind, text) => { if (kind === 'part') say('state', `The game loads: ${Math.round(text * 100)} %`); else if (kind === 'print') say('told', `${text}.`); else if (kind === 'error') say('state', text) }
    await inside.game.ready
    game = inside.game; await send()
    // The scene begins with its own first frame, which closes what was open before it. So the window comes a second time, flies in, and only then the game takes the place of the picture, where the same window is open.
    for (const wait of [400, 700]) { await new Promise(then => setTimeout(then, wait)); await game.ask({ do: 'open', name: 'offer' }) }
    stage.dataset.state = 'plays'; say('state', '')
  } catch { frame.remove(); stage.dataset.state = 'failed'; say('state', 'The game does not run in this browser.') }
}

for (const e of all('price')) e.addEventListener('input', () => {
  if (!e.validity.valid || e.value === '') return
  values.offers.new.price = Number(e.value); for (const other of all('price')) if (other !== e) other.value = e.value
  fill(); send()
})
/** How far the slider is, for its colour. */
function fill() { for (const e of all('price')) if (e.type === 'range') e.style.setProperty('--at', `${(e.value - e.min) / (e.max - e.min) * 100}%`) }
for (const e of all('title')) e.addEventListener('input', () => { if (e.validity.valid) { values.offers.new.title = e.value; send() } })
for (const e of all('play')) { e.hidden = false; e.addEventListener('click', begin) }
// A browser can keep what somebody wrote, and then shows it again.
for (const name of ['price', 'title']) for (const e of all(name)) e.value = values.offers.new[name]
fill()

// On a computer it begins by itself, when all else is there. On a phone, on a slow or dear connection, and for who wants things to stand still, it waits for the button.
const line = navigator.connection, isFree = matchMedia('(hover: hover) and (pointer: fine) and (min-width: 60rem) and (prefers-reduced-motion: no-preference)').matches && !line?.saveData && !/2g|3g/.test(line?.effectiveType ?? '')
if (isFree) { const soon = () => (window.requestIdleCallback ?? setTimeout)(begin); if (document.readyState === 'complete') soon(); else addEventListener('load', soon, { once: true }) }
