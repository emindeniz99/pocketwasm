-- words.js in Lua.
local function number(text)
  if not text:match("^%d+$") then error("no number: " .. text, 0) end
  return math.tointeger(text)
end

local counts, all, x = {}, {}, 1
for i = 1, 20000 do
  x = x * 16807 % 2147483647
  local word = "w" .. x % 500
  if not counts[word] then counts[word] = 0; all[#all + 1] = word end
  counts[word] = counts[word] + 1
end
table.sort(all, function(a, b) if counts[a] ~= counts[b] then return counts[a] > counts[b] end return a < b end)
for i = 1, 3 do print(all[i] .. " " .. counts[all[i]]) end
local hash = 0
for _, word in ipairs(all) do hash = (hash * 31 + counts[word] * #word) % 1000003 end
print(#all .. " words, hash " .. hash)
local good, message = pcall(function()
  print(number("12") + number("30"))
  print(number("12x"))
end)
if not good then print(message) end
print("Grüße ✓")
