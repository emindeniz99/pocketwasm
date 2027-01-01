// Each line that ends so is right in some apps only. "lacks": which ones it breaks. "types": the same, and the simple search does not see it.
if (game.hero) game.hero().fly(3) // lacks 2.0
game.gift(5) // lacks 1.9 2.0
game.old(1) // lacks 1.9 3.0
shop.buy('x') // lacks 1.9 2.0
game.bonus.trim() // lacks 1.9 2.0
const answer: number | null = await game.ask('') // lacks 1.9 2.0 2.1
if (game.offers) game.offers()[0].left.trim() // types 2.0
if (game.hero) game.hero().hit(1)
