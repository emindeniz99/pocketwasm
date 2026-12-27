// Template: a reward for each day that the player comes. After the last day it begins again; two days without a visit begin it again too, when the settings say so.
import { giveReward, loadPicture, nameOf, playSound, save, saved, showWindow, type Item } from "game"

interface Settings { title: string; picture: string; sound: string; rewards: Item[]; text: string; take: string; mustBeInRow: boolean }
interface Kept { count: number; day: number }

/** The game calls it when the player opens the game. */
export async function start(settings: Settings): Promise<void> {
  // Days of UTC, by the clock that the game gives: that of the server.
  const today = Math.floor(Date.now() / 86400000), text = saved()
  const kept: Kept = text === null ? { count: 0, day: 0 } : JSON.parse(text) as Kept
  if (kept.day >= today) return
  // One day of UTC may be missing: who comes late one evening and later the next one, far from Greenwich, came on each day of their own.
  const count = settings.mustBeInRow && today - kept.day > 2 ? 0 : kept.count, all = settings.rewards.length, place = count % all
  const reward = settings.rewards[place]!, picture = settings.picture !== "" && await loadPicture(settings.picture) ? settings.picture : null
  const says = settings.text.split("{day}").join(String(place + 1)).split("{days}").join(String(all)).split("{things}").join(nameOf([reward]))
  if (await showWindow({ title: settings.title, text: says, picture, buttons: [settings.take] }) !== 0) return
  // First given, then kept: one that the game refuses comes again the next time. The name of the day keeps it from coming twice when the game ends in between.
  giveReward("day-" + today, [reward])
  const next: Kept = { count: count + 1, day: today }
  save(JSON.stringify(next))
  if (settings.sound !== "") playSound(settings.sound)
}
