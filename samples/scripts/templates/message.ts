// Template: a message with buttons, and a gift for the first button when there is one.
import { askNow, bought, facts, giveReward, has, level, save, saved, type Item } from "game"

interface Settings extends Players { text: string; buttons: string[]; gift: Item[]; once: boolean }

/** The game calls it when the event begins. It gives the place of the button that the player touched, or null. */
export function start(settings: Settings): number | null {
  const today = String(Math.floor(Date.now() / 86400000)), hasGift = settings.gift.length > 0
  // Who has the gift of today is not asked again: a second yes would bring nothing.
  if (!isFor(settings) || settings.once && saved() !== null || !settings.once && hasGift && saved() === today) return null
  const answer = askNow(settings.text, settings.buttons)
  if (answer === null) return null
  // First given, then kept: a gift that the game refuses comes again the next time.
  // A message that comes each time gives once a day.
  if (answer === 0 && hasGift) giveReward(settings.once ? "gift" : "gift-" + today, settings.gift)
  // Whoever said no may think again today.
  save(answer === 0 && !settings.once ? today : "seen")
  return answer
}

// ---- Who gets the event. This part is the same in each template.
interface Players { minimumLevel?: number; minimumDays?: number; buyers?: "everybody" | "buyers" | "others"; countries?: string[] }

/** Whoever has begun the event goes on, also after a first purchase. */
function isFor(players: Players): boolean {
  const { minimumLevel = 0, minimumDays = 0, buyers = "everybody", countries = [] } = players
  if (level() < minimumLevel) return false
  const everywhere = minimumDays === 0 && countries.length === 0
  if (everywhere && buyers === "everybody" || saved() !== null) return true
  if (buyers !== "everybody" && (bought().length > 0) !== (buyers === "buyers")) return false
  if (everywhere) return true
  // A game of version 1 knows neither days nor countries.
  if (!has("facts")) return false
  const { country, days } = facts()
  return days >= minimumDays && (countries.length === 0 || countries.includes(country))
}
