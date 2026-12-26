// Template: a window with a picture and a reward. It uses each group of the game's functions: a window, a reward that counts once, the server, and picture, sound and effect.
import { giveReward, loadPicture, playEffect, playSound, remote, request, showWindow, type Item } from "game"

interface Settings { id: string; title: string; text: string; take: string; picture: string; sound: string; effect: string; items: Item[]; doubleWhen: string; tellServer: boolean }

/** The game calls it when the event begins. It ends when the window is closed. */
export async function start(settings: Settings): Promise<void> {
  // Without the picture there is still a window.
  const picture = settings.picture !== "" && await loadPicture(settings.picture) ? settings.picture : null
  const answer = await showWindow({ title: settings.title, text: settings.text, picture, buttons: [settings.take] })
  if (answer !== 0) return
  // False: this player had it before.
  if (!giveReward(settings.id, settings.items)) return
  // The team can double the reward on its server, without a new event. It comes as a second one, so what the game gives at a time is the limit of each.
  const double = settings.doubleWhen !== "" && remote(settings.doubleWhen) === "on"
  if (double) giveReward(settings.id + "-double", settings.items)
  if (settings.sound !== "") playSound(settings.sound)
  if (settings.effect !== "") playEffect(settings.effect)
  if (!settings.tellServer) return
  const reply = await request("/events/taken", JSON.stringify({ id: settings.id, double }))
  if (reply.status !== 200) console.warn("the server did not hear of it:", reply.status)
}
