// What an event does: reads a list of the game, asks the game, makes texts.
class Offer {
  constructor(id, price) { this.id = id; this.price = price }
  cut(percent) { return Math.round(this.price * (100 - percent)) / 100 }
}
const offers = JSON.parse('[{"id":"gems","price":499,"tags":["new","hot"]},{"id":"gold","price":199,"tags":["hot"]},{"id":"skin","price":999,"tags":[]}]')
function start(percent) {
  const coins = JSON.parse(host.call('coins', '[]')), lines = []
  for (const o of offers) {
    const price = new Offer(o.id, o.price).cut(percent)
    lines.push(`${o.id.toUpperCase()}: ${price.toFixed(2)}${o.tags.includes('hot') ? ' hot' : ''}`)
    if (price < coins / 50) host.call('show', JSON.stringify([o.id, price]))
  }
  console.log(lines.join('; '))
  return lines.length + coins
}
function work(rounds) { let s = 0; const seen = new Map(); for (let i = 0; i < rounds; i++) { s = (s + i * 3) % 1000003; seen.set('k' + i % 100, s) } return s + seen.size }
function breaks(name) { const player = null; return player[name] }
function forever() { for (;;); }
function deep(n) { return n ? 1 + deep(n - 1) : 0 }
function fills() { const all = []; for (;;) all.push(new Uint8Array(100000).fill(1)) }
