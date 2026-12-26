// Reads a script and gives the JavaScript that each engine and compiler gets: the files without types, on their old lines, and the glue.
// It asks for nothing of Node, so it runs in a browser too: place says where files are. disk.mjs has the place for the disk of this computer.
import ts from 'typescript'
import { folder, front, functions, message, read, relative, slash, write } from './glue.mjs'
import { rules } from './rules.mjs'

/** { messages, modules: name -> text, functions, files: name -> path }. With an error among the messages there are no modules. script and game are whole paths. forJz: say what JZ does otherwise.
 * place: { host, globals } as for read() in glue.mjs, and strip: takes the types out of a text and leaves each line where it is. */
export function bundle(script, game, place, forJz = true) {
  const all = read(script, game, place), { messages, checker } = all, root = folder(script), modules = {}, files = {}, options = all.program.getCompilerOptions(), host = place.host(options)
  const found = functions(all, messages)
  for (const file of all.files) {
    if (forJz) messages.push(...rules(file, checker))
    const edits = []
    ts.forEachChild(file, node => {
      const from = (ts.isImportDeclaration(node) || ts.isExportDeclaration(node)) && node.moduleSpecifier
      if (!from || node.isTypeOnly || node.importClause?.isTypeOnly) return
      const target = ts.resolveModuleName(from.text, file.fileName, options, host).resolvedModule
      if (from.text === 'game') return
      if (!target) messages.push(message('error', from, `there is no ${from.text}; a script can import "game" and its own files`))
      else if (target.isExternalLibraryImport) messages.push(message('error', from, `${from.text} is a package: copy what you need into a file of yours`))
      else edits.push([from.getStart(file) + 1, from.end - 1, relative(root, slash(target.resolvedFileName))])
    })
    let text = file.text
    if (/\.[cm]?ts$/.test(file.fileName)) try { text = place.strip(text) } catch (e) {
      if (!messages.some(m => m.level === 'error' && m.file === file.fileName)) messages.push(message('error', file, e.message, file))
      continue
    }
    for (const [from, to, by] of edits.reverse()) text = text.slice(0, from) + by + text.slice(to)
    const name = relative(root, file.fileName)
    modules[name] = front(all, file) + text; files[name] = file.fileName
  }
  const main = relative(root, script), seen = new Set()
  const unique = messages.filter(m => { const key = [m.file, m.line, m.column, m.text].join(); return !seen.has(key) && seen.add(key) })
  if (unique.some(m => m.level === 'error')) return { messages: unique, modules: null, functions: found, files, main }
  return { messages: unique, modules: { ...modules, ...write(found, main) }, functions: found, files, main }
}
