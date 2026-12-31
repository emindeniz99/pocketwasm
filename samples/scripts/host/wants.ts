// A script that wants what it may not have. Tests.cs calls tries("pay -1") and looks at the answer.
import { askNow, buy, coins, giveDrawn, giveItems, giveReward, hideOffer, loadPicture, nameOf, pay, playEffect, playerName, playSound, products, remote, request, save, saved, showOffer, showWindow, type Item } from "game"

let got = "", bad = ""
// A function with a Promise tells its mistake through it.
const no = (e: unknown): void => { bad = (e as Error).message }
export function mistake(): string { const r = bad; bad = ""; return r }
export function said(): string { return got }

const pairs = (all: string[]): Item[] => { const r: Item[] = []; for (let i = 0; i < all.length; i += 2) r.push({ kind: all[i + 1] as Item["kind"], count: Number(all[i]) }); return r }
function does(what: string, first: string, second: string, all: string[]): string {
  if (what === "pay") pay(first === "NaN" ? NaN : Number(first))
  else if (what === "give") giveItems(pairs(all))
  else if (what === "reward") return String(giveReward(first, [{ kind: "gem", count: 1 }]))
  // draw ID SHARES GEMS SHARES GEMS ..
  else if (what === "draw") return String(giveDrawn(first, pairs(all.slice(1)).map(p => ({ shares: p.count, items: [{ kind: "gem", count: Number(p.kind) }] }))))
  else if (what === "name") return nameOf(pairs(all))
  else if (what === "save") save("x".repeat(Number(first)))
  else if (what === "saved") return String(saved())
  else if (what === "remote") return String(remote(first))
  else if (what === "request") request(second === "" ? first : first + " " + second, null).then(r => { got = r.status + " " + r.text }).catch(no)
  else if (what === "window") showWindow({ title: "", text: first === "long" ? "x".repeat(1001) : "a", picture: first === "none" ? "none" : null, buttons: first === "buttons" ? ["1", "2", "3", "4", "5"] : ["OK"] }).then(n => { got = "window " + n }).catch(no)
  else if (what === "now") askNow("a", ["b"])
  else if (what === "offer") showOffer({ id: all[1] ?? "a", title: "b", price: Number(first), items: [] }, Number(all[2] ?? 5))
  else if (what === "hide") hideOffer(first)
  else if (what === "picture") loadPicture(first).catch(no)
  else if (what === "sound") playSound(first)
  else if (what === "effect") playEffect(first)
  else if (what === "buy") buy(second === "" ? first : first + " " + second).then(r => { got = r }).catch(no)
  else if (what === "products") products([first]).then(all => { got = all.map(p => p.title + " " + p.price).join() }).catch(no)
  else if (what === "many") { const [n, ...one] = all; for (let i = 0; i < Number(n); i++) does(one[0]!, one[1] ?? "", one[2] ?? "", one.slice(1)) }
  // Something that is there at once, and long work after each answer.
  else if (what === "works") { for (let i = 0; i < Number(first); i++) loadPicture("there").then(() => { let x = 0; for (let k = 0; k < 500000; k++) x = (x + k) % 7; got = String(Number(got) + 1 + x * 0) }).catch(no) }
  else return "coins " + coins()
  return "ok"
}
export function tries(text: string): string {
  const [what, ...all] = text.split(" ")
  try { return does(what!, all[0] ?? "", all[1] ?? "", all) } catch (e) { return (e as Error).message }
}
// What must not go home with a report: a message and a class that say who plays.
class Named extends Error { constructor() { super("Hello " + playerName()); this.name = playerName() } }
export function fails(how: string): void {
  if (how === "own") throw new Named()
  if (how === "refused") pay(5000)
  if (how === "later") loadPicture("there").then(() => { throw new RangeError("Hello " + playerName()) })
  if (how === "endless") for (;;) { }
  if (how === "asks") pay(5)
}
// What a server has to be able to do again.
export function chances(): string {
  let r = ""
  for (let i = 0; i < 3; i++) r += Math.random() + " "
  return r + Date.now()
}
