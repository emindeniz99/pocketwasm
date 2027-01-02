// A form that changes a script, and the real game that runs it, for any page: the page has elements with data-live, and this finds them. pull is the slider, rule the two choices, script the text in each language, whose parts are low and under for the two numbers, and screen has a picture of the game with the picture of its button above it.
// What goes to the game is the TypeScript on the page without its types, which data-sent has, and the two numbers; the rest of each letter is the same, and at the same place. Until the game runs, the pictures follow the form, by the rule of the script.
// The game stands in a frame, for Unity takes the keys of the whole page that it is in. Its address has /events/ in it, and by that the build knows which of its two demos to show.
import { fills } from '../../../tools/page/page/full.js'

const all = name => [...document.querySelectorAll(`[data-live="${name}"]`)], one = name => all(name)[0], stage = one('stage'), screen = one('screen'), pull = one('pull'), rules = all('rule'), chip = one('chip')
const { pictures, coins, full } = stage.dataset, pays = JSON.parse(one('pays').dataset.words), picture = one('game'), button = one('button'), alt = picture.alt, calm = matchMedia('(prefers-reduced-motion: reduce)')
const say = (name, text) => { for (const e of all(name)) e.textContent = text }, text = () => one('script').dataset.sent.replace('UNDER', rule()).replace('LOW', pull.value), rule = () => rules.find(e => e.checked).value
let game, began = false, busy = false, hop

function form() { say('price', pull.value); pull.style.setProperty('--fill', `${(pull.value - pull.min) / (pull.max - pull.min) * 100}%`) }
function script() { say('low', pull.value); say('under', rule()); for (const e of all('bytes')) e.textContent = new TextEncoder().encode([...stage.querySelectorAll(`.${e.dataset.language} [data-live=part]`)].map(e => e.textContent).join('')).length.toLocaleString('en') }

/** The phone shows what the script says: by the game, or by a picture where it does not run. */
async function phone() {
  const isLow = Number(coins) < Number(rule()), price = isLow ? pull.value : full
  say('pays', pays[isLow ? 0 : 1]); button.src = `${pictures}price-${price}.avif`; picture.alt = alt.replace('60', price)
  if (!game || busy) return
  busy = true
  for (let sent; sent !== text();) {                                // the last one counts, when somebody pulls on while the game works
    sent = text(); const answer = await game.timed({ do: 'script', name: '', code: sent })
    say('took', answer.ok ? `on the screen after ${answer.took} ms` : ''); say('state', answer.ok ? '' : answer.text)
  }
  busy = false
}

const again = (e, name) => { e.classList.remove(name); void e.offsetWidth; e.classList.add(name) }
/** The places of the cube: the notch of each pocket. */
const notches = () => { const from = stage.getBoundingClientRect(); return [...stage.querySelectorAll('.st-head svg')].map(e => { const at = e.getBoundingClientRect(); return [at.left - from.left + at.width / 2, at.top - from.top + at.height * .25] }) }
const rest = () => { const [x, y] = notches()[2]; chip.style.setProperty('--x', `${x}px`); chip.style.setProperty('--y', `${y}px`) }

/** Something in the form is new: the cube hops to the script, which changes, and on to the phone. what: the number that changed. */
function send(what) {
  form(); hop?.cancel()
  if (calm.matches) { script(); return phone() }
  const [a, b, c] = notches(), at = ([x, y], up, turn, size = 1) => ({ transform: `translate(${x}px, ${y - up}px) rotate(${turn}deg) scale(${size})` })
  hop = chip.animate([at(a, 0, -12), { ...at(a, 22, 40, 1.7), offset: .12 }, { ...at(b, 22, 150, 1.7), offset: .4 }, { ...at(b, 0, 168), offset: .5 }, { ...at(b, 22, 200, 1.7), offset: .6 }, { ...at(c, 22, 330, 1.7), offset: .9 }, at(c, 0, 348)], { duration: 900, easing: 'cubic-bezier(.6, .05, .2, 1)' })
  const mine = hop; setTimeout(() => { if (mine !== hop) return; script(); again(one('sent'), 'flash'); again(one(what), 'new') }, 430)
  hop.onfinish = () => { phone(); again(one('phone'), 'land') }
}

/** Brings the game into the place of the picture. Until it is there the picture stays, and so it does when the game cannot run here. */
async function begin() {
  if (began || !stage.dataset.game) return
  began = true; for (const e of all('play')) e.hidden = true
  say('state', 'The game loads')
  const frame = Object.assign(document.createElement('iframe'), { src: stage.dataset.game, title: 'The game' })
  try {
    await new Promise((yes, no) => { frame.onload = yes; frame.onerror = no; screen.append(frame) })
    const inside = frame.contentWindow
    if (!inside.game) throw new Error('no game')
    // A button on the home screen of the game is of an event that our small script does not have, so its own one comes again.
    inside.heard = (kind, what) => { if (kind === 'part') say('state', `The game loads: ${Math.round(what * 100)} %`); else if (kind === 'error') say('state', what); else if (kind === 'open' && game) { game.ask({ do: 'script', name: '', code: text() }) } }
    await inside.game.ready
    // The scene begins with its own first frame, which closes what was open before it. So the script comes once more, its window flies in, and only then the game takes the place of the picture, where the same window is open.
    for (const wait of [0, 400, 700]) { await new Promise(then => setTimeout(then, wait)); await inside.game.ask({ do: 'script', name: '', code: text() }) }
    await new Promise(then => setTimeout(then, 500)); game = inside.game; await phone(); stage.dataset.state = 'plays'; fills(screen, one('full'), one('state'))
  } catch { frame.remove(); stage.dataset.state = 'failed'; say('state', 'The game does not run in this browser.') }
}

let isTouched = false; stage.addEventListener('pointerdown', () => { isTouched = true }); stage.addEventListener('keydown', () => { isTouched = true })
pull.addEventListener('input', () => send('low')); for (const e of rules) e.addEventListener('change', () => send('under'))
for (const e of all('fold')) e.addEventListener('click', () => { const isOpen = e.getAttribute('aria-expanded') !== 'true'; for (const one of all('fold')) if (one.dataset.fold === e.dataset.fold) one.setAttribute('aria-expanded', isOpen); for (const part of stage.querySelectorAll(e.dataset.fold === 'wide' ? '.folded.wide' : '.folded')) part.classList.toggle('open', isOpen) })
for (const e of all('play')) { e.hidden = false; e.addEventListener('click', begin) }
addEventListener('resize', rest); document.fonts.ready.then(rest)
// Once, by itself: the rule changes, and a player with few coins gets the low price. A browser can keep what somebody chose, so the form begins anew.
pull.value = pull.defaultValue; rules[0].checked = true; one('language').checked = true; form(); rest()
if (!calm.matches) { rules[1].checked = true; script(); phone(); setTimeout(() => { if (isTouched || rules[0].checked) return; rules[0].checked = true; send('under') }, 1400) }

// On a computer the game begins by itself, when all else is there. On a phone, on a slow or dear connection, and for who wants things to stand still, it waits for the button.
const line = navigator.connection, isFree = matchMedia('(hover: hover) and (pointer: fine) and (min-width: 60rem)').matches && !calm.matches && !line?.saveData && !/2g|3g/.test(line?.effectiveType ?? '')
if (isFree) { const soon = () => (window.requestIdleCallback ?? setTimeout)(begin); if (document.readyState === 'complete') soon(); else addEventListener('load', soon, { once: true }) }
