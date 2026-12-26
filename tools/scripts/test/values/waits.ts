// Stands still in the middle of a call until the game answers. JZ only: a script of scriptc cannot be called while it waits.
import { now } from "game"

let kept: string[] = []
export function asks(): string { const a = now("first"); kept.push(a); const b = now("second"); return a + b }
export async function asksLater(): Promise<void> { await null; kept.push(now("third")); throw new RangeError("after " + kept.length) }
export function fails(): void { throw new TypeError("no " + now("fails")) }
export function asksWhile(): string { try { return now("inside") } catch (e) { return "caught " + (e instanceof Error ? e.message.slice(0, 27) : "") } }
export function twice(): string { return asksWhile() + asksWhile() }
export function ticks(): void { setInterval(() => { kept.push("t") }, 100) }
export function works(n: number): number { const all: string[] = []; for (let i = 0; i < n; i++) all.push("some text " + i); return all.length }
export function endless(): number { now("before"); for (let n = 0; ; n++) if (n < 0) return n }
export function state(): string { const r = kept.join(); kept = []; return r }
// The top runs when the game has given the script its clock, and what goes wrong there ends the script.
if (Date.now() < 0) for (;;) { }
