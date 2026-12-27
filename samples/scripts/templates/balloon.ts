// Template: once a day a thing flies over the scene. Whoever touches it gets a reward, and a second one for an ad. It needs a game with version 3 of the list; an older one shows nothing. Without ads, reminders or vibration it does the rest.
import { bought, facts, giveReward, has, level, move, nameOf, playSound, put, remind, save, saved, showAd, showWindow, takeAway, vibrate, type Item } from "game"

interface Settings extends Players { thing: string; from: string; to: string; seconds: number; items: Item[]; title: string; text: string; close: string; more: string; twice: string; sound: string; remind: string }

let settings: Settings | null = null

const today = (): number => Math.floor(Date.now() / 86400000)

/** The game calls it when the event begins. */
export async function start(given: Settings): Promise<void> {
  if (!["put", "move", "takeAway"].every(one => has(one)) || !isFor(given) || saved() === String(today())) return
  if (!await put("balloon", given.thing, given.from)) return
  settings = given
  move("balloon", given.to, given.seconds)
}

/** The game calls it when the player touches the thing. */
export async function used(id: string): Promise<void> {
  const s = settings
  if (id !== "balloon" || s === null) return
  settings = null
  const name = "balloon-" + today(), things = nameOf(s.items), say = (text: string): string => text.split("{things}").join(things)
  // The reward first: when the game ends here, the player has it, and only once.
  giveReward(name, s.items)
  save(String(today()))
  takeAway("balloon")
  if (has("vibrate")) vibrate("light")
  if (s.sound !== "") playSound(s.sound)
  if (s.remind !== "" && has("remind")) remind("tomorrow", s.remind, 86400)
  const buttons = s.more !== "" && has("showAd") ? [s.close, s.more] : [s.close]
  const answer = await showWindow({ title: s.title, text: say(s.text), picture: null, buttons })
  if (answer !== 1 || await showAd("balloon") !== "watched") return
  if (giveReward(name + "-ad", s.items)) await showWindow({ title: s.title, text: say(s.twice), picture: null, buttons: [s.close] })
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
