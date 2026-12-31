// The whole wrapper for Node, a browser and a Worker. module: a WebAssembly.Module of engine.wasm. game(name, arguments) answers what a plugin or a script asks while it runs, both as JSON; it cannot wait for a promise.
export class PocketWasm {
  #x
  constructor(module, game = () => '0') {
    const text = (at, n) => new TextDecoder().decode(new Uint8Array(this.#x.memory.buffer, at, n))
    const said = (at) => text(at + 4, new DataView(this.#x.memory.buffer).getInt32(at, true))
    this.said = said
    this.#x = new WebAssembly.Instance(module, { game: { call: (at) => { const q = said(at), i = q.indexOf('\n'); return this.#put(new TextEncoder().encode(game(q.slice(0, i), q.slice(i + 1)))) } } }).exports
    this.#x._initialize?.() // not there in a file that has started already
  }
  #put(bytes) { const at = this.#x.room(bytes.length); new Uint8Array(this.#x.memory.buffer).set(bytes, at); return bytes.length }
  /** question: the bytes of a line of JSON and of the file behind it. */
  ask(question) { return this.said(this.#x.ask(this.#put(question))) }
  get memory() { return this.#x.memory.buffer.byteLength }
}
