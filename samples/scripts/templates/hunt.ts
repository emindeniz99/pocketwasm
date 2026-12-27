// Template: a treasure hunt over several days. Each day has one clue; the right place brings a find, the last one the treasure. The next clue comes with the next day of UTC.
import { bought, facts, giveReward, has, hideBadge, level, loadPicture, nameOf, playEffect, playSound, save, saved, showBadge, showWindow, type Item } from "game"

interface Clue { text: string; places: string[]; right: number }
interface Settings extends Players { title: string; picture: string; clues: Clue[]; find: Item[]; found: string; wrong: string; again: string; next: string; treasurePicture: string; treasure: Item[]; treasureText: string; close: string; sound: string; effect: string }
interface Kept { found: number; day: number }

const dayLength = 86400000
let settings: Settings
let open = false
let closed = false

const load = async (name: string): Promise<string | null> => name !== "" && await loadPicture(name) ? name : null

async function look(): Promise<void> {
  const text = saved(), all = settings.clues
  const kept: Kept = text === null ? { found: 0, day: 0 } : JSON.parse(text) as Kept
  if (open || kept.found >= all.length) return
  const now = Date.now(), today = Math.floor(now / dayLength)
  // A saved day after tomorrow counts as none: a clock was wrong once, and nobody waits a year for it.
  if (kept.day >= today && kept.day - today < 2) {
    // Found today. The next clue comes when the day of the last one is over.
    const left = (kept.day + 1) * dayLength - now
    showBadge(settings.next, Math.ceil(left / 1000))
    setTimeout(() => { hideBadge(); look() }, left)
    return
  }
  open = true
  if (closed) hideBadge()
  closed = false
  const clue = all[kept.found]!, title = `${settings.title} ${kept.found + 1} / ${all.length}`, picture = await load(settings.picture)
  let place = await showWindow({ title, text: clue.text, picture, buttons: clue.places })
  while (place !== null && place !== clue.right - 1) {
    if (await showWindow({ title, text: settings.wrong, picture: null, buttons: [settings.again] }) !== 0) { place = null; break }
    place = await showWindow({ title, text: clue.text, picture, buttons: clue.places })
  }
  open = false
  // Closed: a touch on the event, or the next start, asks again.
  if (place === null) { closed = true; showBadge(settings.title, null); return }
  const isLast = kept.found === all.length - 1, items = isLast ? settings.treasure : settings.find
  giveReward("clue-" + (kept.found + 1), items)
  const next: Kept = { found: kept.found + 1, day: today }
  save(JSON.stringify(next))
  if (settings.sound !== "") playSound(settings.sound)
  if (isLast && settings.effect !== "") playEffect(settings.effect)
  await showWindow({ title, text: (isLast ? settings.treasureText : settings.found).split("{things}").join(nameOf(items)), picture: isLast ? await load(settings.treasurePicture) : null, buttons: [settings.close] })
  if (!isLast) await look()
}

/** The game calls it when the player opens the game. */
export function start(from: Settings): void {
  settings = from
  // Said at once, and not on the day of that clue.
  from.clues.forEach((clue, i) => { if (clue.right > clue.places.length) throw new RangeError(`clue ${i + 1}: place ${clue.right} is the right one, and there are ${clue.places.length}`) })
  if (isFor(from)) look()
}

/** The game calls it when the player touches the event. */
export function touched(): void { look() }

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
