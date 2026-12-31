-- Lua
local prices = { potion = 30, shield = 70, horse = 500 }

print(game.player .. " has " .. game.gold .. " gold")

for _, thing in ipairs({ "potion", "shield", "horse" }) do
  local good, why = pcall(game.buy, thing, prices[thing])
  print(thing, good and "bought" or why)
end

return game.gold
