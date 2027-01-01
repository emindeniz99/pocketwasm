// The script that goes to the players: what the form says stands in its first lines, as plain constants, and below them comes the script of the sample, which asks for these values.
import { coloured } from '../../../site/src/coloured.mjs'

export const size = text => new TextEncoder().encode(text).length
const quote = text => /['\\\n]/.test(text) ? JSON.stringify(text) : `'${text}'`, MARK = ['\ue000', '\ue001'], bare = text => text.replace(/[\ue000\ue001]/g, '')
/** The line between the two parts. */
const LINE = '// ---- Below this line it is the same, whatever the form says\n'

/** The script of the sample without its own values. */
export function below(script) {
  const change = (from, to) => { if (script.split(from).length !== 2) throw new Error(`events.js.txt does not have this once: ${from}`); script = script.replace(from, () => to) }
  change(/^let event +\/\/ the values\n/m.exec(script)?.[0] ?? 'let event', 'let event\nconst form = { offers: { new: newOffer, big: bigOffer }, days: rewards, missed, wheel: { price: spinCosts, seed, prizes } }\n')
  change('event = JSON.parse(values)', 'event = form')
  change('// The rule: who has spent a lot gets another one.\nconst mine = () => garden.spent >= 5000 ? event.offers.big : event.offers.new\n', '')
  return script.slice(script.indexOf('\nlet event\n') + 1)
}

/** The first lines, in parts: the two offers and the rule for them, the rewards and the wheel. was: marks what is another value than there, and the one at the slider. */
function parts(values, was) {
  const value = (...path) => { const find = all => path.reduce((one, key) => one[key], all), now = find(values), text = typeof now === 'string' ? quote(now) : String(now); return was && (now !== find(was) || path.join() === was.pull) ? MARK.join(text) : text }
  const offer = (name, who) => `const ${name} = {
  title: ${value('offers', who, 'title')},
  picture: ${value('offers', who, 'picture')}, count: ${value('offers', who, 'count')},
  price: ${value('offers', who, 'price')}, seconds: ${value('offers', who, 'seconds')},
}
`
  const list = (all, across, ...path) => { let text = ''; for (let i = 0; i < all.length; i += across) text += `  ${all.slice(i, i + across).map((one, k) => `[${one.map((_, n) => value(...path, i + k, n)).join(', ')}]`).join(', ')},\n`; return `[\n${text}]\n` }
  return {
    new: `// Who has spent a lot gets another offer.\n${offer('newOffer', 'new')}`, big: offer('bigOffer', 'big'), rule: 'const mine = () =>\n  garden.spent >= 5000 ? bigOffer : newOffer\n',
    days: `\n// Seven days of rewards. Who misses a day begins again, or goes on.\nconst rewards = ${list(values.days, 2, 'days')}const missed = ${value('missed')}\n`,
    wheel: `\n// The lucky wheel: a prize, how many, and its chance.\nconst spinCosts = ${value('wheel', 'price')}, seed = ${value('wheel', 'seed')}\nconst prizes = ${list(values.wheel.prizes, 2, 'wheel', 'prizes')}`,
  }
}
/** The whole text. */
export const compose = (values, rest) => Object.values(parts(values)).join('') + '\n' + LINE + rest
/** What stands below the line, in a text that somebody changed, and null when the line is gone. */
export const restOf = text => { const at = text.indexOf(LINE); return at < 0 ? null : text.slice(at + LINE.length) }

const NAMES = { new: 'the offer for a new player', big: 'the offer for a big spender', offers: 'the two offers', days: 'the daily rewards', wheel: 'the lucky wheel', rest: 'the windows and the buttons' }, lines = text => text.split('\n').length - 1
/** The text as the page shows it: a list of { name, html, says }. What says something is folded behind these words. tab: the part that is open. was: the values that were there first, and a mark shows what is another one. */
export function shown(text, values, was, tab, player) {
  const rest = restOf(text), one = (name, text, isOpen) => ({ name, html: coloured(text, MARK), says: isOpen ? '' : `${lines(bare(text))} more lines: ${NAMES[name]}` })
  // Somebody wrote into the lines of the form: then all of them are there as they are.
  if (rest === null || text !== compose(values, rest)) { const at = rest === null ? 0 : text.length - rest.length; return [...at ? [one('form', text.slice(0, at), true)] : [], one('rest', text.slice(at), !at)] }
  const all = parts(values, { ...was, pull: `offers,${player},price` })
  const offers = tab === 'offer' ? [one('new', all.new, player === 'new'), one('big', all.big, player === 'big'), one('rule', all.rule, true)] : [one('offers', all.new + all.big + all.rule, false)]
  return [...offers, one('days', all.days, tab === 'days'), one('wheel', all.wheel, tab === 'wheel'), one('rest', '\n' + LINE + rest, false)]
}

const PARTS = { title: 'the title', picture: 'the picture', count: 'how many', price: 'the price', seconds: 'how long it runs' }
/** What is new since before, in plain words: "You changed the price from 120 to 60.", and '' for nothing. */
export function told(values, before) {
  const all = [], see = (what, now, was) => { if (JSON.stringify(now) !== JSON.stringify(was)) all.push(what + (typeof now === 'number' ? ` from ${was.toLocaleString('en')} to ${now.toLocaleString('en')}` : typeof now === 'string' && what !== PARTS.picture ? ` to “${now}”` : '')) }
  for (const who of Object.keys(values.offers)) for (const key of Object.keys(PARTS)) see(PARTS[key], values.offers[who][key], before.offers[who][key])
  values.days.forEach((day, i) => see(`the reward of day ${i + 1}`, day, before.days[i]))
  if (values.missed !== before.missed) all.push('what happens when somebody misses a day')
  see('the price of a spin', values.wheel.price, before.wheel.price); see('the seed of the wheel', values.wheel.seed, before.wheel.seed)
  values.wheel.prizes.forEach((prize, i) => see(`prize ${i + 1} of the wheel`, prize, before.wheel.prizes[i]))
  return all.length ? `You changed ${all.join(', and ')}.` : ''
}
