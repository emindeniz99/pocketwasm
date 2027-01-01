// What only stands in a comment or in a text is no use: game.gift(5)
/* shop.buy("x")
   game.old(1) */
const said = "game.gift(5)" + 'game.old(1)' + `shop.buy("x") ${game.gold} game.gift(5)` + /game.gift(5)[/]game.old(1)/.source
if (said.length / game.gold < 0) game.pay(1) // / game.gift(5)
