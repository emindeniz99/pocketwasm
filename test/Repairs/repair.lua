repair("Shop.Price", function(shop, item, level) return math.max(0, old(item, level)) + item.worth + shop.gold end)
repair("Shop.Pay", function(shop, price) shop:say("pays " .. price) old(price // 2) end)
repair("Shop.Best", function(shop, all, by) return all[2] end)
repair("Rules.Difficulty", function(level, before) return old(level, before) / 2 end)
repair("rules.offers", function(most, names, rarity, isOpen)
  local all = old(most, names, rarity, isOpen)
  all[#all + 1] = { name = (most or "null") .. " " .. rarity .. " " .. tostring(isOpen), price = 7, rarity = "veryRare" }
  return all
end)
repair("Rules.Sum", function(event, a, b, c, f, bytes, r) return event + a.price + b.price + c.price + math.tointeger(f) + #bytes + #r + 1000 end)
repair("Rules.Start", function() old() old() end)
