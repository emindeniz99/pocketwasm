// A script that does its work at the top, where it runs before the game calls anything.
import { askNow, giveItems, loadPicture, playerName } from "game"

const who = playerName()
let given = 0, said = "", answered = false, asked = ""
export function gives(): number { let n = 0; try { for (; n < 100; n++) giveItems([{ kind: "gem", count: 1 }]) } catch (e) { said = (e as Error).message } return n }
given = gives()
loadPicture("there").then(() => { answered = true })
try { askNow("a", ["b"]) } catch (e) { asked = (e as Error).message }
export function atTop(): number { return given }
export function why(): string { return who + " " + said }
export function picture(): boolean { return answered }
export function question(): string { return asked }
export function hello(name: string): string { return "Hello " + name }
export function half(n: number): number { return n / 2 }
