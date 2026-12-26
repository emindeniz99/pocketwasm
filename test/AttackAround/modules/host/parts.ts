// A view with each kind of part, for DemoGame, and a script that is never content with it.
import { changeView, showView, track, type Happening, type Part } from "game"

let last = ""
export function used(id: string, text: string): void { last = id + "=" + text; if (id === "more") changeView([{ kind: "gone", id: "t" }]) }
export function happened(what: Happening): void { last = what.name + " " + what.value }
export function start(): void {}
export function heard(): string { return last }
export function shows(): void {
  showView([
    { kind: "scroll", id: "s" }, { kind: "text", in: "s", text: "Hello", style: "nobody knows it", move: "backwards" },
    { kind: "tabs", id: "t", value: 7 }, { kind: "column", id: "a", in: "t", text: "One" }, { kind: "column", id: "b", in: "t", text: "Two" }, { kind: "tabs", id: "none" },
    { kind: "field", id: "f", in: "b", text: "x" }, { kind: "row", id: "r" }, { kind: "bar", in: "r", value: 1e300, share: -5 }, { kind: "bar", in: "r", value: -3, share: 1e300 },
    { kind: "clock", value: 1e300 }, { kind: "row" }, { kind: "button", id: "more", text: "More" },
  ])
}
// As much as one frame takes, again and again.
export function greedy(): string {
  const many: Part[] = Array.from({ length: 60 }, (_, i) => ({ kind: "text", id: "p" + i, text: "x".repeat(160) }))
  try { for (;;) showView(many) } catch (e) { return (e as Error).message }
}
export function long(): string { try { showView(Array.from({ length: 200000 }, (): Part => ({ kind: "row" }))); return "ok" } catch (e) { return (e as Error).message } }
export function counts(): void { for (let i = 0; i < 1000; i++) track("a", []) }
