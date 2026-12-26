// Template: a message with buttons, and a gift for the first button when there is one.
import { askNow, giveItems, giveReward, level, save, saved, type Item } from "game"

interface Settings { text: string; buttons: string[]; gift: Item[]; once: boolean; minimumLevel: number }

/** The game calls it when the event begins. It gives the place of the button that the player touched, or null. */
export function start(settings: Settings): number | null {
  if (level() < settings.minimumLevel || settings.once && saved() !== null) return null
  const answer = askNow(settings.text, settings.buttons)
  if (answer === null) return null
  // First given, then kept: a gift that the game refuses comes again the next time.
  if (answer === 0 && settings.gift.length > 0) { if (settings.once) giveReward("gift", settings.gift); else giveItems(settings.gift) }
  save("seen")
  return answer
}
