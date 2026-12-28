-- A small library of a shop and its first use, some of what a script of a game does.
local goods = { sword = { price = 30, power = 4 }, shield = { price = 45, power = 2 }, potion = { price = 5, power = 1 } }

Bag = {}
Bag.__index = Bag
function Bag.new() return setmetatable({ items = {} }, Bag) end
function Bag:add(name) table.insert(self.items, { name = name, price = goods[name].price }) return self end
function Bag:worth() local sum = 0 for _, item in ipairs(self.items) do sum = sum + item.price end return sum end
function Bag:text()
  local all = {}
  for _, item in ipairs(self.items) do all[#all + 1] = ("%s (%d)"):format(item.name, item.price) end
  return table.concat(all, ", ")
end

function buy(name)
  if not goods[name] then error("no " .. name .. " here") end
  game.gold = game.gold - goods[name].price
  return "one " .. name .. ", " .. game.gold .. " gold left"
end

local bag = Bag.new():add("sword"):add("potion"):add("shield")
game.log(bag:text() .. ": " .. game.add(bag:worth(), 1))
game.log(buy("potion"))
local ok, why = pcall(buy, "castle")
game.log((why:gsub("no (%w+)", "%1 is not there")))
local names = {}
for name in pairs(goods) do names[#names + 1] = name end
table.sort(names)
game.log(table.concat(names, " "))
