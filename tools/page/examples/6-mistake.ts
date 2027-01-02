// A mistake
// Your editor cannot know this one: it shows while it runs.
const shop: Record<string, { price: number }> = {
  potion: { price: 30 },
  shield: { price: 70 },
}

function priceOf(thing: string): number {
  return shop[thing].price
}

console.log(priceOf('potion'))
console.log(priceOf('horse'))
