// Template: a wheel of fortune, one turn a day. The game draws the prize and gives it, never this script, and the window says the chance of each prize before the turn.
import { giveDrawn, level, loadPicture, nameOf, playEffect, playSound, save, saved, showWindow, type Item } from "game"

interface Prize { kind: Item["kind"]; count: number; shares: number }
interface Settings { title: string; text: string; line: string; turn: string; won: string; close: string; picture: string; sound: string; effect: string; prizes: Prize[]; minimumLevel: number }

const things = (prize: Prize): Item[] => [{ kind: prize.kind, count: prize.count }]

/** The game calls it when the player opens the game. */
export async function start(settings: Settings): Promise<void> {
  // Days of UTC, by the clock that the game gives: that of the server.
  const today = Math.floor(Date.now() / 86400000)
  if (level() < settings.minimumLevel || Number(saved() ?? 0) >= today) return
  let all = 0
  for (const prize of settings.prizes) all += prize.shares
  // Up to one place behind the point, so that a rare prize does not say 0 %.
  const chances = settings.prizes.map(prize => settings.line.split("{things}").join(nameOf(things(prize))).split("{chance}").join(String(Math.max(0.1, Math.round(prize.shares * 1000 / all) / 10)))).join("\n")
  const picture = settings.picture !== "" && await loadPicture(settings.picture) ? settings.picture : null
  if (await showWindow({ title: settings.title, text: settings.text.split("{chances}").join(chances), picture, buttons: [settings.turn] }) !== 0) return
  // Null: it was drawn today, and the game ended before it was noted here.
  const place = giveDrawn("day-" + today, settings.prizes.map(prize => ({ items: things(prize), shares: prize.shares })))
  save(String(today))
  if (place === null) return
  if (settings.sound !== "") playSound(settings.sound)
  if (settings.effect !== "") playEffect(settings.effect)
  await showWindow({ title: settings.title, text: settings.won.split("{things}").join(nameOf(things(settings.prizes[place]!))), picture, buttons: [settings.close] })
}
