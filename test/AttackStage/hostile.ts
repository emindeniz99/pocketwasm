// A careless or hostile event for Stage.cs: groups 7 and 8, what leaves the game and what stands in the scene. calls(name, json) calls a function and says what it gave; what() gives what came back, late answers too.
import { askForRating, has, loadPicture, move, play, put, remind, share, showAd, showView, takeAway, vibrate, type Part } from "game"

const heard: string[] = []
let mode = ""

export function what(): string { return heard.splice(0).join("; ") }
export function set(to: string): void { mode = to }

// A touch on a button or a thing. On it the event does what the mode says, so an ad or a share opens for a touch.
export function used(id: string, _text: string): void {
  heard.push("touched " + id)
  if (mode === "ad") showAd("slot").then(r => heard.push("ad=" + r))
  else if (mode === "ad-twice") { showAd("a").then(r => heard.push("ad1=" + r)); showAd("b").then(r => heard.push("ad2=" + r)) }
  else if (mode === "share") share("come play", null).then(r => heard.push("share=" + r))
  else if (mode === "rate-on-touch") askForRating()
}

// A view with one button, so the game can deliver a touch to it.
export function button(): void { showView([{ kind: "button", id: "go", text: "Go" }] as Part[]) }

// Loops that a studio fears: an ad, a share, a rating, a vibration asked in every frame.
export function adEveryFrame(): void { setInterval(() => { showAd("slot").then(r => heard.push("ad=" + r)) }, 0) }
export function rateEveryFrame(): void { setInterval(() => askForRating(), 0) }
export function vibrateEveryFrame(strong: boolean): void { setInterval(() => vibrate(strong ? "strong" : "light"), 0) }
export function remindMany(n: number): void { for (let i = 0; i < n; i++) try { remind("r" + i, "wake up", 3600) } catch (e) { heard.push((e as Error).message) } }

export function calls(name: string, json: string): string {
  const a = JSON.parse(json) as unknown[]
  try {
    if (name === "remind") return String(remind(a[0] as string, a[1] as string, a[2] as number))
    else if (name === "showAd") { showAd(a[0] as string).then(r => heard.push("ad=" + r)).catch(e => heard.push((e as Error).message)); return "ok" }
    else if (name === "share") { share(a[0] as string, a[1] as string | null).then(r => heard.push("share=" + r)).catch(e => heard.push((e as Error).message)); return "ok" }
    else if (name === "askForRating") askForRating()
    else if (name === "vibrate") vibrate(a[0] as "light" | "strong")
    else if (name === "put") { put(a[0] as string, a[1] as string, a[2] as string).then(r => heard.push("put=" + r)).catch(e => heard.push((e as Error).message)); return "ok" }
    else if (name === "move") move(a[0] as string, a[1] as string, a[2] as number)
    else if (name === "play") play(a[0] as string, a[1] as string)
    else if (name === "takeAway") takeAway(a[0] as string)
    else if (name === "loadPicture") { loadPicture(a[0] as string).catch(e => heard.push((e as Error).message)); return "ok" }
    else if (name === "has") return String(has(a[0] as string))
    else return "no " + name
    return "ok"
  } catch (e) { return (e as Error).message }
}

export function start(): void { }
