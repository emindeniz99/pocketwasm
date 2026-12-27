// Scripts from the disk of this computer, for the commands. A browser has a place of its own: panel/page/tools.js.
import fs from 'node:fs'
import { stripTypeScriptTypes } from 'node:module'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import ts from 'typescript'
import { bundle as any } from './bundle.mjs'
import { build as make } from './compile.mjs'
import { relative, slash } from './glue.mjs'
import { lowerer } from './lower.mjs'

// Where a file lies when all links are followed, also one that is not there.
const real = (file) => { try { return slash(fs.realpathSync(file)) } catch { const up = path.dirname(file); return up === file ? slash(file) : slash(path.join(real(up), path.basename(file))) } }

/** What TypeScript asks for files. It sees the folder of the script, game.d.ts, and its own library: a script can come from anybody, and words of a file that it names come back in the messages. */
function fenced(options, script, game) {
  const host = ts.createCompilerHost(options), below = [path.dirname(script), host.getDefaultLibLocation()].map(f => real(f).replace(/\/*$/, '/')), single = [game, disk.globals].filter(Boolean).map(real)
  const isInside = (file) => { const r = real(path.resolve(file)); return single.includes(r) || below.some(f => (r + '/').startsWith(f)) }
  const only = (ask, none) => (file, ...more) => isInside(file) ? ask(file, ...more) : none
  return {
    ...host, fileExists: only(host.fileExists, false), readFile: only(host.readFile), getSourceFile: only(host.getSourceFile), directoryExists: only(host.directoryExists, false), getDirectories: only(host.getDirectories, []), readDirectory: undefined,
    /** Whether an import or a reference in this file leads out of the folder. It says the same when nothing is there. */
    isOutside: (name, from) => /^([.\\/]|[A-Za-z]:)/.test(name) && !isInside(path.resolve(path.dirname(from), name)),
  }
}

/** Where bundle() and read() find files. */
const apps = (game) => { const file = game && path.join(path.dirname(game), 'apps.json'); return file && fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')).oldest : undefined }
export const disk = { oldest: apps, host: fenced, globals: slash(fileURLToPath(new URL('globals.d.ts', import.meta.url))), strip: (text) => stripTypeScriptTypes(text, { mode: 'strip' }) }
const whole = (file) => slash(path.resolve(file))

/** The nearest game.d.ts at or above the folder of the script, or null. */
export function types(script) {
  for (let folder = path.dirname(path.resolve(script)); ; folder = path.dirname(folder)) {
    const file = path.join(folder, 'game.d.ts')
    if (fs.existsSync(file)) return file
    if (folder === path.dirname(folder)) return null
  }
}

/** bundle() of bundle.mjs for files of the disk. */
export const bundle = (script, game = types(script), forJz = true, lines = forJz) => any(whole(script), game && whole(game), disk, forJz, lines)

let lower
/** build() of compile.mjs, for any game: with lower.wasm of this folder. */
export const build = (got, how) => make(got, { lower: lower ??= lowerer(fs.readFileSync(new URL('lower.wasm', import.meta.url))), ...how })

export function show(messages, folder = process.cwd()) {
  for (const m of messages) console.error(`${m.file ? relative(slash(folder), m.file).replace(/^\.\/(?!\.)/, '') : ''}${m.line ? `:${m.line}:${m.column}` : ''}: ${m.level}: ${m.text}`)
}
