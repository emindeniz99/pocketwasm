// The commands as an author meets them: what they say, on which line, and with which exit code. And whether check.mjs notices what it is there for.
import { execFile } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { promisify } from 'node:util'
const here = path.dirname(fileURLToPath(import.meta.url)), folder = fs.mkdtempSync(path.join(os.tmpdir(), 'scripts-'))
const game = `declare module "game" {\n  export interface Box { id: string }\n  export function say(text: string): void\n  export function open(box: Box): boolean\n  export function when(): Date\n  export function ask(text: string): Promise<string>\n}\n`
let right = 0, wrong = 0
const start = promisify(execFile), all = []
const run = async (tool, files, ...a) => {
  const at = fs.mkdtempSync(path.join(folder, 'a'))
  for (const [name, text] of Object.entries({ 'game.d.ts': game, ...files })) { fs.mkdirSync(path.dirname(path.join(at, name)), { recursive: true }); fs.writeFileSync(path.join(at, name), text) }
  const r = await start(process.execPath, [path.join(here, '..', tool), ...a], { cwd: at }).catch(e => e)
  return { code: r.code ?? 0, text: r.stdout + r.stderr }
}
const is = (what, start, code, ...texts) => { all.push(async () => {
  const r = await start(), missing = texts.filter(t => !r.text.includes(t))
  if (r.code === code && !missing.length) right++
  else { wrong++; console.log(`WRONG ${what}: code ${r.code}, without ${JSON.stringify(missing)}\n${r.text.slice(0, 800)}`) }
}) }
const build = (text, name = 'a.ts', more = {}) => () => run('build.mjs', { [name]: text, ...more }, name)

is('JavaScript', build('export function f(x) { return x * 2 }', 'a.js'), 0, 'a.wasm: ')
is('files of its own', build('import { two } from "./lib/two.ts"\nexport function f(): number { return two }', 'a.ts', { 'lib/two.ts': 'import { one } from "./one.ts"\nexport const two: number = one + 1', 'lib/one.ts': 'export const one = 1' }), 0)
is('a wrong type', build('import { say } from "game"\nexport function f(): void {\n  say(3)\n}'), 1, "a.ts:3:7: error: Argument of type 'number'")
is('a mistake in another file', build('import { two } from "./lib/two.ts"\nexport function f(): number { return two() }', 'a.ts', { 'lib/two.ts': 'export function two(): number {\n  return Object.getPrototypeOf({})\n}' }), 1, 'lib/two.ts:2:')
is('syntax', build('export function f() {\n  return (\n}', 'a.js'), 1, 'a.js:3:1: error')
is('nothing to call', build('let a = 1\nexport {}'), 1, 'exports no function')
is('a value', build('export const f = 3'), 1, 'a script can only export functions')
is('enum', build('enum A { B }\nexport function f(): number { return A.B }'), 1, 'a.ts:1:')
is('a package', build('import x from "typescript"\nexport function f(): void { x }'), 1, 'a.ts:1:')
is('a file that is not there, said once', async () => { const r = await build('import "./none.ts"\nexport function f(): void { }')(); return { ...r, text: `${r.text.split('a.ts:1:8: ').length - 1} times` } }, 1, '1 times')
is('Node', build('import fs from "node:fs"\nexport function f(): void { fs }'), 1, 'a.ts:1:')
is('no such function', build('import { sey } from "game"\nexport function f(): void { sey("a") }'), 1, 'a.ts:1:10')
is('no such global', build('export function f(): void { document.title = "a" }'), 1, 'a.ts:1:29')
is('no such global in JavaScript', build('export function f() { return document.title }', 'a.js'), 1, 'document does not exist')
is('a Date from the game', build('import { when } from "game"\nexport function f(): number { return when().getTime() }'), 1, 'game.d.ts:', 'Date cannot go')
is('import *', build('import * as game from "game"\nexport function f(): void { game.say("a") }'), 1, 'a.ts:1:1: error: name what you import')
is('a warning does not stop it', build('import { say } from "game"\nexport function f(s: string): void { say(s.toUpperCase()) }'), 0, 'a.ts:2:44: warning: toUpperCase')

const check = (text, tests, game = {}, name = 'a.ts') => () => run('check.mjs', { [name]: text, 'a.test.json': JSON.stringify({ game, tests: tests.map(steps => ({ steps })) }) }, name)
is('a difference', check('import { say } from "game"\nexport function f(s: string): void {\n  say(s.toUpperCase())\n}', [[{ call: 'f', with: ['größe'] }]]), 1, 'DIFFERENT test 1, step 1, a.ts:3', 'Node: say("GRÖSSE")', 'JZ on PocketWasm: say("GRößE")', 'JZ compiles this otherwise')
is('last digits', check('export function f(x: number): number { return Math.sin(x) }', [[{ call: 'f', with: [12345.678] }]]), 0, 'last digits test 1')
is('names of the glue', build('export function glue_put(): void { }'), 1, 'glue_put: names with glue_ belong to')
const theirs = ['answer', 'put', 'plain', 'check', 'failed', 'log', 'error', 'after', 'cancel', 'first', 'next', 'word', 'line', 'waiting']
is('functions of the game with names that the glue had', () => run('check.mjs', { 'game.d.ts': `declare module "game" {\n${theirs.map(n => `  export function ${n}(x: number): number\n`).join('')}}\n`,
  'a.ts': `import { ${theirs.join(', ')} } from "game"\nexport function f(): string { return [${theirs.map((n, i) => `${n}(${i})`).join(', ')}].join() }`, 'a.test.json': JSON.stringify({ game: Object.fromEntries(theirs.map((n, i) => [n, i + 100])), tests: [{ steps: [{ call: 'f', gives: theirs.map((_, i) => i + 100).join() }] }] }) }, 'a.ts'), 0, 'can go to players')
