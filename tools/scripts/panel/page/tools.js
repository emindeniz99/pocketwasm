// The compilers in a worker: TypeScript and JZ, and what TypeScript knows for the editor. { id, script, game, tests } -> { id, messages, wasm, functions, plan, modules, imports }. Nothing of the script runs here.
import blank from 'ts-blank-space'
import ts from 'typescript'
import globals from '../../globals.d.ts'
import { bundle } from '../../bundle.mjs'
import { plan } from '../../compare.mjs'
import { build } from '../../compile.mjs'
import { hostText } from '../../glue.mjs'
import { lowerer } from '../../lower.mjs'
import libs from 'typescript-libs'
import { types } from './types.js'

const read = {}
const lower = lowerer(await (await fetch('lower.wasm')).arrayBuffer())
const libFile = (name, target) => read[name] ??= ts.createSourceFile(name, libs[name], target)
const place = (files, oldest) => ({
  oldest: () => oldest,
  globals: '/globals.d.ts', strip: (text) => blank(text),
  host: () => ({
    getSourceFile: (n, target) => libs[n] !== undefined ? libFile(n, target) : files[n] === undefined ? undefined : ts.createSourceFile(n, files[n], target),
    readFile: (n) => files[n] ?? libs[n], fileExists: (n) => files[n] !== undefined || libs[n] !== undefined, directoryExists: () => true, getDirectories: () => [],
    getDefaultLibFileName: () => '/lib/lib.es2023.d.ts', getDefaultLibLocation: () => '/lib', getCurrentDirectory: () => '/', getCanonicalFileName: (n) => n, useCaseSensitiveFileNames: () => true, getNewLine: () => '\n', writeFile() { },
  }),
})

function make({ script, game, tests, oldest }) {
  const got = bundle('/event.ts', '/game.d.ts', place({ '/event.ts': script, '/game.d.ts': game, '/globals.d.ts': globals }, oldest))
  const messages = got.messages.map(m => ({ ...m, file: m.file?.slice(1) }))
  if (!got.modules) return { messages }
  const made = build(got, { lower }), modules = { ...got.modules, host: hostText(got.functions) }
  messages.push(...made.messages)
  if (!made.wasm || made.messages.some(m => m.level === 'error')) return { messages }
  let asked = null
  if (tests) try {
    asked = plan(JSON.parse(tests), got.functions)
    messages.push(...asked.wrong.map(text => ({ level: 'error', file: 'tests', text })))
  } catch (e) { asked = null; messages.push({ level: 'error', file: 'tests', text: e.message }) }
  // Where each module names another one, for frame.html: it gives them new addresses.
  const imports = Object.fromEntries(Object.entries(modules).map(([name, text]) => [name, ts.preProcessFile(text, true, true).importedFiles.map(f => ({ name: f.fileName, pos: text.indexOf(f.fileName, f.pos) }))]))
  return { messages, wasm: made.wasm, own: made.own, functions: got.functions, names: got.names.map(n => n.replace(/^\.\//, '')), plan: asked?.wrong.length ? null : asked, modules, imports }
}

// ---- for the editor

const known = types({ '/globals.d.ts': globals, '/game.d.ts': '', '/event.ts': '' }, 'lib.es2023.d.ts', { target: ts.ScriptTarget.ES2023 })
function help(job) {
  known.write('/game.d.ts', job.game); known.write('/event.ts', job.script)
  return known[job.help]('/event.ts', job)
}

addEventListener('message', ({ data }) => {
  if (data.help) { try { postMessage({ id: data.id, ...help(data) }) } catch { postMessage({ id: data.id }) } return }
  try { postMessage({ id: data.id, ...make(data) }) }
  catch (e) { postMessage({ id: data.id, messages: [{ level: 'error', text: 'a fault of the compiler: ' + (e?.message ?? e) }] }) }
})
postMessage({ ready: true })
