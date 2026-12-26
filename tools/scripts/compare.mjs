// What the tests of a script ask, and where two engines differ. It asks for nothing of Node, so it runs in a browser too.
import { place } from './lines.mjs'

// Date without arguments and Date.now follow the clock of the test. Everything else is the engine's own.
const prelude = `{ const Real = Date, now = $now; globalThis.Date = class Date extends Real { constructor(...a) { if (a.length) super(...a); else super(now()) } static now() { return now() } } }`

const wire = (v) => Object.is(v, -0) ? { number: '-0' } : v
// A value of the test file as C# gives it: lists and objects as JSON, where the type says so.
const cross = (k, v) => v === undefined || v === null ? null : k.is === 'json' || k.is === 'any' && typeof v === 'object' && v.bytes === undefined ? JSON.stringify(v) : wire(v)

/** What the players need: the tests with each value in the form in which it crosses. */
export function plan(tests, { theirs, ours, unused }) {
  const wrong = [], later = {}, known = new Map([...theirs, ...ours].map(f => [f.name, f])), waits = {}
  for (const f of theirs) {
    const at = f.result.is === 'promise' ? f.parameters.length : f.parameters.findIndex(p => p.is === 'callback')
    if (at >= 0) { later[f.name] = at; waits[f.name] = f.result.is === 'promise' ? f.result.of : f.parameters[at].of }
  }
  const answers = (name, v, where) => {
    const f = theirs.find(f => f.name === name)
    if (!f) { wrong.push(`${where}: game.d.ts has no function ${name}`); return [] }
    const one = (v) => v?.error !== undefined ? { error: String(v.error) } : cross(f.result.is === 'promise' ? { is: 'void' } : f.result, v)
    return v?.each ? v.each.map(one) : [one(v)]
  }
  const list = tests.tests.map((t, i) => {
    const name = t.name ?? 'test ' + (i + 1), game = Object.fromEntries(theirs.map(f => [f.name, []]))
    for (const [k, v] of Object.entries({ ...tests.game, ...t.game })) if (!unused.includes(k)) game[k] = answers(k, v, name)
    for (const f of theirs) if (!game[f.name].length && !later[f.name] && !['void', 'any'].includes(f.result.is) && !f.result.maybe) wrong.push(`${name}: say in "game" what ${f.name} gives`)
    const steps = t.steps.map((s, j) => {
      if (s.wait !== undefined) return { wait: s.wait * 1000 }
      if (s.answer !== undefined) return { answer: s.answer !== null && typeof s.answer === 'object' && s.answer.bytes === undefined ? JSON.stringify(s.answer) : wire(s.answer) }
      const f = ours.find(f => f.name === s.call)
      if (!f) { wrong.push(`${name}, step ${j + 1}: the script exports no function ${s.call}`); return { wait: 0 } }
      return { call: s.call, with: f.parameters.map((p, k) => cross(p, s.with?.[k])) }
    })
    return { name, game, steps }
  })
  return { clock: Date.parse(tests.clock ?? '2027-01-01T12:00:00Z'), prelude, later, tests: list, wrong }
}

/** The tests and one more: the event as it begins for players, with its own settings. The game says there what it says at the top, and what a test says where nothing stands at the top. */
export const withSettings = (tests, settings) => ({ ...tests, tests: [...tests.tests, { name: 'the event with its settings', game: Object.assign({}, ...tests.tests.map(t => t.game ?? {}).reverse(), tests.game), steps: [{ call: 'start', with: [settings] }] }] })

// ---- comparing

