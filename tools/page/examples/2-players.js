// Different players
function offer(player) {
  if (!player.hasBought) return 'first chest, 50 gems for 1 coin'
  if (player.days > 30) return 'thank you, 3 keys'
  if (player.level >= 20) return 'dragon armour, 900 coins'
  return 'potion, 40 coins'
}

const players = [
  { name: 'Ada', level: 7, days: 2, hasBought: false },
  { name: 'Bo', level: 24, days: 12, hasBought: true },
  { name: 'Cem', level: 31, days: 90, hasBought: true },
]
for (const player of players) {
  console.log(`${player.name}: ${offer(player)}`)
}
