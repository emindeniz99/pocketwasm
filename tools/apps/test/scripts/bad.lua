-- Each line that ends so is right in some apps only. "lacks": which ones it breaks. "types": the same, and the simple search does not see it.
if game.hero then game.hero():fly(3) end -- lacks 2.0
game.gift(5) -- lacks 1.9 2.0
game.old(1) -- lacks 1.9 3.0
shop.buy("x") -- lacks 1.9 2.0
print(game.bonus:upper()) -- lacks 1.9 2.0
print(game.ask("")) -- lacks 1.9 2.0 2.1
if game.offers then print(game.offers()[1].left:upper()) end -- types 2.0
if game.hero then game.hero():hit(1) end
