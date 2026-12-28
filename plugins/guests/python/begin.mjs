// The start of python.wasm for tools/started: Python runs, and the modules that scripts of a game use are imported.
export const imports = () => ({ guest: { print() {}, failed() {}, drop() {}, call: () => 0, answer() {}, time: () => BigInt(Date.now()) * 1000000n, seed: () => crypto.getRandomValues(new Int32Array(1))[0] } })
export function begin(instance) {
  if (!instance.exports.python_start()) throw Error('Python does not start')
}
