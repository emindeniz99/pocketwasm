#!/usr/bin/env node
// build.mjs SCRIPT [-o FILE] [--game game.d.ts] [--fast] [--simd] [--tail-calls]: makes a WebAssembly module of a script (.ts or .js) with JZ. Ends with 1 when the script has a mistake.
import fs from 'node:fs'
import { pathToFileURL } from 'node:url'
import { parseArgs } from 'node:util'
import { compile } from 'jz'
import { bundle, show } from './bundle.mjs'
import { hostNames } from './glue.mjs'

/** { wasm, messages } of what bundle() gave. */
export function build({ modules, functions, files }, { fast = false, simd = false, tailCalls = false } = {}) {
  const host = Object.fromEntries(hostNames(functions).map(n => [n, () => 0]))
  const { 'game:main': main, ...rest } = modules, messages = []
  let wasm
  // The default host of JZ and not "wasi": with that JZ refuses each script in which it cannot see that a value is no object of a browser, even JSON.stringify(JSON.parse(text)).
  try { wasm = compile(main, { modules: rest, imports: { host }, optimize: { level: fast ? true : 'size', compact: true, simd, tailCall: tailCalls, rationalConst: false } }) }
  catch (e) { return { wasm: null, messages: [{ ...place(e, files), level: 'error', text: 'JZ: ' + e.message.split('\n')[0] }] } }
  for (const one of WebAssembly.Module.imports(new WebAssembly.Module(wasm)))
    if (one.kind !== 'function' || one.module !== 'host' && one.module !== 'env') messages.push({ level: 'error', text: `${one.name} does not exist for scripts` })
  // A slot of a parameter that wants one kind of typed array: JZ's bridge in JavaScript converts, JzScript.cs does not. The glue has to keep it from happening.
  const [slots] = WebAssembly.Module.customSections(new WebAssembly.Module(wasm), 'jz:i64exp')
  for (const e of slots ? JSON.parse(Buffer.from(slots).toString()) : [])
    if (e.t && !e.name.startsWith('__jz_') && Object.values(e.t).some(t => t !== 'Array+')) messages.push({ level: 'error', text: `${e.name}: JZ wants an argument as ${Object.values(e.t).join()}: a fault of glue.mjs, please report it` })
  return { wasm, messages }
}

// Where JZ says that the mistake is: "at ./lib/prices.ts:3:9". Lines are those of the author's file; in the glue there is no line that would help.
function place(e, files) {
  const at = e.message.match(/\n\s*at (\S+):(\d+):(\d+)/)
  return at && files[at[1]] ? { file: files[at[1]], line: +at[2], column: +at[3] } : {}
}

if (process.argv[1] && import.meta.url === pathToFileURL(fs.realpathSync(process.argv[1])).href) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { output: { type: 'string', short: 'o' }, game: { type: 'string' }, simd: { type: 'boolean' }, 'tail-calls': { type: 'boolean' }, fast: { type: 'boolean' } } })
  if (positionals.length !== 1) { console.error('build.mjs SCRIPT [-o FILE] [--game game.d.ts] [--fast] [--simd] [--tail-calls]'); process.exit(2) }
  const got = bundle(positionals[0], values.game)
  show(got.messages)
  if (!got.modules) process.exit(1)
  const { wasm, messages } = build(got, { fast: values.fast, simd: values.simd, tailCalls: values['tail-calls'] })
  show(messages)
  if (!wasm || messages.some(m => m.level === 'error')) process.exit(1)
  const to = values.output ?? positionals[0].replace(/\.[cm]?[jt]s$/, '') + '.wasm'
  fs.writeFileSync(to, wasm)
  console.log(`${to}: ${wasm.length} bytes`)
}
