// The compilers in a worker: TypeScript and JZ. { id, script, game, tests } -> { id, messages, wasm, functions, plan, modules, imports }. Nothing of the script runs here.
import blank from 'ts-blank-space'
import ts from 'typescript'
import globals from '../../globals.d.ts'
import { bundle } from '../../bundle.mjs'
import { plan } from '../../compare.mjs'
import { build } from '../../compile.mjs'
import { hostText } from '../../glue.mjs'
import libs from 'typescript-libs'

const read = {}
const libFile = (name, target) => read[name] ??= ts.createSourceFile(name, libs[name], target)
const place = (files) => ({
  globals: '/globals.d.ts', strip: (text) => blank(text),
  host: () => ({
    getSourceFile: (n, target) => libs[n] !== undefined ? libFile(n, target) : files[n] === undefined ? undefined : ts.createSourceFile(n, files[n], target),
    readFile: (n) => files[n] ?? libs[n], fileExists: (n) => files[n] !== undefined || libs[n] !== undefined, directoryExists: () => true, getDirectories: () => [],
    getDefaultLibFileName: () => '/lib/lib.es2023.d.ts', getDefaultLibLocation: () => '/lib', getCurrentDirectory: () => '/', getCanonicalFileName: (n) => n, useCaseSensitiveFileNames: () => true, getNewLine: () => '\n', writeFile() { },
  }),
})

function make({ script, game, tests }) {
  const got = bundle('/event.ts', '/game.d.ts', place({ '/event.ts': script, '/game.d.ts': game, '/globals.d.ts': globals }))
  const messages = got.messages.map(m => ({ ...m, file: m.file?.slice(1) }))
  if (!got.modules) return { messages }
  const made = build(got), modules = { ...got.modules, host: hostText(got.functions) }
  messages.push(...made.messages)
  if (!made.wasm || made.messages.some(m => m.level === 'error')) return { messages }
  let asked = null
  if (tests) try {
    asked = plan(JSON.parse(tests), got.functions)
    messages.push(...asked.wrong.map(text => ({ level: 'error', file: 'tests', text })))
  } catch (e) { asked = null; messages.push({ level: 'error', file: 'tests', text: e.message }) }
  // Where each module names another one, for frame.html: it gives them new addresses.
  const imports = Object.fromEntries(Object.entries(modules).map(([name, text]) => [name, ts.preProcessFile(text, true, true).importedFiles.map(f => ({ name: f.fileName, pos: text.indexOf(f.fileName, f.pos) }))]))
  return { messages, wasm: made.wasm, functions: got.functions, plan: asked?.wrong.length ? null : asked, modules, imports }
}

addEventListener('message', ({ data }) => {
  try { postMessage({ id: data.id, ...make(data) }) }
  catch (e) { postMessage({ id: data.id, messages: [{ level: 'error', text: 'a fault of the compiler: ' + (e?.message ?? e) }] }) }
})
postMessage({ ready: true })
