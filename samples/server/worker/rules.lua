-- What a round is worth. The game runs this file for the player, and the server to check what a player says.
function reward(level, kills, seconds)
  assert(math.type(level) and math.type(kills) and math.type(seconds), "three numbers")
  assert(level >= 1 and level <= 50, "there is no such level")
  assert(kills >= 0 and kills <= 5 * level + 20, "so many are not in this level")
  assert(seconds >= 20, "nobody is so fast")
  local gold = kills * (10 + level // 5)
  if seconds < 90 then gold = gold * 1.5 end
  return math.floor(gold)
end
