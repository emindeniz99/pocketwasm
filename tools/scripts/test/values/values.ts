// Sends each kind of value from C# into the script, on to a function of the game, back, and back to C#.
import { bytes, later, list, maybe, maybeNumber, nothing, number, text, thing, truth, type Thing } from "game"

let kept: string[] = []
let count = 0
export function sendNumber(x: number): number { return number(x) }
export function sendText(x: string): string { return text(x) }
export function sendTruth(x: boolean): boolean { return truth(x) }
export function sendMaybe(x: string | null): string | null { return maybe(x) }
export function sendMaybeNumber(x?: number): number | null { return maybeNumber(x) }
export function sendBytes(x: Uint8Array): Uint8Array { const r = new Uint8Array(x.length); for (let i = 0; i < x.length; i++) r[i] = x[i]! ^ 255; return bytes(r) }
export function part(x: Uint8Array): Uint8Array { return bytes(x.subarray(1, 3)) }
export function sendThing(x: Thing): Thing { x.list.push(x.list.length); return thing({ name: x.name + "!", list: x.list, inner: { on: !x.inner.on } }) }
export function sendList(x: string[]): string[] { return list(x.map(s => s + s)) }
export function lengths(x: string): number { return x.length }
export function slice(x: string): string { return x.slice(3, 40) }
export function add(a: number, b: number, c: number): string { return `${a}|${b}|${c}` }
export function nothingAtAll(): void { nothing() }
export function fails(): number { throw new RangeError("größer als 3") }
export function catches(): string { try { nothing(); return "no error" } catch (e) { return e instanceof Error ? "caught " + e.message : "?" } }
export function passes(): void { nothing() }
export function waits(): void { later("first", t => { kept.push(t === null ? "null" : t.name) }); later("second", t => { if (t === null) throw new TypeError("no answer"); kept.push(t.name + t.list.length) }) }
export function state(): string { return kept.join() }
export function timers(): void { kept = []; const stop = setInterval(() => { kept.push("i" + ++count); if (count === 3) clearInterval(stop) }, 100); setTimeout(() => { kept.push("t") }, 250); const never = setTimeout(() => { kept.push("never") }, 10); clearTimeout(never) }
export function beats(): void { kept = []; let n = 0; const stop = setInterval(() => { kept.push("b" + ++n); if (n === 4) clearInterval(stop); if (n === 2) throw new RangeError("the second") }, 100) }
export function works(n: number): void { setInterval(() => { let sum = 0; for (let i = 0; i < n; i++) sum += i; number(sum) }, 1) }
export function clears(n: number): void { for (let i = 0; i < n; i++) clearTimeout(setTimeout(() => { kept.push("never") }, 5)) }
export function garbage(n: number): number { const all: Thing[] = []; for (let i = 0; i < n; i++) all.push({ name: "thing " + i, list: [i], inner: { on: null } }); kept = [String(all.length)]; return all.length }
export function endless(): number { let n = 0; for (;;) n++ }
export function prints(): void { console.log("a", 1, true, null, { b: [2] }); console.warn("w") }
// JZ asks its host about a number whose bits look like those of an object of a browser: 43, or 21.5.
export function counts(): void { for (let i = 0; i < 100; i++) console.log(i / 2) }
