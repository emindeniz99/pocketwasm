// Template: a message with buttons, and a gift for the first button when there is one.
import { askNow, giveReward, level, save, saved, type Item } from "game"

interface Settings { text: string; buttons: string[]; gift: Item[]; once: boolean; minimumLevel: number }

/** The game calls it when the event begins. It gives the place of the button that the player touched, or null. */
export function start(settings: Settings): number | null {
  const today = String(Math.floor(Date.now() / 86400000)), hasGift = settings.gift.length > 0
  // Who has the gift of today is not asked again: a second yes would bring nothing.
  if (level() < settings.minimumLevel || settings.once && saved() !== null || !settings.once && hasGift && saved() === today) return null
  const answer = askNow(settings.text, settings.buttons)
  if (answer === null) return null
  // First given, then kept: a gift that the game refuses comes again the next time.
  // A message that comes each time gives once a day.
  if (answer === 0 && hasGift) giveReward(settings.once ? "gift" : "gift-" + today, settings.gift)
  // Whoever said no may think again today.
  save(answer === 0 && !settings.once ? today : "seen")
  return answer
}
