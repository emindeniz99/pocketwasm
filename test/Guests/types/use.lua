-- What LuaLS says of kinds.d.lua. A line with "wrong" at its end has to be wrong, and no other one.
local point = kinds.point { x = 1, y = 2 }
local thing = { tiny = 1, name = "lamp", large = 1 << 60, rarity = "rare", path = { point }, isOpen = true }
kinds.thing(thing)
for _, one in ipairs(kinds.things { thing }) do print(#one.name + one.tiny) end
kinds.best = "veryRare"
kinds.gold = kinds.gold + 1
print(kinds.any({ a = 1 }), kinds.any(nil), kinds.rest("a"), kinds.rest("a", 1, nil, "b"), kinds.size({ 1, "a" }))
print(kinds.s64(5) + 1, kinds.maybe(), kinds.maybe(nil), kinds.optional("a"), kinds.optional("a", 1, nil, "common"))
print(kinds.strength { kinds.make("Ada") }, #kinds.bytes("abc"))
local hero = kinds.find("Ada")
if hero then hero:hit(5) end
local button = kinds.ask("Buy?", { "yes", "no" })
if button then print(button + 1) end
kinds.later()
kinds.u8("1") -- wrong
kinds.rest(1) -- wrong
kinds.rarity("Rare") -- wrong
kinds.thing({ tiny = 1 }) -- wrong
local nobody = kinds.find("Ada")
nobody:hit(5) -- wrong
kinds.use(kinds.make("Ada")) -- wrong
kinds.hidden() -- wrong
kinds.text() -- wrong
