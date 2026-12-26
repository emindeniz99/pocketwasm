// Template: a reward for each day that the player comes. After the last day it begins again; a day without a visit begins it again too, when the settings say so.
import { askNow, giveReward, save, saved, type Item } from "game"

interface Settings { rewards: Item[]; text: string; take: string; mustBeInRow: boolean }
interface Kept { count: number; day: number }

const fill = (text: string, by: { day: string; count: string; kind: string }): string => text.split("{day}").join(by.day).split("{count}").join(by.count).split("{kind}").join(by.kind)

/** The game calls it when the player opens the game. True: there was a reward. */
export function start(settings: Settings): boolean {
  // Days of UTC, by the clock that the game gives: that of the server.
  const today = Math.floor(Date.now() / 86400000), text = saved()
  const kept: Kept = text === null ? { count: 0, day: 0 } : JSON.parse(text) as Kept
  if (kept.day >= today) return false
  const count = settings.mustBeInRow && kept.day !== today - 1 ? 0 : kept.count
  const reward = settings.rewards[count % settings.rewards.length]!
  // The script stands still in this line until the player touches the button.
  const answer = askNow(fill(settings.text, { day: String(count + 1), count: String(reward.count), kind: reward.kind }), [settings.take])
  if (answer !== 0) return false
  // First given, then kept: one that the game refuses comes again the next time. The name of the day keeps it from coming twice when the game ends in between.
  giveReward("day-" + today, [reward])
  const next: Kept = { count: count + 1, day: today }
  save(JSON.stringify(next))
  return true
}
