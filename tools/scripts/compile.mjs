// Makes a module of what bundle() gave. It asks for nothing of Node, so it runs in a browser too.
import { compile } from 'jz'
import { hostNames } from './glue.mjs'
import { original } from './lines.mjs'

/** { wasm, own, messages } of what bundle() gave. wasm is for the game, and own is the module as JZ made it, with its notes for V8. lower: the function of lower.mjs. With simd or tailCalls nothing is lowered: they ask for a game that has these parts. */
export function build({ modules, functions, files, edits }, { fast = false, simd = false, tailCalls = false, lower } = {}) {
  const host = Object.fromEntries(hostNames(functions).map(n => [n, () => 0]))
  const { 'game:main': main, ...rest } = modules, messages = []
  let wasm
  // The default host of JZ and not "wasi": with that JZ refuses each script in which it cannot see that a value is no object of a browser, even JSON.stringify(JSON.parse(text)).
  try { wasm = compile(main, { modules: rest, imports: { host }, optimize: { level: fast ? true : 'size', compact: true, simd, tailCall: tailCalls, rationalConst: false } }) }
  catch (e) { return { wasm: null, messages: [{ ...place(e, files, edits), level: 'error', text: 'JZ: ' + e.message.split('\n')[0] }] } }
  for (const one of WebAssembly.Module.imports(new WebAssembly.Module(wasm)))
    if (one.kind !== 'function' || one.module !== 'host' && one.module !== 'env') messages.push({ level: 'error', text: `${one.name} does not exist for scripts` })
  // A slot of a parameter that wants one kind of typed array: JZ's bridge in JavaScript converts, JzScript.cs does not. The glue has to keep it from happening.
  const [slots] = WebAssembly.Module.customSections(new WebAssembly.Module(wasm), 'jz:i64exp')
  for (const e of slots ? JSON.parse(new TextDecoder().decode(slots)) : [])
    if (e.t && !e.name.startsWith('__jz_') && Object.values(e.t).some(t => t !== 'Array+')) messages.push({ level: 'error', text: `${e.name}: JZ wants an argument as ${Object.values(e.t).join()}: a fault of glue.mjs, please report it` })
  if (!lower || simd || tailCalls || messages.length) return { wasm, own: wasm, messages }
  try { return { wasm: lower(wasm), own: wasm, messages } }
  catch (e) { return { wasm: null, messages: [{ level: 'error', text: e.message }] } }
}

// Where JZ says that the mistake is: "at ./lib/prices.ts:3:9". Lines are those of the author's file; in the glue there is no line that would help.
function place(e, files, edits) {
  const at = e.message.match(/\n\s*at (\S+):(\d+):(\d+)/)
  return at && files[at[1]] ? { file: files[at[1]], ...original(edits[at[1]].text, edits[at[1]].list, +at[2], +at[3]) } : {}
}