is('functions of the script with these names', () => run('check.mjs', { 'a.ts': theirs.map((n, i) => `export function ${n}(): number { return ${i} }\n`).join(''), 'a.test.json': JSON.stringify({ tests: [{ steps: theirs.map((n, i) => ({ call: n, gives: i })) }] }) }, 'a.ts'), 0, 'can go to players')
is('expectations', check('import { say, open } from "game"\nexport function f(): boolean { say("a"); return open({ id: "x" }) }', [[{ call: 'f', gives: false, game: [['say', 'b'], ['open', { id: 'x' }]] }]], { open: true }), 1, 'step 1: should give false and gives true', 'should call say("b") and calls say("a")')
is('expected errors', check('import { say } from "game"\nexport function f(): void { say("a") }', [[{ call: 'f', throws: 'no voice' }]], { say: { error: 'no voice' } }), 0, 'can go to players')
is('an error that nobody expects', check('export function f(): void { throw new Error("oh") }', [[{ call: 'f' }]]), 1, 'should end well and throws Error: oh')
is('the clock', check('export function f(): string { return new Date().toISOString() + Date.now() }', [[{ wait: 60 }, { call: 'f', gives: '2027-01-01T12:01:00.000Z1798804860000' }]]), 0, 'can go to players')
is('answers', check('import { ask, say } from "game"\nexport async function f(): Promise<void> { const a = await ask("1"), b = await ask("2"); say(a + b); throw new Error("later") }', [[{ call: 'f' }, { answer: 'x' }, { answer: 'y', game: [['say', 'xy']], throws: 'later' }]]), 0, 'can go to players')
is('JavaScript with JSDoc', check('import { open } from "game"\n/** @param {{ id: string }} box @param {string[]} [more] @returns {{ got: boolean, n: number }} */\nexport function f(box, more = []) {\n  return { got: open(box), n: more.length }\n}', [[{ call: 'f', with: [{ id: 'x' }, ['a']], gives: { got: true, n: 1 }, game: [['open', { id: 'x' }]] }, { call: 'f', with: [{ id: 'y' }], gives: { got: true, n: 0 } }]], { open: true }, 'a.js'), 0, 'can go to players')
is('JavaScript without types', check('export function f(a, b) { return [a, b, a + b] }\nexport function g(s) { return s + "!" }\nexport function h() {}', [[{ call: 'f', with: [1, 2], gives: [1, 2, 3] }, { call: 'f', with: ['x', 'yz1234567'], gives: ['x', 'yz1234567', 'xyz1234567'] }, { call: 'g', with: ['Größe'], gives: 'Größe!' }, { call: 'h' }]], {}, 'a.js'), 0, 'can go to players')
// JzScript lets JZ clear its memory in scripts with promises too, which JZ's own bridge does not: many calls, answers far apart, and what they keep has to stay whole.
is('memory with promises', check(`import { ask, say } from "game"
interface Row { id: number; text: string; tags: string[]; next?: Row }
let rows = new Map<string, Row>(), last: Row | undefined
export async function add(id: number): Promise<void> {
  const mine: Row = { id, text: "row " + id + " ä".repeat(id % 50), tags: Array.from({ length: 200 }, (_, i) => "tag " + (i * id)) }
  if (id % 3 === 0) mine.next = last
  rows.set("r" + (id % 40), mine)
  last = mine
  const answer = await ask("about " + mine.text)
  await Promise.all([1, 2].map(async n => { await null; mine.tags = mine.tags.map(t => t + n).slice(0, 50) }))
  if (rows.get("r" + (id % 40)) === mine) rows.set("r" + (id % 40), { ...mine, text: mine.text + answer })
  say(mine.text + mine.tags[id % 50] + answer)
}
export function sum(): string { let n = 0, s = ""; for (const [k, r] of rows) { n += r.id * r.tags.length + (r.next?.id ?? 0); s += k + r.text.length + r.tags.at(-1) } return n + s }`,
[Array.from({ length: 1200 }, (_, i) => i % 4 === 3 ? { answer: 'answer ' + i } : i % 100 === 98 ? { call: 'sum' } : { call: 'add', with: [i] })]), 0, 'can go to players')
// The first one builds the C# program that the others use. Then as many at a time as there are processors.
await all.pop()()
await Promise.all(Array.from({ length: os.availableParallelism() }, async () => { while (all.length) await all.pop()() }))
fs.rmSync(folder, { recursive: true })
console.log(`commands: ${right} right, ${wrong} wrong`)
process.exit(wrong ? 1 : 0)
