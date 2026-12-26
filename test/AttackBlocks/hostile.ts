// A script for Blocks.cs, careless or hostile as the test wants. does(JSON) calls functions of the game and says what they gave or why they refused.
import { ask, bought, remind, share, showAd, vibrate, put, takeAway, buy, changeView, coins, facts, giveDrawn, giveItems, giveReward, group, has, hideOffer, hideView, loadPicture, nameOf, openScreen, pay, playEffect, playerName, playSound, products, remote, request, save, showBadge, showOffer, showView, showWindow, track, type Choice, type Fact, type Happening, type Item, type Offer, type Part, type WindowContent } from "game"

const heard: string[] = []
let mode = "", last: Part[] = []

export function set(to: string): void { mode = to }
export function what(): string { return heard.splice(0).join("; ") }

const wares = (): Part[] => [{ kind: "text", text: "Five gems" }, { kind: "button", id: "go", text: "Buy", price: 100 }]

/** What many scripts do: a button buys, and the window goes. */
export function used(id: string, text: string): void {
  heard.push(id + "=" + text)
  if (mode === "shop" && id === "go") { pay(100); giveItems([{ kind: "gem", count: 5 }]); hideView() }
  // The first touch says look at it, and only then the button costs something.
  else if (mode === "look" && id === "go") { mode = "shop"; changeView([{ kind: "button", id: "go", text: "Buy", price: 100 }]) }
  else if (mode === "again" && id === "close") showView(last)
  else if (mode === "echo" && id === "f") changeView([{ kind: "text", id: "said", text: "You wrote " + text }])
  else if (mode === "fails") throw new Error("nobody thought of this")
}
export function happened(what: Happening): void { heard.push(what.name + " " + what.value) }

export function shop(): void { mode = "shop"; showView(wares()) }
export function look(): void { mode = "look"; showView([{ kind: "button", id: "go", text: "Look" }]) }
export function open(parts: string): void { last = JSON.parse(parts) as Part[]; showView(last) }

/** Asks the store again and again until the player gives up. */
export async function begs(): Promise<void> { while (await buy("gems.large") !== "bought") heard.push("again") }
/** In each frame: to the shop. */
export function drags(): void { setInterval(() => { openScreen("shop", "gems") }, 0) }

// A function with a Promise tells its mistake through it.
let refusal = ""
const no = (e: unknown): void => { refusal = (e as Error).message }
export function late(): string { const r = refusal; refusal = ""; return r }

export function calls(name: string, json: string): string {
  const a = JSON.parse(json) as unknown[]
  try {
    if (name === "showView") showView(a[0] as Part[])
    else if (name === "changeView") changeView(a[0] as Part[])
    else if (name === "hideView") hideView()
    else if (name === "has") return String(has(a[0] as string))
    else if (name === "group") return String(group(a[0] as string, a[1] as number))
    else if (name === "openScreen") return String(openScreen(a[0] as string, a[1] as string | null))
    else if (name === "track") track(a[0] as string, a[1] as Fact[])
    else if (name === "pay") pay(a[0] as number)
    else if (name === "giveItems") giveItems(a[0] as Item[])
    else if (name === "giveReward") return String(giveReward(a[0] as string, a[1] as Item[]))
    else if (name === "buy") buy(a[0] as string).then(r => { heard.push(r) }).catch(e => { heard.push((e as Error).message) })
    else if (name === "giveDrawn") giveDrawn(a[0] as string, a[1] as Choice[])
    else if (name === "nameOf") nameOf(a[0] as Item[])
    else if (name === "showOffer") showOffer(a[0] as Offer, a[1] as number)
    else if (name === "hideOffer") hideOffer(a[0] as string)
    else if (name === "showBadge") showBadge(a[0] as string, null)
    else if (name === "save") save(a[0] as string)
    else if (name === "remote") remote(a[0] as string)
    else if (name === "playSound") playSound(a[0] as string)
    else if (name === "playEffect") playEffect(a[0] as string)
    else if (name === "ask") ask(a[0] as string, a[1] as string[]).catch(no)
    else if (name === "showWindow") showWindow(a[0] as WindowContent).catch(no)
    else if (name === "request") request(a[0] as string, a[1] as string | null).catch(no)
    else if (name === "loadPicture") loadPicture(a[0] as string).catch(no)
    else if (name === "remind") return String(remind(a[0] as string, a[1] as string, a[2] as number))
    else if (name === "vibrate") vibrate(a[0] as "light")
    else if (name === "takeAway") takeAway(a[0] as string)
    else if (name === "put") put(a[0] as string, a[1] as string, a[2] as string).catch(no)
    else if (name === "showAd") showAd(a[0] as string).catch(no)
    else if (name === "share") share(a[0] as string, a[1] as string | null).catch(no)
    else if (name === "products") products(a[0] as string[]).catch(no)
    else return "no " + name
    return "ok"
  } catch (e) { return (e as Error).message }
}
/** 40 numbers below 100, which stay the same for a player. */
export function marks(): string { const r: number[] = []; for (let i = 0; i < 40; i++) r.push(group("m" + i, 100)); return r.join() }
/** As many wrong views as a frame has steps for, each with one long text. */
export function floods(letters: number): number {
  const parts: Part[] = [{ kind: "text", text: "x".repeat(letters) }]
  let n = 0
  for (; n < 100000; n++) try { showView(parts) } catch (e) { if (n < 0) heard.push((e as Error).message) }
  return n
}
export function counted(): number { return coins() + bought().length }
/** What a field has, with the name of the player, into the statistics and to the server. */
export function tells(text: string): void { track("said", [{ name: "who", text: playerName() }, { name: "text", text }]); request("/events/said", playerName() + facts().country + text).catch(() => { }) }
