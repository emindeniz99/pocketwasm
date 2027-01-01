// PocketWasm in one file, engine.wasm, for a Worker, Node or a browser. Nothing here is for one of them alone.
const encoder = new TextEncoder(), decoder = new TextDecoder()

/** Each answer is a text with JSON, the same bytes as from PocketWasm in .NET: README.md. */
export class PocketWasm {
  #module; #engine; #secret

  /** module: the WebAssembly.Module of engine.wasm. secret: two random numbers of 32 bits that nobody outside knows, when strangers may ask. Who knows them can send names that all land in one place of a table, which takes long. No answer depends on them. */
  constructor(module, secret) { this.#module = module; this.#secret = secret }

  /** The bytes that the engine has. They never get fewer. */
  get memory() { return this.#engine?.memory.buffer.byteLength ?? 0 }

  // One line of JSON, and behind it the bytes of the script or of the event.
  #ask(question, file) {
    if (!this.#engine) { this.#engine = new WebAssembly.Instance(this.#module).exports; if (this.#secret) this.#engine.secret(...this.#secret); this.#engine._initialize() }
    const engine = this.#engine, line = encoder.encode(JSON.stringify(question) + '\n'), length = line.length + file.length
    // Until the answer is there: an engine that broke answers nobody any more.
    this.#engine = null
    const to = engine.room(length), bytes = new Uint8Array(engine.memory.buffer)
    bytes.set(line, to); bytes.set(file, to + line.length)
    const at = engine.ask(length)
    this.#engine = engine
    return decoder.decode(new Uint8Array(engine.memory.buffer, at + 4, new DataView(engine.memory.buffer).getInt32(at, true)))
  }

  /** Runs a script in 'js' or 'lua', and then a function of it when one is named. steps and megabytes are its limits. With the same clock, in milliseconds since 1970, and the same seed it does the same again. */
  run({ language, script, name = 'script.' + language, function: called, arguments: values = [], clock = Date.now(), seed = 0, steps, megabytes }) {
    return this.#ask({ language, name, function: called, arguments: values, clock, seed, steps, megabytes }, encoder.encode(script))
  }

  /** Plays the tests of an event. event: the bytes of build.mjs. tests: what plan() of tools/scripts/compare.mjs makes. steps: for one call, allSteps: for all tests together. */
  play({ event, tests, steps, allSteps, megabytes }) { return this.#ask({ tests, steps, allSteps, megabytes }, event) }
}
