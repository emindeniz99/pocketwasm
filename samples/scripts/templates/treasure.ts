// Template: a window with a picture and a reward. It uses each group of the game's functions: a window, a reward that counts once, the server, and picture, sound and effect.
import { bought, facts, giveReward, has, level, loadPicture, playEffect, playSound, remote, request, save, saved, showWindow, type Item } from "game"

interface Settings extends Players { id: string; title: string; text: string; take: string; picture: string; sound: string; effect: string; items: Item[]; doubleWhen: string; tellServer: boolean }

/** The game calls it when the event begins. It ends when the window is closed. */
export async function start(settings: Settings): Promise<void> {
  // Whoever has opened it does not see it again.
  if (saved() === settings.id || !isFor(settings)) return
  // Without the picture there is still a window.
  const picture = settings.picture !== "" && await loadPicture(settings.picture) ? settings.picture : null
  const answer = await showWindow({ title: settings.title, text: settings.text, picture, buttons: [settings.take] })
  if (answer !== 0) return
  // False: this player had it before.
  const isNew = giveReward(settings.id, settings.items)
  save(settings.id)
  if (!isNew) return
  // The team can double the reward on its server, without a new event. It comes as a second one, so what the game gives at a time is the limit of each.
  const double = settings.doubleWhen !== "" && remote(settings.doubleWhen) === "on"
  if (double) giveReward(settings.id + "-double", settings.items)
  if (settings.sound !== "") playSound(settings.sound)
  if (settings.effect !== "") playEffect(settings.effect)
  if (!settings.tellServer) return
  const reply = await request("/events/taken", JSON.stringify({ id: settings.id, double }))
  if (reply.status !== 200) console.warn("the server did not hear of it:", reply.status)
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
