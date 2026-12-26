// Reads a script and gives the JavaScript that each engine and compiler gets: the files without types, on their old lines, and the glue.
// It asks for nothing of Node, so it runs in a browser too: place says where files are. disk.mjs has the place for the disk of this computer.
import ts from 'typescript'
import { folder, front, functions, message, outside, read, relative, slash, write } from './glue.mjs'
import { notes } from './lines.mjs'
import { rules } from './rules.mjs'

/** { messages, modules: name -> text, functions, files: name -> path, names: of the files, in the order of the notes, edits: name -> what stands in the text that is not the author's }. With an error among the messages there are no modules. script and game are whole paths. forJz: say what JZ does otherwise. lines: the script notes which line runs, for reports; it takes up to 4 % more steps in an event, and 40 % in a loop that only counts.
 * place: { host, globals } as for read() in glue.mjs, oldest: the version of the game that some players still have, from the path of game.d.ts, and strip: takes the types out of a text and leaves each line where it is. */
export function bundle(script, game, place, forJz = true, lines = forJz) {
  const all = read(script, game, place), { messages, checker } = all, root = folder(script), modules = {}, files = {}, options = all.program.getCompilerOptions(), host = all.host
  const found = functions(all, messages, place.oldest?.(game)), main = relative(root, script)
  found.lines = lines
  // The script itself is the first one.
  const names = [main, ...all.files.map(f => relative(root, f.fileName)).filter(n => n !== main)], put = {}
  for (const file of all.files) {
    if (forJz) messages.push(...rules(file, checker))
    const edits = []
    ts.forEachChild(file, node => {
      const from = (ts.isImportDeclaration(node) || ts.isExportDeclaration(node)) && node.moduleSpecifier
      if (!from || node.isTypeOnly || node.importClause?.isTypeOnly) return
      const target = ts.resolveModuleName(from.text, file.fileName, options, host).resolvedModule
      if (from.text === 'game') return
      if (!target) messages.push(message('error', from, host.isOutside?.(from.text, file.fileName) ? outside(from.text) : `there is no ${from.text}; a script can import "game" and its own files`))
      else if (target.isExternalLibraryImport) messages.push(message('error', from, `${from.text} is a package: copy what you need into a file of yours`))
      else edits.push([from.getStart(file) + 1, from.end - 1, relative(root, slash(target.resolvedFileName))])
    })
    let text = file.text
    if (/\.[cm]?ts$/.test(file.fileName)) try { text = place.strip(text) } catch (e) {
      if (!messages.some(m => m.level === 'error' && m.file === file.fileName)) messages.push(message('error', file, e.message, file))
      continue
    }
    const name = relative(root, file.fileName), first = front(all, file, lines)
    if (lines) for (const [at, to, by] of notes(file, names.indexOf(name), checker)) edits.push([at, to, by])
    // Those at one place stay in their order.
    const list = edits.map((e, i) => [...e, i]).sort((a, b) => a[0] - b[0] || a[3] - b[3])
    for (const [from, to, by] of list.toReversed()) text = text.slice(0, from) + by + text.slice(to)
    modules[name] = first + text; files[name] = file.fileName; put[name] = { text: file.text, list: [[0, 0, first], ...list] }
  }
  const seen = new Set()
  const unique = messages.filter(m => { const key = [m.file, m.line, m.column, m.text].join(); return !seen.has(key) && seen.add(key) })
  if (unique.some(m => m.level === 'error')) return { messages: unique, modules: null, functions: found, files, names, edits: put, main }
  return { messages: unique, modules: { ...modules, ...write(found, main) }, functions: found, files, names, edits: put, main }
}
