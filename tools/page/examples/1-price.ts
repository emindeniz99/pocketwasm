// A price for a player
// "game" is an object of the game, written in C#.
function price(level: number): number {
  const full = 100
  return level < 10 ? full / 2 : full
}

console.log(`${game.player} has level ${game.level}`)

// The last value is the result.
price(game.level)
