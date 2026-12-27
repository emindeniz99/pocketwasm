// Takes exceptions out of a module, so that also the smallest game runs it (Tiny in unity/README.md). It is the tool of ../lower as WebAssembly, and asks for nothing of Node: the panel uses it too.
// lower.wasm beside this file is made by lower.sh, so that nobody needs Rust to make an event.

/** tool: the bytes of lower.wasm. Gives a function that makes a module without what a small game lacks. The notes of JZ in a module go: only its bridge in JavaScript reads them. */
export function lowerer(tool) {
  const compiled = new WebAssembly.Module(tool)
  return (module) => {
    // A new one each time: its memory would keep the largest module.
    const { exports: e } = new WebAssembly.Instance(compiled), read = (at) => { const [place, length] = new Uint32Array(e.memory.buffer, at, 2); return new Uint8Array(e.memory.buffer, place, length).slice() }
    const at = e.room(module.length)
    new Uint8Array(e.memory.buffer).set(module, at)
    let made
    // No room for objects or memories: JZ makes neither.
    try { made = e.lower(module.length, 0, 0, 0) } catch (error) { throw new Error('lower.wasm: ' + (new TextDecoder().decode(read(e.said())) || error.message)) }
    return read(made)
  }
}
