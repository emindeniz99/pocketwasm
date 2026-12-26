// One line for each rule of rules.mjs. Behind it stands what the author reads: "! word" an error, "? word" a warning, nothing for a line without one.
import { say } from "game"
class Own extends Error { kind = 1 }
export function all(s: string, n: number): void { const day = new Date(n);
  say(s.toUpperCase()) // ? a to z
  say("abc".toUpperCase())
  say(s.toLowerCase()) // ? A to Z
  say(s.toLocaleUpperCase()) // ! does not exist
  say(String(s.localeCompare("b"))) // ? character codes
  say(s.normalize()) // ? as it is
  say(n.toLocaleString()) // ! does not exist
  say(String(day.getHours())) // ? UTC
  say(String(day.getUTCHours()))
  day.setDate(3) // ! does not exist
  Object.freeze({ n }) // ? does nothing
  Object.setPrototypeOf({}, {}) // ! use a class
  Object.defineProperty({}, "a", { value: 1 }) // ? ignores
  say(String(Math.random())) // ? from the game
  say(String(Math.sin(n))) // ? last digits
  say(String(Math.round(n)))
  new Proxy({}, {}) // ! Proxy
  Reflect.ownKeys({}) // ! Reflect
  new Intl.NumberFormat() // ! Intl
  Atomics.load(new Int32Array(1), 0) // ! one thread
  new SharedArrayBuffer(8) // ! one thread
  eval("1") // ! eval
  new Function("1") // ! Function
  new WeakMap() // ? alive
  new Date(2027, 0, 1) // ? UTC
  new Date("2027-01-01T10:00") // ? time in it is lost
  Date.parse("2027-01-01T10:00Z") // ? time in it is lost
  new Date(s) // ? time in it is lost
  new Date("2027-01-01")
  new RegExp(s) // ! known when
  new RegExp("a")
  say(String(/a/d.test(s))) // ! flag d
  say(String(/\p{L}/u.test(s))) // ! \p
  say(String(/ä/i.test(s))) // ? a to z
  say(String(2n ** 3n)) // ! multiply
  say(String(9223372036854775808n)) // ? 64 bits
  say(String([1, , 2])) // ? gap
  say(String([1][-1])) // ? below 0
  say(["1"].map(parseFloat).join()) // ! handed over
  say(String.raw`a`) // ! raw
  try { throw new Own() } catch (e) {
    if (e instanceof Own) say("own") // ! your own class
    if (e instanceof Error) say(String(e.stack)) // ? only name
  }
}
