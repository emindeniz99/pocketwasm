// A mistake
const shop = {
  potion: { price: 30 },
  shield: { price: 70 },
}

function priceOf(thing) {
  return shop[thing].price
}

console.log(priceOf('potion'))
console.log(priceOf('horse'))
