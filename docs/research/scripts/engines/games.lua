-- The nine programs of bench/programs/games.js in Lua, line by line the same work with the same results. For Lua 5.1 to 5.5, LuaJIT and MoonSharp.
-- Prints a line before and after each program: who runs it takes the time between.
if io and io.stdout and io.stdout.setvbuf then io.stdout:setvbuf("no") end
local Vec = {}
Vec.__index = Vec
local function vec(x, y) return setmetatable({ x = x, y = y }, Vec) end
function Vec:add(o) return vec(self.x + o.x, self.y + o.y) end
function Vec:scale(k) return vec(self.x * k, self.y * k) end
function Vec:len2() return self.x * self.x + self.y * self.y end

local Entity = {}
Entity.__index = Entity
local function entity(id)
  return setmetatable({ id = id, hp = 100, alive = true, state = "idle", timer = 0, pos = vec(id, 0), vel = vec(1, 0.5) }, Entity)
end
function Entity:isReady() return self.alive and self.timer <= 0 end
function Entity:damage(n)
  self.hp = self.hp - n
  if self.hp <= 0 then self.hp = 100 return true end
  return false
end
function Entity:update(dt)
  if not self.alive then return end
  self.timer = self.timer - dt
  if self.state == "idle" then
    if self:isReady() then self.state = "move" self.timer = 0.5 end
  elseif self.state == "move" then
    self.pos.x = self.pos.x + self.vel.x * dt
    self.pos.y = self.pos.y + self.vel.y * dt
    if self.pos.x > 50 then self.vel.x = -self.vel.x elseif self.pos.x < 0 then self.vel.x = 1 end
    if self:isReady() then self.state = "attack" self.timer = 0.2 end
  else
    if self.target and self.target:damage(3) then self.target = nil end
    if self:isReady() then self.state = "idle" self.timer = 0.1 end
  end
end

local games = {}
local function add(name, n, f) games[#games + 1] = { name, n, f } end

add("entities", 400, function(n)
  local list = {}
  for i = 1, 20 do list[i] = entity(i) end
  for i = 1, 20 do list[i].target = list[i % 20 + 1] end
  for f = 1, n do
    for i = 1, #list do list[i]:update(0.016) end
  end
  return list[3].hp
end)

add("vectors", 5000, function(n)
  local p = vec(0, 0)
  local v = vec(1, 2)
  for i = 1, n do
    p = p:add(v:scale(0.016))
    if p:len2() > 100 then p = vec(0, 0) end
  end
  return p.x
end)

add("particles", 300, function(n)
  local x, y, vx, vy, on = {}, {}, {}, {}, {}
  for i = 1, 50 do x[i] = i y[i] = 0 vx[i] = 0.1 * i vy[i] = 1 on[i] = i % 5 ~= 0 end
  local count = 0
  for f = 1, n do
    for i = 1, 50 do
      if on[i] then
        vy[i] = vy[i] - 9.8 * 0.016
        x[i] = x[i] + vx[i] * 0.016
        y[i] = y[i] + vy[i] * 0.016
        if y[i] < 0 then y[i] = 0 vy[i] = 1 count = count + 1 end
      end
    end
  end
  return count
end)

add("path", 20, function(n)
  local W, H = 16, 16
  local wall = {}
  for y = 0, H - 1 do wall[y] = {} for x = 0, W - 1 do wall[y][x] = ((x + 1) * 7 + (y + 1) * 3) % 5 == 0 end end
  local dirs = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } }
  local steps
  for r = 1, n do
    local dist, queue, head = { [0] = 0 }, { { x = 0, y = 0 } }, 1
    steps = nil
    while head <= #queue do
      local c = queue[head]
      head = head + 1
      local d = dist[c.y * W + c.x]
      if c.x == W - 1 and c.y == H - 1 then steps = d break end
      for _, dir in ipairs(dirs) do
        local nx, ny = c.x + dir[1], c.y + dir[2]
        if nx >= 0 and nx < W and ny >= 0 and ny < H and not wall[ny][nx] then
          local k = ny * W + nx
          if dist[k] == nil then
            dist[k] = d + 1
            queue[#queue + 1] = { x = nx, y = ny }
          end
        end
      end
    end
  end
  return steps or 0
end)

add("events", 3000, function(n)
  local handlers = {}
  local function on(name, f) local l = handlers[name] if not l then l = {} handlers[name] = l end l[#l + 1] = f end
  local function emit(name, ...) local l = handlers[name] if not l then return end for i = 1, #l do l[i](...) end end
  local gold, log = 0, 0
  on("loot", function(who, amount) gold = gold + amount end)
  on("loot", function(who, amount) if amount > 5 then log = log + 1 end end)
  on("hit", function(who, amount) gold = gold - 1 end)
  for i = 1, n do
    emit("loot", "p1", i % 10)
    emit("hit", "p1", 1)
    emit("miss")
  end
  return gold + log
end)

add("inventory", 300, function(n)
  local total = 0
  for i = 1, n do
    local items = {}
    for k = 1, 10 do
      items[#items + 1] = { id = k, name = "item" .. k, count = k % 3, price = k * 10, rare = k % 4 == 0, tags = { "a", "b" } }
    end
    local worth, names = 0, {}
    for _, it in ipairs(items) do
      if it.count > 0 and (it.rare or it.price < 50) then
        worth = worth + it.count * it.price
        names[#names + 1] = it.name .. "x" .. it.count
      end
    end
    total = total + worth + #table.concat(names, ",")
  end
  return total
end)

add("results", 5000, function(n)
  local function split(v) return math.floor(v), v % 1 end
  local function clamp(v, lo, hi) lo = lo or 0 hi = hi or 1 if v < lo then return lo, true elseif v > hi then return hi, true end return v, false end
  local s = 0
  for i = 1, n do
    local a, b = split(i / 7)
    local c, cut = clamp(b, nil, 0.5)
    if cut then s = s + a else s = s + c end
  end
  return s
end)

add("behaviour", 2000, function(n)
  local world = { hungry = false, enemy = nil, hp = 10, t = 0 }
  local function sequence(...) local l = { ... } return function(w) for i = 1, #l do if not l[i](w) then return false end end return true end end
  local function selector(...) local l = { ... } return function(w) for i = 1, #l do if l[i](w) then return true end end return false end end
  local tree = selector(
    sequence(function(w) return w.enemy ~= nil end, function(w) w.enemy = nil w.hp = w.hp - 1 return true end),
    sequence(function(w) return w.hungry end, function(w) w.hungry = false return true end),
    function(w) w.t = w.t + 1 return true end)
  for i = 1, n do
    if i % 7 == 0 then world.enemy = world end
    if i % 5 == 0 then world.hungry = true end
    if world.hp <= 0 then world.hp = 10 end
    tree(world)
  end
  return world.t
end)

add("parse", 1000, function(n)
  local text = "hp=10;name=bob;speed=2.5"
  local c = 0
  for i = 1, n do
    local t = {}
    for k, v in text:gmatch("(%w+)=([^;]+)") do t[k] = tonumber(v) or v end
    if t.hp == 10 and t.name:sub(1, 1) == "b" then c = c + #t.name:upper() end
  end
  return c
end)

for _, one in ipairs(games) do
  for again = 1, 3 do
    print("go")
    print(one[1] .. " " .. string.format("%.0f", one[3](one[2]) * 1000))
  end
end
