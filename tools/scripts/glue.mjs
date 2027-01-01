// The code between a script and the game. It is JavaScript and written anew for each script, from the types in game.d.ts and in the script.
// Only numbers, texts, booleans, null and byte arrays go to C# and come back; lists and objects travel as JSON. The compilers and the engines all run this same text, so a difference between two of them is theirs.
import ts from 'typescript'

export const slash = (p) => p.replaceAll('\\', '/')

/** A mistake of the script: where it is and what to do. level: error, warning. */
export function message(level, node, text, file = node?.getSourceFile(), at = node && file ? file.getLineAndCharacterOfPosition(node.getStart(file)) : null) {
  return { level, file: file?.fileName, line: at ? at.line + 1 : 0, column: at ? at.character + 1 : 0, text }
}

export const outside = (name) => `${name} lies outside of the folder of the script: it can import only files there and in folders below`

/** Reads a script, what it imports, and the types of the game. place says where the files are: { host: what the TypeScript compiler asks for files, globals: the path of globals.d.ts }. */
export function read(script, game, { host, globals }) {
  const options = {
    target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext, moduleResolution: ts.ModuleResolutionKind.Bundler, moduleDetection: ts.ModuleDetectionKind.Force, lib: ['lib.es2023.d.ts'], types: [],
    strict: true, noEmit: true, allowJs: true, checkJs: false, allowImportingTsExtensions: true, erasableSyntaxOnly: true, verbatimModuleSyntax: true, skipLibCheck: true,
    // bundle() says it in its own words.
    noUncheckedSideEffectImports: false,
  }
  const files_ = host(options, script, game)
  const program = ts.createProgram([globals, ...(game ? [game] : []), script], options, files_), checker = program.getTypeChecker()
  const messages = ts.getPreEmitDiagnostics(program).map(d => {
    const at = d.file?.getLineAndCharacterOfPosition(d.start)
    // No such module, or no such file of a reference: say why.
    const name = [2307, 2792, 6053].includes(d.code) && d.file?.text.slice(d.start, d.start + d.length).replace(/^["']|["']$/g, '')
    if (name && files_.isOutside?.(name, d.file.fileName)) return message('error', null, outside(name), d.file, at)
    return { level: 'error', file: d.file?.fileName, line: at ? at.line + 1 : 0, column: at ? at.character + 1 : 0, text: ts.flattenDiagnosticMessageText(d.messageText, ' ') }
  })
  const files = program.getSourceFiles().filter(f => !f.isDeclarationFile && !program.isSourceFileFromExternalLibrary(f))
  return { program, checker, files, globals, host: files_, main: program.getSourceFile(script), game: game && program.getSourceFile(game), messages }
}

// ---- what kind of value a type is

const has = (type, flag) => (type.flags & flag) !== 0
const every = (type, flag) => type.isUnion() ? type.types.every(t => has(t, flag)) : has(type, flag)

function kind(checker, type, node, messages) {
  if (has(type, ts.TypeFlags.Any | ts.TypeFlags.Unknown)) return { is: 'any' }
  if (has(type, ts.TypeFlags.Void | ts.TypeFlags.Undefined | ts.TypeFlags.Never)) return { is: 'void' }
  if (has(type, ts.TypeFlags.Null)) return { is: 'any' }
  const plain = checker.getNonNullableType(type), maybe = plain !== type, name = plain.getSymbol()?.name
  if (every(plain, ts.TypeFlags.NumberLike)) return { is: 'number', maybe }
  if (every(plain, ts.TypeFlags.StringLike)) return { is: 'text', maybe }
  if (every(plain, ts.TypeFlags.BooleanLike)) return { is: 'boolean', maybe }
  if (name === 'Uint8Array') return { is: 'bytes', maybe }
  if (name === 'Promise') return { is: 'promise', of: kind(checker, checker.getTypeArguments(plain)[0], node, messages) }
  const call = plain.getCallSignatures()[0]
  if (call) {
    if (call.parameters.length > 1) messages.push(message('error', node, 'a function that the game calls later takes one value: put several into an object'))
    const one = call.parameters[0]
    return { is: 'callback', of: one ? kind(checker, checker.getTypeOfSymbolAtLocation(one, node), node, messages) : { is: 'void' } }
  }
  if (['Map', 'Set', 'WeakMap', 'WeakSet', 'Date', 'RegExp'].includes(name) || has(plain, ts.TypeFlags.BigIntLike | ts.TypeFlags.ESSymbolLike))
    messages.push(message('error', node, `${checker.typeToString(plain)} cannot go between the script and the game: use numbers, texts, booleans, null, Uint8Array, or lists and objects of these`))
  return { is: 'json', maybe }
}

function signature(checker, name, symbol, node, messages) {
  const call = checker.getTypeOfSymbolAtLocation(symbol, node).getCallSignatures()[0]
  if (!call) return null
  const parameters = call.parameters.map(p => {
    const declared = p.valueDeclaration
    if (declared && ts.isParameter(declared) && declared.dotDotDotToken) messages.push(message('error', declared, 'give a list in place of ...' + p.name))
    const k = kind(checker, checker.getTypeOfSymbolAtLocation(p, declared ?? node), declared ?? node, messages)
    return { ...k, optional: !!(declared && ts.isParameter(declared) && (declared.questionToken || declared.initializer)) }
  })
  return { name, parameters, result: kind(checker, call.getReturnType(), node, messages) }
}

/** The functions of the game (module "game" in game.d.ts) that the script imports, and those that the script exports. isAsked: the script names it in a text, as in has("showView"), so it can live without it. oldest: the version of the game that some players still have. */
export function functions({ checker, main, game, files }, messages, oldest) {
  const used = new Set(files.flatMap(f => f.statements.filter(s => ts.isImportDeclaration(s) && s.moduleSpecifier.text === 'game').flatMap(s => s.importClause?.namedBindings?.elements?.map(e => (e.propertyName ?? e.name).text) ?? [])))
  for (const f of files) for (const s of f.statements) if (ts.isImportDeclaration(s) && s.moduleSpecifier.text === 'game' && s.importClause && !(s.importClause.namedBindings && ts.isNamedImports(s.importClause.namedBindings))) messages.push(message('error', s, 'name what you import: import { ask } from "game"'))
  const of = (symbol, wrong, wanted = () => true) => {
    if (!symbol) return []
    return checker.getExportsOfModule(symbol).filter(s => wanted(s.name)).flatMap(one => {
      const real = one.flags & ts.SymbolFlags.Alias ? checker.getAliasedSymbol(one) : one, node = real.valueDeclaration
      if (!node) return []
      const f = signature(checker, one.name, real, node, messages)
      if (!f) messages.push(message('error', node, wrong(one.name)))
      const since = Number(ts.getJSDocTags(node).find(t => t.tagName.text === 'since')?.comment)
      if (f && since > 1) f.since = since
      return f ? [f] : []
    })
  }
  const ambient = game && checker.getAmbientModules().find(m => m.name === '"game"')
  if (game && !ambient) messages.push(message('error', game, 'game.d.ts needs: declare module "game" { ... }', game))
  const theirs = of(ambient, n => `${n}: the game can only offer functions`, n => used.has(n)), ours = of(checker.getSymbolAtLocation(main), n => `${n}: a script can only export functions, make it export function ${n}()`)
  const texts = new Set(), look = (node) => { if (ts.isStringLiteralLike(node)) texts.add(node.text); ts.forEachChild(node, look) }
  if (used.has('has')) files.forEach(look)
  for (const f of theirs) {
    if (texts.has(f.name)) f.isAsked = true
    if (!(f.since > oldest) || f.isAsked) continue
    const at = files.flatMap(x => x.statements.filter(ts.isImportDeclaration).filter(s => s.moduleSpecifier.text === 'game').flatMap(s => [...s.importClause?.namedBindings?.elements ?? []])).find(e => (e.propertyName ?? e.name).text === f.name)
    messages.push(message('warning', at, `${f.name} came with version ${f.since} of the game, and some players still have version ${oldest}: they do not get this event. Ask has("${f.name}") first when it can do without`))
  }
  for (const f of ours) {
    for (const p of f.parameters) if (p.is === 'promise' || p.is === 'callback') messages.push(message('error', main, `${f.name}: the game cannot give a script a function or a promise`, main))
    if (f.result.is === 'callback') messages.push(message('error', main, `${f.name}: a script cannot give the game a function`, main))
  }
  for (const f of theirs) for (const p of f.parameters) if (p.is === 'promise') messages.push(message('error', game, `${f.name}: the game cannot take a promise`, game))
  for (const f of [...theirs, ...ours]) if (f.name.startsWith('glue_')) messages.push(message('error', theirs.includes(f) ? game : main, `${f.name}: names with glue_ belong to the code between the script and the game: take another one`, theirs.includes(f) ? game : main))
  if (ours.length === 0) messages.push(message('error', main, 'the script exports no function, so the game has nothing to call', main))
  const names = ambient ? checker.getExportsOfModule(ambient).map(s => s.name) : []
  return { theirs, ours, unused: names.filter(n => !used.has(n)) }
}

// ---- the glue

const letters = (n) => Array.from({ length: n }, (_, i) => 'a' + i)

// Code that makes the value of the script from what C# gave, or the other way. A conversion also tells JZ what it is, and so keeps its module small.
// Bytes need it: JZ gives a parameter that only numbers are read from the form of a Float64Array, and leaves it to its bridge in JavaScript to make one.
function take(k, x) {
  const one = { number: `+${x}`, text: `'' + ${x}`, boolean: `${x} === true`, json: `JSON.parse('' + ${x})`, void: 'undefined', bytes: `new Uint8Array(${x})` }[k.is]
  if (!one) return x
  const none = k.optional ? 'undefined' : 'null'
  return k.maybe || k.optional ? `(${x} === null ? ${none} : ${one})` : `(${one})`
}
function give(k, x) {
  if (k.is === 'json') return `JSON.stringify(${x} ?? null)`
  if (k.is === 'any') return `glue_plain(${x})`
  return k.maybe || k.optional ? `(${x} ?? null)` : x
}

// What C# always offers, and how many arguments it takes. The number stands in the name of each import, because a module does not say it: JZ adds one where there is none.
const fixed = [['$after', 2], ['$cancel', 1], ['$error', 0], ['$fail', 2], ['$first', 0], ['$log', 2]]
const there = (f) => `${f.name}$${f.parameters.length + (f.result.is === 'promise' ? 1 : 0)}`
// lines: the script says its line to $fail too.
const own = ({ lines }) => fixed.map(([n, count]) => [n, lines && n === '$fail' ? 3 : count])
export const hostNames = ({ theirs, lines }) => [...own({ lines }).map(([n, count]) => `${n}$${count}`), ...theirs.map(there)]

/** The modules that stand between: "game" is what the script imports, "game:start" goes in front of each file, "game:main" is what C# calls. Their module "host" is C#. */
export function write({ theirs, ours, lines }, main) {
  const start = `import { ${own({ lines }).map(([n, count]) => `${n}$${count} as ${n}`).join(', ')} } from "host"
let glue_next = +$first()
const glue_waiting = new Map()
export const glue_put = (run) => { const id = glue_next++; glue_waiting.set(id, run); return id }
export const setTimeout = (run, ms) => { const id = glue_put(run); $after(id, ms > 0 ? +ms : 0); return id }
export const setInterval = (run, ms) => { const id = glue_next++, every = ms > 1 ? +ms : 1; const again = () => { glue_waiting.set(id, again); $after(id, every); run() }; glue_waiting.set(id, again); $after(id, every); return id }
export const clearTimeout = (id) => { if (glue_waiting.delete(id)) $cancel(id) }
export const clearInterval = clearTimeout
export const glue_answer = (id, value) => { const run = glue_waiting.get(id); if (run) { glue_waiting.delete(id); run(value) } }
export const glue_plain = (v) => v === undefined ? null : typeof v === 'object' && v !== null && !(v instanceof Uint8Array) ? JSON.stringify(v) : v
const glue_word = (v) => typeof v === 'string' ? v : typeof v === 'object' && v !== null ? (v instanceof Error ? v.name + ': ' + v.message : '' + JSON.stringify(v)) : '' + v
const glue_line = (level, all) => { $log(level, all.map(glue_word).join(' ')) }
export const console = { log: (...all) => glue_line('log', all), warn: (...all) => glue_line('warn', all), error: (...all) => glue_line('error', all) }
// The line that runs: lines.mjs.
let glue_where = 0
export const glue_at = (line) => { glue_where = line }
export const glue_now = () => glue_where
export const glue_back = (v, line) => { glue_where = line; return v }
export const glue_failed = (e) => { $fail(e instanceof Error ? '' + e.name : 'Error', e instanceof Error ? '' + e.message : glue_word(e)${lines ? ', glue_where' : ''}) }
export const glue_loose = (p) => { p.then(() => {}, glue_failed) }
export const glue_check = (r) => { if (r === undefined) throw new Error('' + $error()) }
`
  const game = [`import { glue_put, glue_check, glue_plain } from "game:start"`]
  if (theirs.length) game.push(`import { ${theirs.map(f => `${there(f)} as glue_host_${f.name}`).join(', ')} } from "host"`)
  for (const f of theirs) {
    const names = letters(f.parameters.length), later = f.result.is === 'promise'
    const values = f.parameters.map((p, i) => p.is === 'callback' ? `glue_put((v) => { ${names[i]}(${p.of.is === 'void' ? '' : take(p.of, 'v')}) })` : give(p, names[i]))
    const call = (more) => `glue_host_${f.name}(${[...values, ...more].join(', ')})`
    if (later) game.push(`export const ${f.name} = (${names.join(', ')}) => new Promise((yes) => { glue_check(${call([`glue_put((v) => { yes(${take(f.result.of, 'v')}) })`])}) })`)
    else game.push(`export const ${f.name} = (${names.join(', ')}) => { const r = ${call([])}; glue_check(r)${f.result.is === 'void' ? '' : `; return ${take(f.result, 'r')}`} }`)
  }
  const out = [`import { glue_answer, glue_plain, glue_failed, glue_at, glue_now } from "game:start"`, `import { ${ours.map(f => `${f.name} as glue_own_${f.name}`).join(', ')} } from ${JSON.stringify(main)}`]
  const begin = lines ? 'glue_at(0); ' : ''
  for (const f of ours) {
    const names = letters(f.parameters.length), call = `glue_own_${f.name}(${f.parameters.map((p, i) => take(p, names[i])).join(', ')})`
    const does = f.result.is === 'void' ? `${call}; return null` : f.result.is === 'promise' ? `${call}.then(() => {}, glue_failed); return null` : `return ${give(f.result, call)}`
    out.push(`export const ${f.name} = (${names.join(', ')}) => { ${begin}try { ${does} } catch (e) { glue_failed(e); return undefined } }`)
  }
  out.push(`export const $answer = (id, value) => { ${begin}try { glue_answer(+id, value); return null } catch (e) { glue_failed(e); return undefined } }`)
  // For a script that a limit has ended.
  if (lines) out.push('export const $where = () => glue_now()')
  return { 'game:start': start, game: game.join('\n') + '\n', 'game:main': out.join('\n') + '\n' }
}

/** The module "host" for an engine that runs the text: its global $host gets the name and the arguments. */
export const hostText = (functions) => hostNames(functions).map(n => {
  const [, name, count] = n.match(/^(.*)\$(\d+)$/), names = letters(+count)
  return `export const ${n} = (${names.join(', ')}) => $host(${[JSON.stringify(name), ...names].join(', ')})\n`
}).join('')

const mine = new Set(['setTimeout', 'setInterval', 'clearTimeout', 'clearInterval', 'console'])

/** The names of globals.d.ts that a file uses: an import of them goes in front of its first line, so each line keeps its number. */
export function front({ checker, globals }, file, lines) {
  const used = new Set(lines ? ['glue_at', 'glue_now', 'glue_back', 'glue_loose'] : [])
  const visit = (node) => {
    if (ts.isIdentifier(node) && mine.has(node.text)) {
      const symbol = checker.getSymbolAtLocation(node)
      if (symbol?.declarations?.some(d => slash(d.getSourceFile().fileName) === slash(globals))) used.add(node.text)
    }
    ts.forEachChild(node, visit)
  }
  visit(file)
  return used.size ? `import { ${[...used].join(', ')} } from "game:start"; ` : ''
}

/** The way from a folder to a file, both with / and from the root. */
export const relative = (from, to) => {
  const a = from.split('/').filter(Boolean), b = to.split('/').filter(Boolean)
  let same = 0
  while (same < a.length && same < b.length - 1 && a[same] === b[same]) same++
  return [...a.slice(same).map(() => '..'), ...b.slice(same)].join('/').replace(/^(?!\.\.\/)/, './')
}
export const folder = (file) => file.slice(0, Math.max(1, file.lastIndexOf('/')))
