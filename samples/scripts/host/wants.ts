// A script that wants what it may not have. Tests.cs calls tries("pay -1") and looks at the answer.
import { askNow, buy, coins, giveItems, giveReward, loadPicture, pay, playEffect, playSound, products, remote, request, save, saved, showOffer, showWindow, type Item } from "game"

let got = "", bad = ""
// A function with a Promise tells its mistake through it.
const no = (e: unknown): void => { bad = (e as Error).message }
export function mistake(): string { const r = bad; bad = ""; return r }
export function said(): string { return got }

function does(what: string, first: string, second: string): string {
  if (what === "pay") pay(first === "NaN" ? NaN : Number(first))
  else if (what === "give") giveItems([{ kind: second as Item["kind"], count: Number(first) }])
  else if (what === "reward") return String(giveReward(first, [{ kind: "gem", count: 1 }]))
  else if (what === "save") save("x".repeat(Number(first)))
  else if (what === "saved") return String(saved())
  else if (what === "remote") return String(remote(first))
  else if (what === "request") request(second === "" ? first : first + " " + second, null).then(r => { got = r.status + " " + r.text }).catch(no)
  else if (what === "window") showWindow({ title: "", text: first === "long" ? "x".repeat(1001) : "a", picture: first === "none" ? "none" : null, buttons: first === "buttons" ? ["1", "2", "3", "4", "5"] : ["OK"] }).then(n => { got = "window " + n }).catch(no)
  else if (what === "now") askNow("a", ["b"])
  else if (what === "offer") showOffer({ id: "a", title: "b", price: Number(first), items: [] }, 5)
  else if (what === "picture") loadPicture(first).catch(no)
  else if (what === "sound") playSound(first)
  else if (what === "effect") playEffect(first)
  else if (what === "buy") buy(second === "" ? first : first + " " + second).then(r => { got = r }).catch(no)
  else if (what === "products") products([first]).then(all => { got = all.map(p => p.title + " " + p.price).join() }).catch(no)
  else return "coins " + coins()
  return "ok"
}
export function tries(text: string): string {
  const [what, first, second] = text.split(" ")
  try { return does(what!, first ?? "", second ?? "") } catch (e) { return (e as Error).message }
}
