// What a script can do to the glue: lists that contain themselves, depth, halves of characters, numbers at the edges, calls inside calls, answers.
import { again, answer, askThen, later, list, number, text, type Deep } from "game"

let got = ""
export function cycle(): Deep { const a: Deep = { inner: [] }; a.inner.push(a); return a }
export function cycleCaught(): string { const a: Deep = { inner: [] }; a.inner.push(a); try { return JSON.stringify(a).slice(0, 5) } catch (e) { return "caught" } }
export function deep(n: number): Deep { let a: Deep = { inner: [] }; for (let i = 0; i < n; i++) a = { inner: [a] }; return a }
export function depth(x: Deep): number { let n = 0; for (let a = x; a.inner.length > 0; a = a.inner[0]!) n++; return n }
export function half(): string { return "a\uD83D" }
export function halfList(): string[] { return ["a\uD83D", "\uDC4Db", "a\0b", "\u2028", "\"\\\n"] }
export function wide(n: number): string { let s = "0123456789abcdef"; while (s.length < n) s += s; return s.slice(0, n) }
export function echoList(x: string[]): string[] { return x }
export function echoNumbers(x: number[]): number[] { return x }
export function echoText(x: string): string { return text(x) }
export function echoNumber(x: number): number { return number(x) }
export function down(n: number): number { return n <= 0 ? 0 : 1 + again(n - 1) }
export function wait(): void { later("a").then(v => { got += "a" + v }); later("b").then(v => { got += "b" + v }) }
export function waitThen(): void { askThen(v => { got += "c" + v }) }
export function waitAnswer(): void { answer(v => { got += "d" + v }) }
export function seen(): string { return got }
export function tick(work: number): void { setInterval(() => { let n = 0; for (let i = 0; i < work; i++) n += i; got = "" + n }, 1) }
export function beat(): void { let n = 0; setInterval(() => { n++; got = "" + n; if (n === 2) throw new Error("the second") }, 100) }
export function noisy(n: number): void { for (let i = 0; i < n; i++) console.log("") }
export function calls(x: number): number { try { return number(x) } catch (e) { return -1 } }
export function keeps(): string { let s = ""; for (let i = 0; i < 20; i++) s += text("part " + i) + again(0); return s }
