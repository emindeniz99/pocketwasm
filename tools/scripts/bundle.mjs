// Reads a script and gives the JavaScript that each engine and compiler gets: the files without types, on their old lines, and the glue.
import fs from 'node:fs'
import path from 'node:path'
import { stripTypeScriptTypes } from 'node:module'
import ts from 'typescript'
import { front, functions, message, read, relative, slash, write } from './glue.mjs'
import { rules } from './rules.mjs'

/** The nearest game.d.ts at or above the folder of the script, or null. */
export function types(script) {
  for (let folder = path.dirname(path.resolve(script)); ; folder = path.dirname(folder)) {
    const file = path.join(folder, 'game.d.ts')
    if (fs.existsSync(file)) return file
    if (folder === path.dirname(folder)) return null
  }
}

/** { messages, modules: name -> text, functions, files: name -> path }. With an error among the messages there are no modules. forJz: say what JZ does otherwise. */
export function bundle(script, game = types(script), forJz = true) {
  script = slash(path.resolve(script)); game = game && slash(path.resolve(game))
  const all = read(script, game), { messages, checker } = all, root = path.dirname(script), modules = {}, files = {}
  const found = functions(all, messages)
  for (const file of all.files) {
    if (forJz) messages.push(...rules(file, checker))
    const edits = []
    ts.forEachChild(file, node => {
      const from = (ts.isImportDeclaration(node) || ts.isExportDeclaration(node)) && node.moduleSpecifier
      if (!from || node.isTypeOnly || node.importClause?.isTypeOnly) return
      const target = ts.resolveModuleName(from.text, file.fileName, all.program.getCompilerOptions(), ts.sys).resolvedModule
      if (from.text === 'game') return
      if (!target) messages.push(message('error', from, `there is no ${from.text}; a script can import "game" and its own files`))
      else if (target.isExternalLibraryImport) messages.push(message('error', from, `${from.text} is a package: copy what you need into a file of yours`))
      else edits.push([from.getStart(file) + 1, from.end - 1, relative(root, target.resolvedFileName)])
    })
    let text = file.text
    if (/\.[cm]?ts$/.test(file.fileName)) try { text = stripTypeScriptTypes(text, { mode: 'strip' }) } catch (e) {
      if (!messages.some(m => m.level === 'error' && m.file === file.fileName)) messages.push(message('error', file, e.message, file))
      continue
    }
    for (const [from, to, by] of edits.reverse()) text = text.slice(0, from) + by + text.slice(to)
    const name = relative(root, file.fileName)
    modules[name] = front(checker, file) + text; files[name] = file.fileName
  }
  const main = relative(root, script), seen = new Set()
  const unique = messages.filter(m => { const key = [m.file, m.line, m.column, m.text].join(); return !seen.has(key) && seen.add(key) })
  if (unique.some(m => m.level === 'error')) return { messages: unique, modules: null, functions: found, files, main }
  return { messages: unique, modules: { ...modules, ...write(found, main) }, functions: found, files, main }
}

export function show(messages, folder = process.cwd()) {
  for (const m of messages) console.error(`${m.file ? relative(folder, m.file).replace(/^\.\/(?!\.)/, '') : ''}${m.line ? `:${m.line}:${m.column}` : ''}: ${m.level}: ${m.text}`)
}
