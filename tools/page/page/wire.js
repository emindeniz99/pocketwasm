// What goes to the players, as somebody reads it: the values of the event demo, with a mark on what is new.
const make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
export const size = text => new TextEncoder().encode(text).length

/** The values as the text that goes: a line for each part, the offer of this player in front of the other, and a mark on what is new since before. */
export function lines(values, before, player) {
  const find = (all, path) => path.reduce((one, key) => one?.[key], all)
  const value = (...path) => { const now = find(values, path), text = JSON.stringify(now); return now === find(before, path) ? text : make('mark', { textContent: text }) }
  // What does not break when the line does.
  const unit = (...inside) => make('span', { className: 'unit' }, ...inside)
  const fields = (end, ...path) => Object.keys(find(values, path)).filter(key => key !== 'prizes').map((key, i, all) => unit(`"${key}":`, value(...path, key), i < all.length - 1 ? ',' : end))
  const list = (end, ...path) => find(values, path).map((one, i, all) => unit('[', ...one.flatMap((_, k) => [k ? ',' : '', value(...path, i, k)]), i < all.length - 1 ? '],' : ']' + end))
  const line = (deep, isTheirs, ...inside) => make('div', { className: isTheirs ? 'theirs' : '', style: `--deep:${deep}` }, ...inside)
  return [
    line(0, true, '{"offers":{'), line(1, player === 'new', '"new":{', ...fields('},', 'offers', 'new')), line(1, player === 'big', '"big":{', ...fields('}},', 'offers', 'big')),
    line(0, true, '"days":[', ...list('],', 'days')), line(0, true, '"missed":', value('missed'), ','),
    line(0, true, '"wheel":{', ...fields(',', 'wheel')), line(1, true, '"prizes":[', ...list(']}}', 'wheel', 'prizes'))]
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
