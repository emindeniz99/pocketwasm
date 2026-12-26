// Scripts from the disk of this computer, for the commands. A browser has a place of its own: panel/page/tools.js.
import fs from 'node:fs'
import { stripTypeScriptTypes } from 'node:module'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import ts from 'typescript'
import { bundle as any } from './bundle.mjs'
import { relative, slash } from './glue.mjs'

/** Where bundle() and read() find files. */
const apps = (game) => { const file = game && path.join(path.dirname(game), 'apps.json'); return file && fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')).oldest : undefined }
export const disk = { oldest: apps, host: (options) => ts.createCompilerHost(options), globals: slash(fileURLToPath(new URL('globals.d.ts', import.meta.url))), strip: (text) => stripTypeScriptTypes(text, { mode: 'strip' }) }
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

export function show(messages, folder = process.cwd()) {
  for (const m of messages) console.error(`${m.file ? relative(slash(folder), m.file).replace(/^\.\/(?!\.)/, '') : ''}${m.line ? `:${m.line}:${m.column}` : ''}: ${m.level}: ${m.text}`)
}
