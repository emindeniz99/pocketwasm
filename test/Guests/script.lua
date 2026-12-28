-- The same as script.js in Lua.
local wrong, count = {}, 0
local function show(x)
  if type(x) == "table" then
    local keys, r = {}, {}
    for key in pairs(x) do keys[#keys + 1] = key end
    table.sort(keys, function(a, b) return tostring(a) < tostring(b) end)
    for _, key in ipairs(keys) do r[#r + 1] = tostring(key) .. "=" .. show(x[key]) end
    return "{" .. table.concat(r, ",") .. "}"
  end
  return math.type(x) == "float" and string.format("%.17g", x) .. "f" or type(x) == "string" and string.format("%q", x) or tostring(x)
end
local function same(is, should, what)
  count = count + 1
  if show(is) ~= show(should) then wrong[#wrong + 1] = what .. ": " .. show(is) .. ", should be " .. show(should) end
end
local function fails(f, message)
  count = count + 1
  local good, e = pcall(f)
  if good then wrong[#wrong + 1] = message .. ": no error" elseif not tostring(e):find(message, 1, true) then wrong[#wrong + 1] = message .. ": " .. tostring(e) end
end
local k = kinds

for _, x in ipairs { true, false } do same(k.bool(x), x, "bool") end
for _, t in ipairs { { "u8", 0, 255 }, { "s8", -128, 127 }, { "u16", 0, 65535 }, { "s16", -32768, 32767 }, { "u32", 0, 2 ^ 32 // 1 | 0 - 1 }, { "s32", -(1 << 31), (1 << 31) - 1 } } do
  local name, least, most = t[1], t[2], name == "u32" and 0xffffffff or t[3]
  if name == "u32" then most = 0xffffffff end
  for _, x in ipairs { least, most, 0, 1 } do same(k[name](x), x, name) end
  fails(function() k[name](least - 1) end, name .. ": argument 1 should be a whole number from " .. least .. " to " .. most)
  fails(function() k[name](most + 1) end, "should be a whole number")
  fails(function() k[name](0.5) end, "and is a number")
end
for _, x in ipairs { 0, 1 << 53, math.maxinteger, math.mininteger } do same(k.s64(x), x, "s64") end
same(k.s64(3.0), 3, "s64 of 3.0"); same(k.u64(math.maxinteger), math.maxinteger, "u64")
fails(function() k.s64(2 ^ 63) end, "whole number"); fails(function() k.u64(-1) end, "whole number"); fails(function() k.s64(0 / 0) end, "whole number")
for _, x in ipairs { 0.0, -0.0, 0.1, 1e308, 5e-324, 1 / 0, -1 / 0, 3.0 } do same(k.f64(x), x, "f64") end
same(k.f64(3), 3.0, "f64 of 3"); same(k.f64(0 / 0) ~= k.f64(0 / 0), true, "f64 of nan"); same(k.f32(0.5), 0.5, "f32")
for _, x in ipairs { "", "a", "größter Schild 🛡", "a\0b", ("x"):rep(100000) } do same(k.text(x), x, "text") end
for _, x in ipairs { "common", "rare", "veryRare" } do same(k.rarity(x), x, "rarity") end
for _, x in ipairs { "left", "right", "middle" } do same(k.side(x), x, "side") end
fails(function() k.rarity("Rare") end, "one of: common, rare, veryRare"); fails(function() k.rarity(1) end, "one of"); fails(function() k.side("links") end, "one of"); fails(function() k.side("") end, "one of")
same(k.bytes("\0\255\7"), "\0\255\7", "bytes"); same(k.bytes(""), "", "no bytes")

same(k.maybe(nil), nil, "maybe"); same(k.maybe(), nil, "maybe left out"); same(k.maybe(0), 0, "maybe 0"); same(k.maybeText(nil), nil, "maybeText"); same(k.maybeText(""), "", "maybeText empty")
same(k.point { x = 1.5, y = -2 }, { x = 1.5, y = -2.0 }, "point"); same(k.price { gold = 9.5 }, { gold = 9.5 }, "price")
local function thing(more)
  local r = { tiny = 255, name = "lamp", large = math.mininteger, rarity = "veryRare", at = { x = 1.5, y = 2.0 }, path = { { x = 0.0, y = 1.0 }, { x = 2.0, y = 3.0 } }, isOpen = true }
  for key, x in pairs(more or {}) do if x == "gone" then r[key] = nil else r[key] = x end end
  return r
end
same(k.thing(thing()), thing(), "thing")
same(k.thing(thing { note = "", at = "gone", path = {}, more = { deep = { 1, { a = 2 } } } }), thing { note = "", at = "gone", path = {} }, "thing with less and more")
fails(function() k.thing(thing { name = "gone" }) end, "argument 1 has no name"); fails(function() k.thing(thing { name = 5 }) end, "thing: argument 1, name, should be a text and is a whole number")
fails(function() k.thing { tiny = 1 } end, "argument 1 has no name"); fails(function() k.thing(thing { at = { x = 1 } }) end, "has no y"); fails(function() k.thing { 1 } end, "should be an object and is a list")
same(k.maybeThing(nil), nil, "maybeThing"); same(k.maybeThing(thing()), thing(), "maybeThing"); same(#k.things { thing(), thing { at = "gone" }, thing() }, 3, "things"); same(k.things {}, {}, "no things")
same(k.texts { "a", "", "ü" }, { "a", "", "ü" }, "texts"); same(k.lists { {}, { 1, 2 }, { 3 } }, { {}, { 1, 2 }, { 3 } }, "lists")
same(k.rarities { "rare", "common" }, { "rare", "common" }, "rarities"); same(k.sides { "right", "left" }, { "right", "left" }, "sides")
fails(function() k.texts { "a", 1 } end, "texts: argument 1 should be a text and is a whole number"); fails(function() k.texts("a") end, "should be a list and is a text"); fails(function() k.lists { { 1 }, 2 } end, "should be a list")
same(k.many("a", 1 << 40, thing(), true, "e", 0.5), "a1099511627776lamp2Truee0.5", "many")
same(k.sixteen("a", "b", "c", "d", "e", "f", "g", "h"), "abcdefgh", "sixteen"); same(k.seventeen("a", "b", "c", "d", "e", "f", "g", "h", true), "abcdefghTrue", "seventeen"); same(k.sided("right"), "Right 7", "sided")
for _, n in ipairs { 0, 200, 300, 5000, 300000, 100 } do same(k.letters(n), ("x"):rep(n), "letters") end
fails(function() k.many("a", 1, thing(), true) end, "argument 6 is missing, it should be a number")
for _, x in ipairs({ true, 5, 0.5, "ü", { 1, { 2 }, "a" }, { a = 1, b = { c = { 1 } } } }) do same(k.any(x), x, "any") end
same(k.any(nil), nil, "any nil"); same(k.any(k.find("Ada")) == k.find("Ada"), true, "any object of the game")
same(k.rest("n"), { "n0" }, "rest of none"); same(k.rest("n", 1, false, { 2 }, { a = "b" }), { "n4", 1, false, { 2 }, { a = "b" } }, "rest"); same(k.rest("n", nil, 5)[3], 5, "behind a nil"); same(k.size({ 1, "a" }), 2, "size")
same(k.optional("a"), "a5noneRare1.5", "optional"); same(k.optional("a", 1, "c", "common", 2), "a1cCommon2", "all of them"); same(k.optional("a", nil, nil, "common"), "a5-Common1.5", "some of them")

fails(function() k.text() end, "text: argument 1 is missing"); fails(function() k.text(nil) end, "should be a text and is null"); fails(function() k.bool(1) end, "true or false"); fails(function() k.f64("1") end, "should be a number and is a text")
fails(function() k.text(print) end, "a function cannot"); fails(function() k.text(coroutine.create(print)) end, "a coroutine cannot"); fails(function() k.point { x = 1, y = 2, [true] = 3 } end, "a key that is no text")
local deep = {} for _ = 1, 200 do deep = { deep } end fails(function() k.texts(deep) end, "100 deep"); local round = {} round[1] = round; fails(function() k.lists(round) end, "100 deep")
fails(function() k.pay(1000) end, "not enough gold: 100"); fails(function() k.check(false) end, "not good"); fails(function() k.broken() end, "broken"); same(k.nothing(), nil, "nothing")
fails(function() k.pay(1000) end, "script.lua:"); fails(function() k.none() end, "none")

k.gold = 50; same(k.gold, 50.0, "gold"); same(k.pay(20), 30.0, "pay"); same(k:pay(5), 25.0, "pay with a colon"); k.best = "rare"; same(k.best, "rare", "best"); fails(function() k.gold = "x" end, "gold: argument 1 should be a number")
fails(function() k.count = 5 end, "that a script can set"); fails(function() k.new = 5 end, "that a script can set"); same(k.count, 0, "count")

local ada, boss = k.find("Ada"), k.find("Boss")
same(k.find("nobody"), nil, "nobody"); same({ ada.name, ada.hp, boss.armour }, { "Ada", 100, 3 }, "heroes"); same(k.find("Ada") == ada, true, "the same object"); same(k.all()[1] == ada, true, "the same in a list")
same({ ada:hit(30), ada.hp, boss:hit(30) }, { 70, 70, 90 }, "hit"); ada.name = "Ada L."; same(ada.name, "Ada L.", "a new name"); same(ada:friend(boss) == boss, true, "friend"); same(k.strength { ada, boss }, 160, "strength"); same(k.strength({}, ada), 70, "strength of one")
same(k.use(k.sword), "used sword", "use"); fails(function() k.use(ada) end, "argument 1 should be a Item"); fails(function() k.use { name = "sword" } end, "should be a Item"); fails(function() k.strength { ada, k.sword } end, "should be a Hero"); fails(function() k.use(nil) end, "should be a Item")
local text, hit = k.text, ada.hit; same(text("a"), "a", "a function taken out"); fails(function() hit(1) end, "needs its object"); fails(function() hit(k.sword, 1) end, "is of Hero"); fails(function() ada.hit(5) end, "write a colon"); fails(function() hit(boss, 1) end, "is of Hero")
same(getmetatable(ada), false, "no way to more"); fails(function() setmetatable(ada, {}) end, "table expected"); same(tostring(ada), "Hero", "tostring")
same(io, nil, "io"); same(os, nil, "os"); same(debug, nil, "debug"); same(package, nil, "package"); same(dofile, nil, "dofile"); fails(function() assert(load(string.dump(function() end), "", "t")) end, "binary chunk")
k.say("from script"); print("printed", 1, true)
function add(a, b) return a + b end
function give(x) return x end
function later(x) local n = k.ask("Buy?", { x }); k.say("answer " .. tostring(n)); if n == 13 then error("bad luck") end return n end
shop = { open = function(name) return name .. " is open" end }
return #wrong > 0 and wrong or count .. " good"
