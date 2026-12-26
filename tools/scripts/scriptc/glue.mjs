// The code between a script and the game, for scriptc. A library of scriptc takes numbers and texts and gets only a number back from C#, so here each value is a text whose first letter says what it is:
// 0 null, T and F, n a number, t a text or JSON, b bytes as characters, x an error. C# keeps the text that it gives, and the script fetches it, three characters in one number.
import ts from 'typescript'
import { hostNames } from '../glue.mjs'

const read = (k, x, type) => {
  const one = { number: `Number(${x}.slice(1))`, text: `${x}.slice(1)`, boolean: `${x} === "T"`, bytes: `toBytes(${x})`, json: `(JSON.parse(${x}.slice(1)) as ${type})` }[k.is]
  return k.maybe || k.optional ? `(${x} === "0" ? ${k.optional ? 'undefined' : 'null'} : ${one})` : `(${one})`
}
const write = (k, x) => {
  const one = { number: `fromNumber(${x})`, text: `"t" + ${x}`, boolean: `(${x} ? "T" : "F")`, bytes: `fromBytes(${x})`, json: `"t" + JSON.stringify(${x})` }[k.is]
  return k.maybe || k.optional ? `(${x} === null || ${x} === undefined ? "0" : ${one})` : one
}

/** The files beside the script, and the profile for scriptc. */
export function writeTyped({ checker, game }, functions, main) {
  const { theirs, ours } = functions, messages = [], body = game?.statements.find(s => ts.isModuleDeclaration(s) && s.name.text === 'game')?.body
  const bad = (f, what) => { messages.push({ level: 'error', text: `${f.name}: ${what}` }) }
  for (const f of theirs) if (f.result.is === 'promise') bad(f, 'scriptc knows no promises in a module for games: give the function a callback in game.d.ts, or use JZ')
  for (const f of ours) if (f.result.is === 'promise') bad(f, 'scriptc knows no async functions in a module for games')
  for (const f of [...theirs, ...ours]) if ([...f.parameters, f.result].some(k => k.is === 'any')) bad(f, 'scriptc needs a type for each value, and any is none')
  if (messages.length) return { messages }

  // scriptc takes only letters, digits and _ in a name: $after$2 is _after_2 here.
  const names = hostNames(functions).map(n => n.replaceAll('$', '_'))
  const start = `${names.map(n => { const count = +n.match(/\d+$/)[0]; return `declare function ${n}(${Array.from({ length: count }, (_, i) => `a${i}: string`).join(', ')}): number` }).join('\n')}
declare function _char(at: number): number
type Run = (value: string) => void
let next = 1
const waiting = new Map<number, Run>()
export const put = (run: Run): string => { const id = next++; waiting.set(id, run); return "n" + String(id) }
export const fetch = (length: number): string => {
  if (length < 0) throw new Error(fetch(_error_0()).slice(1))
  let s = ""
  for (let i = 0; i < length; i += 3) { let three = _char(i); for (let k = i; k < i + 3 && k < length; k++) { s += String.fromCharCode(three % 65536); three = Math.floor(three / 65536) } }
  return s
}
export const setTimeout = (run: () => void, ms?: number): number => { const id = next++; waiting.set(id, () => { run() }); _after_2("n" + String(id), "n" + String(ms !== undefined && ms > 0 ? ms : 0)); return id }
export const setInterval = (run: () => void, ms?: number): number => {
  const id = next++, every = "n" + String(ms !== undefined && ms > 1 ? ms : 1)
  const again: Run = () => { waiting.set(id, again); _after_2("n" + String(id), every); run() }
  waiting.set(id, again); _after_2("n" + String(id), every); return id
}
export const clearTimeout = (id: number | undefined): void => { if (id !== undefined && waiting.delete(id)) _cancel_1("n" + String(id)) }
export const clearInterval = clearTimeout
export const answer = (id: number, value: string): void => { const run = waiting.get(id); if (run) { waiting.delete(id); run(value) } }
export const toBytes = (s: string): Uint8Array => { const r = new Uint8Array(s.length - 1); for (let i = 0; i < r.length; i++) r[i] = s.charCodeAt(i + 1); return r }
export const fromNumber = (n: number): string => n === 0 && 1 / n < 0 ? "n-0" : "n" + String(n)
export const fromBytes = (b: Uint8Array): string => { let s = "b"; for (let i = 0; i < b.length; i++) s += String.fromCharCode(b[i]!); return s }
const word = (v: unknown): string => typeof v === "string" ? v : v instanceof Error ? v.name + ": " + v.message : typeof v === "object" && v !== null ? JSON.stringify(v) : String(v)
const line = (level: string, all: unknown[]): void => { let s = ""; for (let i = 0; i < all.length; i++) s += (i > 0 ? " " : "") + word(all[i]); _log_2("t" + level, "t" + s) }
export const console = { log: (...all: unknown[]): void => { line("log", all) }, warn: (...all: unknown[]): void => { line("warn", all) }, error: (...all: unknown[]): void => { line("error", all) } }
export const failed = (e: unknown): string => { if (e instanceof Error) _fail_2("t" + e.name, "t" + e.message); else _fail_2("tError", "t" + word(e)); return "x" }
`
  const out = [`import { fetch, fromBytes, fromNumber, put, toBytes } from "./game.start.ts"`, ...theirs.map(f => names.find(n => n.replace(/_\d+$/, '') === f.name)).map(n => `declare function ${n}(${Array.from({ length: +n.match(/\d+$/)[0] }, (_, i) => `a${i}: string`).join(', ')}): number`)]
  for (const s of body?.statements ?? []) {
    if (!ts.isFunctionDeclaration(s)) { out.push(s.getText(game).replace(/^(?!export\b)/, 'export ')); continue }
    const f = theirs.find(f => f.name === s.name.text)
    if (!f) continue
    const named = names.find(n => n.replace(/_\d+$/, '') === f.name)
    const values = f.parameters.map((p, i) => {
      const name = s.parameters[i].name.getText(game)
      if (p.is !== 'callback') return write(p, name)
      const type = ts.isFunctionTypeNode(s.parameters[i].type) ? s.parameters[i].type.parameters[0]?.type?.getText(game) : 'unknown'
      return p.of.is === 'void' ? `put(() => { ${name}() })` : `put((v: string) => { ${name}(${read(p.of, 'v', type)}) })`
    })
    const type = s.type?.getText(game) ?? 'void'
    out.push(`export function ${f.name}(${s.parameters.map(p => p.getText(game)).join(', ')}): ${type} { const r = fetch(${named}(${values.join(', ')})); ${f.result.is === 'void' ? '' : `return ${read(f.result, 'r', type)}`} }`)
  }
  const types = (f) => { const s = checker.getExportsOfModule(checker.getSymbolAtLocation(main)).find(x => x.name === f.name), call = checker.getTypeOfSymbolAtLocation(s, main).getCallSignatures()[0]; return call.parameters.map(p => checker.typeToString(checker.getNonNullableType(checker.getTypeOfSymbolAtLocation(p, main)), main, ts.TypeFormatFlags.InTypeAlias | ts.TypeFormatFlags.NoTruncation)) }
  const last = [`import { answer, failed, fromBytes, fromNumber, toBytes } from "./game.start.ts"`]
  last.push(`import { ${ours.map(f => `${f.name} as $${f.name}`).join(', ')} } from ${JSON.stringify('./' + main.fileName.split('/').pop())}`)
  for (const f of ours) {
    const wanted = types(f), a = f.parameters.map((_, i) => 'a' + i)
    // JSON.parse gets the type of the parameter from the function itself, so types that the script does not export are no matter.
    f.parameters.forEach((p, i) => { if (p.is === 'json') last.push(`type T_${f.name}_${i} = Parameters<typeof $${f.name}>[${i}]`) })
    const call = `$${f.name}(${f.parameters.map((p, i) => read(p, a[i], p.is === 'json' ? `T_${f.name}_${i}` : wanted[i])).join(', ')})`
    last.push(`export function ${f.name}(${a.map(n => n + ': string').join(', ')}): string { try { ${f.result.is === 'void' ? `${call}; return "0"` : `const r = ${call}; return ${write(f.result, 'r')}`} } catch (e) { return failed(e) } }`)
  }
  last.push('export function $answer(id: string, value: string): string { try { answer(Number(id.slice(1)), value); return "0" } catch (e) { return failed(e) } }')
  const profile = {
    profile_format: 1, name: 'script', entry: 'game.main.ts', emission: 'llvm', abi: { prefix: 'script_', init_symbol: 'script_init', sink_register_symbol: 'script_sink', callback_register_symbol: 'script_callback' },
    callbacks: [...names.map(n => ({ name: n, params: Array(+n.match(/\d+$/)[0]).fill('string'), returns: 'f64' })), { name: '_char', params: ['f64'], returns: 'f64' }],
    exports: [...ours.map(f => [f.name, f.parameters.length]), ['$answer', 2]].map(([n, count]) => ({ export: n, symbol: 'script_' + n.replaceAll('$', '_'), params: Array(count).fill('string'), returns: 'string' })),
  }
  return { messages, files: { 'game.start.ts': start, 'game.ts': out.join('\n') + '\n', 'game.main.ts': last.join('\n') + '\n', 'game.json': JSON.stringify(profile) } }
}
