// Template: a few questions with buttons, and thanks for the answers. Who closes it goes on with the same question the next time. The answers go to the game's server.
import { giveReward, level, loadPicture, request, save, saved, showWindow, type Item } from "game"

interface Question { text: string; answers: string[] }
interface Settings { id: string; title: string; text: string; begin: string; picture: string; questions: Question[]; thanks: string; close: string; gift: Item[]; minimumLevel: number }
interface Kept { answers: number[]; sent: boolean }

/** The game calls it when the player opens the game. */
export async function start(settings: Settings): Promise<void> {
  const text = saved()
  const kept: Kept = text === null ? { answers: [], sent: false } : JSON.parse(text) as Kept
  if (kept.sent) return
  const all = settings.questions
  if (kept.answers.length < all.length) {
    if (level() < settings.minimumLevel) return
    const picture = settings.picture !== "" && await loadPicture(settings.picture) ? settings.picture : null
    if (kept.answers.length === 0 && await showWindow({ title: settings.title, text: settings.text, picture, buttons: [settings.begin] }) !== 0) return
    while (kept.answers.length < all.length) {
      const place = kept.answers.length, question = all[place]!
      const answer = await showWindow({ title: `${place + 1} / ${all.length}`, text: question.text, picture: null, buttons: question.answers })
      if (answer === null) return
      kept.answers.push(answer)
      save(JSON.stringify(kept))
    }
    if (settings.gift.length > 0) giveReward("thanks", settings.gift)
    await showWindow({ title: settings.title, text: settings.thanks, picture, buttons: [settings.close] })
  }
  // The end of the last window can come later than the gift.
  else if (settings.gift.length > 0) giveReward("thanks", settings.gift)
  // Without a network they go the next time.
  const reply = await request("/events/answers", JSON.stringify({ id: settings.id, answers: kept.answers }))
  if (reply.status !== 200) { console.warn("the server did not take the answers:", reply.status); return }
  kept.sent = true
  save(JSON.stringify(kept))
}
