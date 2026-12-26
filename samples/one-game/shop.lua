-- The same idea as shop.js. An editor with LuaLS knows `game` from game.d.lua.
for _, offer in ipairs(game.offers()) do
  local good, e = pcall(game.pay, offer.price)
  if good then
    game.log(("bought %s (%s), %d gold left"):format(offer.name, offer.rarity, game.gold))
  else
    game.log(("no %s: %s"):format(offer.name, e))
  end
end
local hero = game.find("Ada")
if hero then
  local button = game.ask(("%s has %d points. Heal?"):format(hero.name, hero.hp), { "yes", "no" })
  if button == 0 then game.log(("%s has %d points now"):format(hero.name, hero:heal(50))) end
end
