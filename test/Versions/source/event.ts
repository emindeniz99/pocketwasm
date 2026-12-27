// What goes between an event and the game: texts, numbers, booleans, bytes, lists, null, and an answer that comes later.
import { ask, bytes, part, say } from "game"

let heard = ""

export function start(settings: { name: string, list: number[] }, text: string | null): string {
  ask("a question that is longer than six letters").then((answer) => { heard = answer })
  const back = say(settings.name + " é " + settings.list.length, 2.5, true), sum = bytes(new Uint8Array([1, 2, 250]))
  return JSON.stringify({ back, sum, last: settings.list[2], none: text === null })
}

// A few letters stand in the value itself, and a part of a text points into it.
export function hears(): string { return (part(heard.slice(3, 9), "ok") === 1 ? "ok" : "no") + "|" + heard.slice(3) }

export function short(): string { return "ok" }
