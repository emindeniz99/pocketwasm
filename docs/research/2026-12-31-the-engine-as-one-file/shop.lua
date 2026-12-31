-- The same as shop.js.
local offers = { { id = "gems", price = 499, hot = true }, { id = "gold", price = 199, hot = true }, { id = "skin", price = 999 } }
function start(percent)
  local coins, lines = tonumber(host.call("coins", "[]")), {}
  for _, o in ipairs(offers) do
    local price = math.floor(o.price * (100 - percent) + 0.5) / 100
    lines[#lines + 1] = string.format("%s: %.2f%s", o.id:upper(), price, o.hot and " hot" or "")
    if price < coins / 50 then host.call("show", '["' .. o.id .. '",' .. price .. "]") end
  end
  print(table.concat(lines, "; "))
  return #lines + coins
end
function work(rounds) local s, seen = 0, {}; for i = 0, rounds - 1 do s = (s + i * 3) % 1000003; seen["k" .. i % 100] = s end; return s end
function breaks(name) local player = nil; return player[name] end
function forever() while true do end end
function deep(n) return n > 0 and 1 + deep(n - 1) or 0 end
function nested(n) if n == 0 then return 0 end; local fine, value = pcall(nested, n - 1); return fine and value + 1 or value end
