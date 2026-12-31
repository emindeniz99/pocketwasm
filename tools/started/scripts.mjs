// The start of an engine for scripts (plugins/guests/engines) with a library of the game: node start.mjs quickjs.wasm -o started.wasm --with scripts.mjs -- GAME LIBRARY...
// GAME: a file with what scripts.Beginning() of ScriptHost gives in C#: the names of the types and members. A library may use the game in its functions, and not while it loads.
import { readFileSync } from 'node:fs'
import path from 'node:path'

export const imports = () => ({
  guest: {
    call: () => { throw new Error('the library uses the game while it loads, and there is no game yet') },
    answer: () => {}, drop: () => {}, leave: () => {}, seed: () => 0, time: () => 0n,
    print: (at, length) => console.log(text(at, length)), failed: (at, length) => { throw new Error(text(at, length)) },
  },
})

let js
const text = (at, length) => new TextDecoder().decode(new Uint8Array(js.memory.buffer, at, length))
const put = bytes => { const at = js.guest_room(bytes.length + 1); new Uint8Array(js.memory.buffer).set(bytes, at); return at }
// A text as docs/another-engine.md describes the bytes: 6, its length, and itself.
const packed = s => { const b = Buffer.from(s), head = Buffer.alloc(5); head[0] = 6; head.writeInt32LE(b.length, 1); return Buffer.concat([head, b]) }

export function begin(instance, [game, ...libraries]) {
  js = instance.exports
  if (!js.guest_start) throw new Error('this is no engine of plugins/guests')
  const names = readFileSync(game)
  if (!js.guest_start(put(names) + 4, names.length - 4, names.readInt32LE(0))) throw new Error('the engine has too little memory')
  for (const one of libraries) {
    const bytes = Buffer.concat([Buffer.of(0), packed(path.basename(one)), packed(readFileSync(one, 'utf8'))])
    const at = js.guest_run(put(bytes), bytes.length), view = new DataView(js.memory.buffer)
    if (view.getUint8(at + 4) !== 0) throw new Error(one + ': ' + text(at + 10, view.getInt32(at + 6, true)).split('\n')[0])
  }
  // The word of docs/live-game.md for apps whose classes have these members.
  console.log(`for apps with members-${names.readUInt32LE(0).toString(16).padStart(8, '0')}`)
}
