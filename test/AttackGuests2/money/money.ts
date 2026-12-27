// An event that wants money with every number there is. tries(what, id, json) says what the game said.
import { giveReward, giveDrawn, pay, request, showOffer, coins, type Item } from "game"

let got = ""
export function said(): string { return got }
const numbers: Record<string, number> = { nan: NaN, inf: Infinity, "-inf": -Infinity, "2^63": 9223372036854775808, "1e308": 1e308, "-0": -0, "2^32+5": 4294967301 }
const number = (text: string): number => numbers[text] ?? Number(text)
export function tries(what: string, id: string, text: string): string {
  try {
    if (what === "reward") return String(giveReward(id, JSON.parse(text) as Item[]))
    if (what === "count") return String(giveReward(id, [{ kind: "gem", count: number(text) }]))
    if (what === "pay") { pay(number(text)); return "ok" }
    if (what === "offer") { showOffer({ id: "a", title: "b", price: number(text), items: [] }, 5); return "ok" }
    if (what === "draw") return String(giveDrawn(id, [{ shares: number(text), items: [{ kind: "gem", count: 1 }] }]))
    if (what === "many") { let n = 0; for (let i = 0; i < Number(text); i++) { try { if (giveReward(id + i, [{ kind: "gem", count: 100 }])) n++ } catch (e) { got = (e as Error).message } } return n + " given: " + got }
    // As an event would do it whose server says what the player has won.
    if (what === "server") { request("/events/won", id).then(r => { if (r.status === 200) giveReward(id, JSON.parse(r.text) as Item[]) }).catch(e => { got = (e as Error).message }); return "asked" }
    return "coins " + coins()
  } catch (e) { return (e as Error).message }
}
