// The time stands still and chance is 0, so the file is the same each time: guest_start draws other numbers.
// The start of python.wasm for tools/started: Python runs, and the modules that scripts of a game use are imported.
export const imports = () => ({ guest: { print() {}, failed() {}, drop() {}, call: () => 0, answer() {}, time: () => 0n, seed: () => 0 } })
export function begin(instance) {
  if (!instance.exports.python_start()) throw Error('Python does not start')
}
