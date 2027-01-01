const prices = { potion: 30, horse: 500 }

function buy(thing) {
  game.buy(thing, prices[thing])
  return game.gold
}
