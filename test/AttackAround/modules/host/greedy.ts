// A script that wants more than its share: it is asked for one thing at a time, and says how often it got it.
import { ask, bought, giveItems, giveReward, hideOffer, loadPicture, pay, products, save, saved, showBadge, showOffer, showWindow, type Item } from "game"

let sum = 0, answers = 0, said = ""
const spin = (n: number): void => { let x = 0; for (let i = 0; i < n; i++) x = (x + i) % 7; sum += x }
const gem: Item = { kind: "gem", count: 1 }

function once(what: string, i: number): void {
  if (what === "save") save("x")
  else if (what === "saved") saved()
  else if (what === "sell") pay(0)
  else if (what === "badge") showBadge("a", 5)
  else if (what === "offer") showOffer({ id: "a", title: "b", price: 1, items: [gem] }, 5)
  else if (what === "products") products(["a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m", "n", "o", "p", "q", "r", "s", "t"]).then(() => { answers++ })
  else if (what === "picture") loadPicture("p" + i).then(() => { answers++ })
}
/** Does it n times, or until something says no. */
export function many(what: string, n: number): number {
  let i = 0
  try { for (; i < n; i++) once(what, i) } catch (e) { said = (e as Error).message }
  return i
}
/** Asks n times for something that is there at once, and works long after each answer. */
export function works(n: number, long: number): void { for (let i = 0; i < n; i++) loadPicture("there").then(() => { spin(long); answers++ }) }
export function picture(name: string): void { loadPicture(name).then(() => { answers++ }) }
export function reward(id: string): string { try { return String(giveReward(id, [gem])) } catch (e) { return (e as Error).message } }
export function give(count: number, times: number): string { try { giveItems(Array.from({ length: times }, () => ({ kind: "gem", count }) as Item)); return "ok" } catch (e) { return (e as Error).message } }
export function offer(price: number, seconds: number): string { try { showOffer({ id: "chest", title: "Chest", price, items: [gem] }, seconds); return "ok" } catch (e) { return (e as Error).message } }
export function hide(id: string): void { hideOffer(id) }
export function buys(price: number): string { try { pay(price); return bought().join() } catch (e) { return (e as Error).message } }
export function window(text: string): string { said = ""; showWindow({ title: "", text, picture: null, buttons: ["OK"] }).then(n => { said += text + n }).catch(e => { said += (e as Error).message }); return "ok" }
export function asks(): void { ask("?", ["a"]).then(() => { answers++ }) }
export function answered(): number { return answers }
export function words(): string { return said }
export function start(): void { }
