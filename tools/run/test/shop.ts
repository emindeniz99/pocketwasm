interface Player { name: string; level?: number }
type Price = number
function price(level: number): Price {
  console.log("level " + level)
  return level * 10
}
function breaks(name: string): string {
  let player: Player | null = null as any
  return player!.name + name
}
