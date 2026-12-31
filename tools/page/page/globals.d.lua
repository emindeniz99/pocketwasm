-- What Lua itself has, for the suggestions of lua.js: the functions that a small script wants. https://www.lua.org/manual/5.5/manual.html#6 has all of them.

---Writes a line for who tests the script.
---@param ... any
function print(...) end

---The items of a list, one after the other: for i, item in ipairs(list) do
---@param list any[]
function ipairs(list) end

---All that a table has, in no order: for key, value in pairs(items) do
---@param items table
function pairs(items) end

---Any value as text.
---@param value any
---@return string
function tostring(value) end

---The number that a text says, or nil.
---@param text string
---@param base? integer
---@return number?
function tonumber(text, base) end

---What a value is: "nil", "number", "string", "boolean", "table" or "function".
---@param value any
---@return string
function type(value) end

---Stops with this message, and names the line.
---@param message any
function error(message) end

---Stops with the message when the value is false or nil.
---@param value any
---@param message? string
function assert(value, message) end

---Calls a function. true and what it gives, or false and the error.
---@param run function
---@param ... any
---@return boolean, any
function pcall(run, ...) end

---How many values there are with "#", or those from a place on.
---@param from integer | "#"
---@param ... any
function select(from, ...) end

---Another table that says what an operator or a missing name of this one does.
---@param items table
---@param meta table?
---@return table
function setmetatable(items, meta) end

math = {}

---The largest whole number that is not above x.
---@param x number
---@return integer
function math.floor(x) end

---The smallest whole number that is not below x.
---@param x number
---@return integer
function math.ceil(x) end

---Without the sign.
---@param x number
---@return number
function math.abs(x) end

---The smallest one.
---@param x number
---@param ... number
---@return number
function math.min(x, ...) end

---The largest one.
---@param x number
---@param ... number
---@return number
function math.max(x, ...) end

---A number by chance: from 0 to 1, from 1 to the first, or from the first to the second.
---@param from? integer
---@param to? integer
---@return number
function math.random(from, to) end

---@param x number
---@return number
function math.sqrt(x) end

---Of an angle in radians.
---@param x number
---@return number
function math.sin(x) end

---Of an angle in radians.
---@param x number
---@return number
function math.cos(x) end

---The angle to a place, in radians.
---@param y number
---@param x? number
---@return number
function math.atan(y, x) end

---Radians as degrees.
---@param x number
---@return number
function math.deg(x) end

---Degrees as radians.
---@param x number
---@return number
function math.rad(x) end

---@type number
math.pi = 0

---@type number
math.huge = 0

string = {}

---A text with values in it: string.format("%d gold, %.1f s", gold, seconds)
---@param how string
---@param ... any
---@return string
function string.format(how, ...) end

---How long a text is, in bytes. #text says the same.
---@param text string
---@return integer
function string.len(text) end

---A part of a text. Below 0 counts from its end.
---@param text string
---@param from integer
---@param to? integer
---@return string
function string.sub(text, from, to) end

---@param text string
---@return string
function string.upper(text) end

---@param text string
---@return string
function string.lower(text) end

---The same text so many times.
---@param text string
---@param times integer
---@param between? string
---@return string
function string.rep(text, times, between) end

---Where a pattern begins and ends in a text, or nil.
---@param text string
---@param pattern string
---@param from? integer
---@param isPlain? boolean
---@return integer?, integer?
function string.find(text, pattern, from, isPlain) end

---What a pattern finds in a text, or nil.
---@param text string
---@param pattern string
---@return string?
function string.match(text, pattern) end

---All that a pattern finds, one after the other: for word in string.gmatch(text, "%a+") do
---@param text string
---@param pattern string
function string.gmatch(text, pattern) end

---Puts something else in the place of what a pattern finds.
---@param text string
---@param pattern string
---@param new string | table | function
---@return string, integer
function string.gsub(text, pattern, new) end

table = {}

---Puts a value at the end of a list. With three arguments the second one is the place.
---@param list any[]
---@param value any
function table.insert(list, value) end

---Takes a value out of a list and gives it: the last one, or that at the place.
---@param list any[]
---@param place? integer
---@return any
function table.remove(list, place) end

---Sorts a list. before(a, b) says whether a comes first.
---@param list any[]
---@param before? function
function table.sort(list, before) end

---The texts of a list as one text.
---@param list string[]
---@param between? string
---@return string
function table.concat(list, between) end

---The items of a list as single values.
---@param list any[]
function table.unpack(list) end
