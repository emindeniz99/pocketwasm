// A script as text. QuickJS runs it, which is a plugin itself.
async function shop() {
  const hero = game.player
  const price = hero.hp < 20 ? 20 : 35
  const answer = await game.ask(`${hero.name} has ${hero.hp} points. A potion for ${price} gold?`, ['yes', 'no'])
  if (answer !== 0) return
  try {
    game.pay(price)
    hero.heal(50)
    game.say(`${hero.name} has ${hero.hp} points and ${game.gold} gold`)
  } catch (error) {
    game.say(`no potion: ${error.message}`)
  }
}

const worth = level => Math.round(100 * 1.15 ** level)
