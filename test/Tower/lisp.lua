-- A Lisp of 40 lines, the highest floor.
local js = require "js"
local known = {
  ["+"] = function(a, b) return a + b end,
  join = function(a, b) return tostring(a) .. tostring(b) end,
  pay = function(n) return js.global.game:pay(n) end,
  log = function(t) js.global.game:log(t) end,
}
local function read(text)
  local at = 1
  local function one()
    at = text:find("%S", at)
    local c = text:sub(at, at)
    if c == "(" then
      local list = {}
      at = at + 1
      while text:match("^%s*%)", at) == nil do list[#list + 1] = one() end
      at = select(2, text:find("^%s*%)", at)) + 1
      return list
    end
    local from, to, s = text:find('^"([^"]*)"', at)
    if from then at = to + 1; return { text = s } end
    from, to, s = text:find("^([^%s()]+)", at)
    at = to + 1
    return tonumber(s) or s
  end
  return one()
end
local function run(x)
  if type(x) ~= "table" then return x end
  if x.text then return x.text end
  local arguments = {}
  for i = 2, #x do arguments[i - 1] = run(x[i]) end
  return known[x[1]](table.unpack(arguments))
end
function lisp(text) return run(read(text)) end
