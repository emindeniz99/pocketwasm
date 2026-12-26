#!/usr/bin/env node
// build.mjs SCRIPT [-o FILE] [--game game.d.ts] [--fast] [--simd] [--tail-calls]: makes a WebAssembly module of a script (.ts or .js) with JZ. --fast: larger and faster, and it does not say the line where it failed. Ends with 1 when the script has a mistake.
import fs from 'node:fs'
import { parseArgs } from 'node:util'
import { build } from './compile.mjs'
import { bundle, show } from './disk.mjs'

const { values, positionals } = parseArgs({ allowPositionals: true, options: { output: { type: 'string', short: 'o' }, game: { type: 'string' }, simd: { type: 'boolean' }, 'tail-calls': { type: 'boolean' }, fast: { type: 'boolean' } } })
if (positionals.length !== 1) { console.error('build.mjs SCRIPT [-o FILE] [--game game.d.ts] [--fast] [--simd] [--tail-calls]'); process.exit(2) }
const got = bundle(positionals[0], values.game, true, !values.fast)
show(got.messages)
if (!got.modules) process.exit(1)
const { wasm, messages } = build(got, { fast: values.fast, simd: values.simd, tailCalls: values['tail-calls'] })
show(messages)
if (!wasm || messages.some(m => m.level === 'error')) process.exit(1)
const to = values.output ?? positionals[0].replace(/\.[cm]?[jt]s$/, '') + '.wasm'
fs.writeFileSync(to, wasm)
console.log(`${to}: ${wasm.length} bytes`)
