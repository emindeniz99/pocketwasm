// A daily gift that grows with each day in a row. It has no promises, so both compilers take it.
import { askThen, bought, coins, giveItems, playerName, type Item } from "game"

interface Visit { day: number; open: boolean }
const visits: Visit[] = []

function gift(day: number): Item[] {
  const items: Item[] = [{ kind: "gold", count: 10 * day }]
  if (day % 7 === 0) items.push({ kind: "gem", count: 5 })
  return items
}

/** The game calls it once a day with the days in a row. It gives how much gold is waiting. */
export function visit(day: number): number {
  if (day < 1) throw new RangeError(`there is no day ${day}`)
  const now: Visit = { day, open: true }
  visits.push(now)
  const things = gift(day)
  askThen(`Welcome back 🎁 ${playerName()}! Day ${day}: ${things.map(i => `${i.count} ${i.kind}`).join(" + ")}`, ["Take", "Double for 5 coins"], button => {
    now.open = false
    if (button === null) return
    const double = button === 1 && coins() >= 5
    giveItems(things.map(i => ({ kind: i.kind, count: double ? i.count * 2 : i.count })))
  })
  return visits.filter(v => v.open).reduce((sum, v) => sum + 10 * v.day, 0)
}

export function history(): { days: number[]; bought: number } {
  return { days: visits.map(v => v.day), bought: bought().length }
}
