// Template: win so many levels while the event runs, and get a reward. It hears of each level from the game and shows how far the player is. A game without a view, or one that does not tell of levels, shows nothing.
import { bought, changeView, facts, giveReward, group, has, hideBadge, hideView, level, loadPicture, nameOf, openScreen, playEffect, save, saved, showBadge, showView, showWindow, track, type Happening, type Item, type Part } from "game"

interface Settings extends Players { id: string; title: string; second: string; text: string; levels: number; until: string; play: string; badge: string; done: string; close: string; picture: string; items: Item[] }

let settings: Settings | null = null, won = 0, isOpen = false, picture = ""

const needed = (): boolean => ["showView", "changeView", "hideView", "facts", "group", "openScreen", "track"].every(one => has(one)) && has("happened.levelWon")
// "2027-01-01T18:00:00Z". Not Date.parse: JZ reads only the day with it.
const left = (s: Settings): number => {
  const [year, month, day, hour, minute, second] = s.until.split(/[-T:Z]/).map(Number)
  return Math.max(0, Math.ceil((Date.UTC(year!, month! - 1, day!, hour!, minute!, second!) - Date.now()) / 1000))
}
const progress = (s: Settings): Part[] => [
  { kind: "bar", id: "bar", value: won / s.levels },
  { kind: "text", id: "count", text: `${won} / ${s.levels}`, style: "small" },
]

function open(s: Settings): void {
  isOpen = true
  const half = group(s.id, 2)
  showView([
    { kind: "text", text: half === 0 ? s.title : s.second, style: "title", move: "fade" },
    ...(picture === "" ? [] : [{ kind: "picture", picture } as Part]),
    { kind: "text", text: s.text.split("{levels}").join(String(s.levels)).split("{things}").join(nameOf(s.items)) },
    ...progress(s),
    { kind: "row", id: "low" },
    { kind: "clock", in: "low", value: left(s), style: "quiet" },
    { kind: "button", id: "play", in: "low", text: s.play, style: "main", share: 2 },
  ])
}

/** The game calls it when the player opens the game. */
export async function start(given: Settings): Promise<void> {
  if (!needed() || left(given) === 0 || saved() === "done" || !isFor(given)) return
  settings = given
  won = Number(saved() ?? 0)
  if (given.picture !== "" && await loadPicture(given.picture)) picture = given.picture
  setTimeout(end, left(given) * 1000)
  showBadge(given.badge, left(given))
  if (saved() === null) { save("0"); track("begin", [{ name: "group", number: group(given.id, 2) }]) }
  open(given)
}

function end(): void {
  if (settings === null) return
  settings = null
  hideBadge()
  if (isOpen) hideView()
  isOpen = false
}

/** The game calls it when the player touches the badge. */
export function touched(): void { if (settings !== null && !isOpen) open(settings) }

/** The game calls it when the player touches a part of the view. */
export function used(id: string): void {
  if (id === "close") isOpen = false
  if (id === "play" && openScreen("levels", null)) { hideView(); isOpen = false }
}

/** The game calls it when something happens in it. */
export function happened(what: Happening): void {
  const s = settings
  if (s === null || what.name !== "levelWon") return
  won++
  if (won < s.levels) {
    save(String(won))
    if (isOpen) changeView(progress(s))
    return
  }
  // The reward first: when the game ends here, the next start gives it, and only once.
  giveReward(s.id, s.items)
  save("done")
  end()
  playEffect("sparkle")
  track("done", [{ name: "group", number: group(s.id, 2) }, { name: "days", number: facts().days }])
  showWindow({ title: s.title, text: s.done.split("{things}").join(nameOf(s.items)), picture: picture === "" ? null : picture, buttons: [s.close] })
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
