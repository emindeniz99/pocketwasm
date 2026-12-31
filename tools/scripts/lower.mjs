// Takes exceptions out of a module, so that also the smallest game runs it (Tiny in unity/README.md). It is the tool of ../lower as WebAssembly, and asks for nothing of Node: the panel uses it too.
// lower.wasm beside this file is made by lower.sh, so that nobody needs Rust to make an event.

/** tool: the bytes of lower.wasm. Gives a function that makes a module without what a small game lacks. The notes of JZ in a module go: only its bridge in JavaScript reads them. */
export function lowerer(tool) {
  const compiled = new WebAssembly.Module(tool)
  // No room for objects or memories: JZ makes neither.
  return (module) => ask(compiled, module, e => e.lower(module.length, 0, 0, 0))
}

const listed = (tool, module) => new TextDecoder().decode(ask(new WebAssembly.Module(tool), module, e => e.needs())).split('\n').filter(Boolean)
// "game HAS-gift :i" asks for "game gift", and "[static]hero.HAS-fly" for "[method]hero.fly": the rule of Imports.Asked in C#. With another type it is no question of today.
function question(line) {
  const [from, name = '', type] = line.split(' '), isMethod = name.startsWith('[static]'), at = isMethod ? name.indexOf('.') + 1 : 0
  if (type !== ':i' || name.indexOf('HAS-') !== at) return null
  return from + ' ' + (isMethod ? '[method]' + name.slice(8, at) : '') + name.slice(at + 4)
}

/** The functions that a module asks for before it calls them, "game gift" for each: it starts in an app without them too. */
export const asks = (tool, module) => listed(tool, module).map(question).filter(Boolean)

/** What an app has to have so that a module starts there: words of its Module.Parts, such as "gc", and "module name il:d" for each function that the game gives. samples/live-game writes it into the plan. What the module asks for is not in it, and what it calls without asking is. */
export const needs = (tool, module) => {
  const all = listed(tool, module), asked = all.map(question)
  return all.filter((one, i) => !asked[i] && !asked.includes(one.split(' ', 2).join(' ')))
}

function ask(compiled, module, what) {
  // A new one each time: its memory would keep the largest module.
  const { exports: e } = new WebAssembly.Instance(compiled), read = (at) => { const [place, length] = new Uint32Array(e.memory.buffer, at, 2); return new Uint8Array(e.memory.buffer, place, length).slice() }
  const at = e.room(module.length)
  new Uint8Array(e.memory.buffer).set(module, at)
  let made
  try { made = what(e) } catch (error) { throw new Error('lower.wasm: ' + (new TextDecoder().decode(read(e.said())) || error.message)) }
  return read(made)
}