const near = (a, b) => a === b || typeof a === 'number' && typeof b === 'number' && Math.abs(a - b) <= 1e-13 * Math.max(Math.abs(a), Math.abs(b))
const open = (v) => { if (typeof v === 'string' && /^[[{]/.test(v)) try { return JSON.parse(v) } catch { } return v }
// 0: the same, 1: only the last digits of a number differ, 2: different.
function apart(a, b) {
  if (a === b) return 0
  a = open(a); b = open(b)
  if (typeof a !== 'object' || typeof b !== 'object' || !a || !b) return near(a, b) ? 1 : 2
  const names = Object.keys(a), other = Object.keys(b)
  return names.join() !== other.join() ? 2 : Math.max(0, ...names.map(k => apart(a[k], b[k])))
}
const say = (e) => {
  if (!e) return 'nothing'
  const [what, ...rest] = e, text = (v) => { v = open(v); return JSON.stringify(v) }
  if (what === 'game') return `${rest[0]}(${rest.slice(1).map(text).join(', ')})`
  if (what === 'gives') return `gives ${text(rest[0])}`
  if (what === 'log') return `writes ${text(rest[1])}`
  const where = e.place ? `, at ${e.place}` : ''
  if (what === 'throws') return `throws ${rest.join(': ')}${where}`
  if (what === 'unhandled') return `throws ${rest.join(': ')}, which nobody catches${where}`
  return `stops: ${rest.join(': ')}${where}`
}

// test -> steps -> events; the first step is the start of the script. steps: how many steps of the core a step of the test took.
/** What a player wrote. names: the files of the script, for the lines that it says. */
export function parse(text, names) {
  const tests = []
  for (const line of text.split('\n')) {
    if (!line) continue
    const e = JSON.parse(line), last = tests.at(-1)
    if (e[0] === 'test') tests.push([[]])
    else if (e[0] === 'step') last.push([])
    else if (e[0] === 'where') { const at = place(e[1], names); if (at) last.at(-1).at(-1).place = `${at.file.replace(/^\.\//, '')}:${at.line}` }
    else if (e[0] === 'at') last.at(-1).at(-1).place = `${e[1].replace(/^\.\//, '')}:${e[2]}`
    else if (e[0] === 'steps') last.at(-1).steps = e[1]
    else last.at(-1).push(e)
  }
  return tests
}

/** Where a trace is not what the tests say. */
export function expectations(tests, trace) {
  const wrong = []
  tests.tests.forEach((t, i) => t.steps.forEach((s, j) => {
    const events = trace[i]?.[j + 1] ?? [], where = `${t.name ?? 'test ' + (i + 1)}, step ${j + 1}`
    // An error after an await has no caller. It counts as one of this step.
    const end = events.find(e => e[0] === 'unhandled') ?? events.at(-1)
    if (s.throws !== undefined ? !['throws', 'unhandled'].includes(end?.[0]) || !end.slice(1).join(': ').includes(s.throws) : s.gives !== undefined ? end?.[0] !== 'gives' || apart(cross({ is: 'any' }, s.gives), end[1]) === 2 : end?.[0] !== 'gives')
      wrong.push(`${where}: should ${s.throws !== undefined ? 'throw ' + s.throws : s.gives !== undefined ? 'give ' + JSON.stringify(s.gives) : 'end well'} and ${say(end)}`)
    let at = 0
    for (const [name, ...a] of s.game ?? []) {
      while (at < events.length && !(events[at][0] === 'game' && events[at][1] === name && a.every((v, k) => apart(cross({ is: 'any' }, v), events[at][k + 2] ?? null) < 2))) at++
      if (at++ >= events.length) wrong.push(`${where}: should call ${name}(${a.map(v => JSON.stringify(v)).join(', ')})${events.some(e => e[1] === name) ? ' and calls ' + events.filter(e => e[1] === name).map(say).join(', ') : ''}`)
    }
  }))
  return wrong
}

/** Where the traces differ from that of Node, or of the engine that runs the text in its place. { differences, digits } */
export function compare(p, all, first = 'Node') {
  const differences = [], digits = [], node = all[first]
  p.tests.forEach((t, i) => {
    for (const [name, trace] of Object.entries(all)) {
      if (name === first) continue
      // After the first difference of a test the rest says nothing new.
      search: for (let j = 0; j < Math.max(node[i].length, trace[i]?.length ?? 0); j++) {
        const a = node[i][j] ?? [], b = trace[i]?.[j] ?? []
        for (let k = 0; k < Math.max(a.length, b.length); k++) {
          const x = a[k], y = b[k], far = !x || !y || x.length !== y.length ? 2 : x[0] === 'breaks' && y[0] === 'breaks' ? 0 : Math.max(...x.map((v, n) => apart(v, y[n])))
          if (far === 0) continue
          const one = { engine: name, test: t.name, step: j, at: x?.place ?? a.slice(0, k).findLast(e => e.place)?.place, node: say(x), other: say(y) }
          if (far === 1) digits.push(one)
          else { differences.push(one); break search }
        }
      }
    }
  })
  return { differences, digits }
}

/** What a difference means for the author. */
export function verdict(differences) {
  const by = (name) => differences.filter(d => d.engine === name).map(d => d.test + d.step + d.other).join('|')
  const core = by('JZ on WasmCore'), v8 = by('JZ on V8'), own = by('our JavaScript engine')
  const out = []
  if (core && core === v8) out.push('JZ compiles this otherwise than JavaScript is. Write the line in another way.')
  else if (core || v8) out.push('JZ\'s module does one thing on WasmCore and another on V8: a fault of WasmCore, of csharp/JzScript.cs or of JZ\'s own bridge. Please report it with this script.')
  if (by('scriptc on WasmCore')) out.push('scriptc compiles this otherwise than JavaScript is, or WasmCore or csharp/ScriptcScript.cs has a fault.')
  if (own) out.push('Our JavaScript engine differs from Node: a fault of csharp-js-engine, or something that the standard leaves open.')
  return out
}

/** What check() found, as lines for the author. */
export const lines = ({ differences, digits, wrong, missing }, first = 'Node') => [
  ...differences.map(d => `DIFFERENT ${d.test}, ${d.step ? 'step ' + d.step : 'start'}${d.at ? `, ${d.at}` : ''}\n  ${first}: ${d.node}\n  ${d.engine}: ${d.other}`),
  ...digits.map(d => `last digits ${d.test}, step ${d.step}${d.at ? `, ${d.at}` : ''}: ${first} ${d.node}, ${d.engine} ${d.other}`),
  ...wrong.map(w => `WRONG ${w}`), ...missing.map(m => `NOT TRIED ${m}`), ...verdict(differences),
]
