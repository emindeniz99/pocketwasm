// A class of the game
// The rules stay in C#: the game says no when the
// gold is not enough. See the class below.
console.log(`${game.player} has ${game.gold} gold`)

const prices: Record<string, number> = { potion: 30, shield: 70, horse: 500 }
for (const thing in prices) {
  try {
    game.buy(thing, prices[thing])
    console.log(`bought ${thing}, ${game.gold} gold left`)
  } catch (e) {
    console.log(`no ${thing}: ${(e as Error).message}`)
  }
}

game.bag()
