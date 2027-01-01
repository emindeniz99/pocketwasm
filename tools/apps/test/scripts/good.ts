// Fits each app: it asks before it uses what not every app has.
if (game.gift) game.gift(5)
game.gift?.(5)
if (game.hero) { const hero = game.hero(); hero.hit(1); if (hero.fly) hero.fly(3) }
if (typeof shop !== 'undefined') shop.buy('a "game.old(1)"')
globalThis.shop?.buy('x')
const bonus: string = game.bonus ?? 'none' // game.gift(1) is a comment
game.old?.(1)
game.pay(3); game.best = 'rare'
const text = `you have ${game.gold} gold, not game.old(1)`, slash = /game.gift(5)/.test(text)
if (game.ask) { const answer: number | null = await game.ask(text + bonus + slash) }
if (game.offers) for (const offer of game.offers()) if (offer.left) offer.left.trim()
if (game.ask) game.best = 'legendary'
