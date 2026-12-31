#!/usr/bin/env node
// scriptc/build.mjs SCRIPT [-o FILE] [--game game.d.ts]: makes a WebAssembly module of a script in strict TypeScript with scriptc by Vercel Labs. Ends with 1 when the script has a mistake.
// Needs `pnpm install --frozen-lockfile` in this folder and in the one above, and zig 0.16 in the PATH (python3 -m pip install ziglang==0.16.0 brings one).
import { spawnSync } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { bundle, disk, show, types } from '../disk.mjs'
import { front, read, relative, slash } from '../glue.mjs'
import { writeTyped } from './glue.mjs'

const here = path.dirname(fileURLToPath(import.meta.url))
const { values, positionals } = parseArgs({ allowPositionals: true, options: { output: { type: 'string', short: 'o' }, game: { type: 'string' } } })
if (positionals.length !== 1) { console.error('scriptc/build.mjs SCRIPT [-o FILE] [--game game.d.ts]'); process.exit(2) }
const script = slash(path.resolve(positionals[0])), game = values.game ?? types(script)
if (!script.endsWith('.ts')) { console.error('scriptc takes TypeScript: build.mjs one folder higher takes JavaScript'); process.exit(1) }
// The rules are about JZ. Mistakes in the types are mistakes here too.
const got = bundle(script, game, false)
show(got.messages)
if (!got.modules) process.exit(1)
const all = read(script, game && slash(path.resolve(game)), disk), typed = writeTyped(all, got.functions, all.main)
show(typed.messages)
if (typed.messages.length) process.exit(1)

const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'scriptc-')), root = path.dirname(script), to = path.resolve(values.output ?? script.replace(/\.ts$/, '') + '.wasm')
try {
  for (const file of all.files) {
    const name = relative(root, file.fileName), up = slash(path.posix.relative(path.posix.dirname(name), '.')) || '.'
    if (name.startsWith('../')) { console.error(`${name}: a file above the folder of the script`); process.exit(1) }
    fs.mkdirSync(path.dirname(path.join(folder, name)), { recursive: true })
    fs.writeFileSync(path.join(folder, name), front(all, file).replace('"game:start"', `"${up}/game.start.ts"`) + file.text.replace(/(\bfrom\s*)(["'])game\2/g, `$1"${up}/game.ts"`))
  }
  for (const [name, text] of Object.entries(typed.files)) fs.writeFileSync(path.join(folder, name), text)
  if (process.env.KEEP) fs.cpSync(folder, process.env.KEEP, { recursive: true })
  const r = spawnSync(process.execPath, [path.join(here, 'node_modules/scriptc/launcher.mjs'), 'build', '--lib', '--profile', path.join(folder, 'game.json'), '-o', path.join(folder, 'script.wasm')], { cwd: here, encoding: 'utf8', env: { ...process.env, SCRIPTC_TARGET: 'wasm32-wasi' } })
  const said = (r.stdout + r.stderr).replaceAll(fs.realpathSync(folder) + '/', '').replaceAll(folder + '/', '')
  if (r.status !== 0) { console.error(said.trim() || String(r.error)); process.exit(1) }
  fs.copyFileSync(path.join(folder, 'script.wasm'), to)
  console.log(`${to}: ${fs.statSync(to).size} bytes`)
} finally { fs.rmSync(folder, { recursive: true, force: true }) }
