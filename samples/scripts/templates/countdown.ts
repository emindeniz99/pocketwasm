// Template: a clock on the button of an event until a moment, the same moment for all players.
import { hideBadge, showBadge } from "game"

interface Settings { text: string; until: string; now: string; minutesAfter: number }

// "2027-01-01T18:00:00Z". Not Date.parse: JZ reads only the day with it.
const moment = (text: string): number => {
  const [year, month, day, hour, minute, second] = text.split(/[-T:Z]/).map(Number)
  return Date.UTC(year!, month! - 1, day!, hour!, minute!, second!)
}

/** The game calls it when the event begins. False: the moment is long over. */
export function start(settings: Settings): boolean {
  const until = moment(settings.until)
  const secondsLeft = Math.ceil((until - Date.now()) / 1000)
  if (secondsLeft <= -settings.minutesAfter * 60) return false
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
