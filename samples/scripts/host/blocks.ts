// What Tests.cs asks of version 2: the calls of the author, with whatever a wrong script could give.
import { changeView, pay as pays, facts, group, has, hideView, hostVersion, openScreen, showView, track, type Fact, type Happening, type Part } from "game"

const heard: string[] = []
// Named here, so that no build warns of version 1.
export const newer = (): string => ["showView", "changeView", "hideView", "facts", "group", "openScreen", "track"].filter(one => has(one)).join()
export function used(id: string, text: string): void { heard.push(id + "=" + text); if (id === "again") changeView([{ kind: "text", id: "said", text: "again" }]) }
export function touched(): void { heard.push("touched") }
let state = ""
export function paid(): string { return state }
export function happened(what: Happening): void { heard.push(`${what.name} ${what.value} ${what.text}`) }
export function what(): string { return heard.splice(0).join("; ") }
export function tries(text: string): string {
  const at = text.indexOf(" "), name = at < 0 ? text : text.slice(0, at), rest = at < 0 ? "" : text.slice(at + 1)
  try {
    if (name === "show") showView(JSON.parse(rest) as Part[])
    else if (name === "change") changeView(JSON.parse(rest) as Part[])
    else if (name === "hide") hideView()
    else if (name === "pay") { state = "waits"; try { pays(Number(rest)); state = "ok" } catch (e) { state = (e as Error).message } return state }
    else if (name === "has") return String(has(rest))
    else if (name === "version") return String(hostVersion())
    else if (name === "facts") { const f = facts(); return `${f.language} ${f.days}` }
    else if (name === "group") return String(group(rest, 4))
    else if (name === "open") return String(openScreen(rest, "a"))
    else if (name === "track") for (let i = 0; i < 40; i++) track("t", JSON.parse(rest) as Fact[])
    else if (name === "often") for (let i = 0; i < Number(rest); i++) changeView([{ kind: "bar", id: "bar", value: i / 100 }])
    return "ok"
  } catch (e) { return (e as Error).message }
}
