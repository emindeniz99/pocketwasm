// Template: a clock on the button of an event until a moment, the same moment for all players.
import { bought, facts, has, hideBadge, level, saved, showBadge } from "game"

interface Settings extends Players { text: string; until: string; now: string; minutesAfter: number }

// "2027-01-01T18:00:00Z". Not Date.parse: JZ reads only the day with it.
const moment = (text: string): number => {
  const [year, month, day, hour, minute, second] = text.split(/[-T:Z]/).map(Number)
  return Date.UTC(year!, month! - 1, day!, hour!, minute!, second!)
}

/** The game calls it when the event begins. False: the moment is long over. */
export function start(settings: Settings): boolean {
  const until = moment(settings.until)
  const secondsLeft = Math.ceil((until - Date.now()) / 1000)
  if (secondsLeft <= -settings.minutesAfter * 60 || !isFor(settings)) return false
  const begins = (): void => {
    showBadge(settings.now, null)
    setTimeout(hideBadge, settings.minutesAfter * 60000 + Math.min(0, secondsLeft) * 1000)
  }
  if (secondsLeft <= 0) { begins(); return true }
  // The game counts down by itself; the script only says when it is over.
  showBadge(settings.text, secondsLeft)
  setTimeout(begins, secondsLeft * 1000)
  return true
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
