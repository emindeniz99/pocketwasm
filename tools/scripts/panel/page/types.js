// What TypeScript knows, for an editor: the words that fit at a place, what a name is, what a call wants, and what is wrong. The panel asks it in tools.js, tools/page in its worker knows.js.
import ts from 'typescript'
import libs from 'typescript-libs'

const words = (parts) => (parts ?? []).map(p => p.text).join(''), said = (d) => d && [words(d.displayParts), words(d.documentation)].filter(Boolean).join('\n')
const kinds = { function: 'function', method: 'method', property: 'property', getter: 'property', const: 'variable', let: 'variable', var: 'variable', parameter: 'variable', 'local var': 'variable', interface: 'interface', type: 'type', class: 'class', keyword: 'keyword' }
const wants = { includeCompletionsForModuleExports: true, quotePreference: 'double' }

/** files: { name: text }, all that belongs to the project. lib: the file of TypeScript with the language itself. Each question names one of the files. */
export function types(files, lib, options) {
  const turns = {}, read = (n) => files[n] ?? libs[n]
  const service = ts.createLanguageService({
    getCompilationSettings: () => ({ target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext, moduleResolution: ts.ModuleResolutionKind.Bundler, moduleDetection: ts.ModuleDetectionKind.Force, lib: [lib], types: [], strict: true, noEmit: true, ...options }),
    getScriptFileNames: () => Object.keys(files), getScriptVersion: (n) => String(turns[n] ?? 0), getScriptSnapshot: (n) => { const text = read(n); return text === undefined ? undefined : ts.ScriptSnapshot.fromString(text) },
    getCurrentDirectory: () => '/', getDefaultLibFileName: () => '/lib/' + lib, fileExists: (n) => read(n) !== undefined, readFile: read,
  })
  return {
    write(name, text) { if (files[name] !== text) { files[name] = text; turns[name] = (turns[name] ?? 0) + 1 } },
    /** entries: those of the file "game" come with their import. */
    words(file, { pos }) {
      const all = service.getCompletionsAtPosition(file, pos, wants), fit = (all?.entries ?? []).filter(e => !e.source || e.source === 'game'), sure = fit.filter(e => e.kind !== 'warning')
      // Behind the end of a text there is nothing to propose.
      if (all?.isGlobalCompletion && /["'`]/.test(files[file][pos - 1])) return { entries: [] }
      // In JavaScript also the names of the whole file, for what has no type.
      return { entries: (sure.length ? sure : fit).map(e => ({ name: e.name, kind: kinds[e.kind], source: e.source, data: e.data, game: e.source === 'game', global: all.isGlobalCompletion && e.sortText >= '15' })) }
    },
    word(file, { pos, word, source, data }) {
      const d = service.getCompletionEntryDetails(file, pos, word, ts.getDefaultFormatCodeSettings('\n'), source, wants, data)
      return { text: said(d), changes: d?.codeActions?.[0]?.changes.filter(c => c.fileName === file).flatMap(c => c.textChanges).map(c => ({ from: c.span.start, to: c.span.start + c.span.length, insert: c.newText })) }
    },
    what(file, { pos }) {
      const d = service.getQuickInfoAtPosition(file, pos)
      return d ? { text: said(d), from: d.textSpan.start, to: d.textSpan.start + d.textSpan.length } : {}
    },
    /** The call around a place: what it wants, and which of that the place is. */
    call(file, { pos }) {
      const all = service.getSignatureHelpItems(file, pos, {}), one = all?.items[all.selectedItemIndex]
      return one ? { before: words(one.prefixDisplayParts), wants: one.parameters.map(p => words(p.displayParts)), after: words(one.suffixDisplayParts), now: all.argumentIndex, text: words(one.documentation) } : {}
    },
    /** What is wrong, and the text as TypeScript read it. */
    mistakes(file) {
      const source = service.getProgram().getSourceFile(file), broken = service.getSyntacticDiagnostics(file)
      return { source, isBroken: broken.length > 0, mistakes: [...broken, ...broken.length ? [] : service.getSemanticDiagnostics(file)].map(d => { const { line, character } = source.getLineAndCharacterOfPosition(d.start); return { line: line + 1, column: character + 1, length: d.length, level: 'error', text: ts.flattenDiagnosticMessageText(d.messageText, '\n') } }) }
    },
  }
}
