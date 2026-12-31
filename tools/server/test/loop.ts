// An event for the tests: it ends, never ends, or fills its memory, as the test says.
import { coins } from "game"

const kept: string[] = []

export function visit(what: string): string {
  if (what === "forever") for (;;) kept.length = 0
  if (what === "fills") for (;;) kept.push("0123456789".repeat(1000))
  if (what === "waits") { setTimeout(() => { console.log(`${new Date().toISOString()} 😀 ${Math.random()}`) }, 90000); return "later" }
  if (what === "prints") for (;;) console.log("0123456789".repeat(100))
  return `${coins()} ${Math.random()} ${0.1 + 0.2} ${new Date().toISOString()}`
}
