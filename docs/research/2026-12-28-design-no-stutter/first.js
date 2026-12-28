// A small library of a shop and its first use, some of what a script of a game does.
const goods = { sword: { price: 30, power: 4 }, shield: { price: 45, power: 2 }, potion: { price: 5, power: 1 } }

class Bag {
  constructor() { this.items = [] }
  add(name) { this.items.push({ name, ...goods[name] }); return this }
  get worth() { return this.items.reduce((sum, item) => sum + item.price, 0) }
  text() { return this.items.map(item => `${item.name} (${item.price})`).join(", ") }
}

function buy(name) {
  if (!goods[name]) throw new Error(`no ${name} here`)
  game.gold = game.gold - goods[name].price
  return `one ${name}, ${game.gold} gold left`
}

{
  const bag = new Bag().add("sword").add("potion").add("shield")
  game.log(`${bag.text()}: ${game.add(bag.worth, 1)}`)
  game.log(buy("potion"))
  try { buy("castle") } catch (error) { game.log(error.message.replace(/no (\w+)/, "$1 is not there")) }
  game.log(JSON.stringify({ bag: bag.items, sorted: Object.keys(goods).sort() }))
}
