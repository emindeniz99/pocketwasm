#!/usr/bin/env node
// engine.mjs [-o FOLDER] [--aot]: the engine of the page alone, for --engine of build.mjs: _framework, and the licences of what is in it. The workflow page.yml builds it on a computer of its own, and only when it changed.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { engine } from '../scripts/panel/parts.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), { values } = parseArgs({ options: { output: { type: 'string', short: 'o', default: path.join(here, 'bin/engine') }, aot: { type: 'boolean' } } }), out = path.resolve(values.output)
if (fs.existsSync(out) && fs.readdirSync(out).length) { console.error(`${out} is not empty: name a new folder with -o`); process.exit(1) }
fs.mkdirSync(out, { recursive: true }); fs.writeFileSync(path.join(out, 'licences.json'), JSON.stringify(engine(path.join(here, 'engine'), out, values.aot)))
