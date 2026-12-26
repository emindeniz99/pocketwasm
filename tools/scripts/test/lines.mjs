// Whether a script that fails says the right line, on each engine, and whether a place in the text with the notes is found again in the author's.
import fs from 'node:fs'
import { fileURLToPath } from 'node:url'
import { check } from '../check.mjs'
import { build } from '../compile.mjs'
import { bundle } from '../disk.mjs'
import { original } from '../lines.mjs'

const file = fileURLToPath(new URL('lines/fails.ts', import.meta.url)), text = fs.readFileSync(file, 'utf8').split('\n'), line = (part) => 'fails.ts:' + (text.findIndex(l => l.includes(part)) + 1)
let right = 0, wrong = 0
const same = (what, got, want) => { if (got === want) right++; else { wrong++; console.log(`WRONG ${what}: ${got} and not ${want}`) } }
const ways = {
  1: line('how === 1'), 2: line('throw new Own'), 3: line('how === 3'), 5: 'other.ts:3',
  // Later: a timer, a promise that nobody waits for, and one after an await.
  6: 'other.ts:3', 7: 'other.ts:3', 8: 'other.ts:3',
  // It called a short function that stands elsewhere, and its line counts again.
  10: line('how === 10'),
  // A short function in a line below its statement.
  9: line('list[x]!'),
}
const got = bundle(file), made = build(got), tests = (list) => ({ game: { coins: 3, pay: { error: 'not enough coins' } }, tests: list.map(n => ({ name: 'way ' + n, steps: [{ call: 'start', with: [+n] }, { wait: 1 }] })) })
const list = Object.keys(ways), r = await check(got, made.wasm, tests(list))
for (const [engine, trace] of Object.entries(r.all)) list.forEach((n, i) => same(`${engine}, way ${n}`, trace[i].flat().find(e => e[0] === 'throws' || e[0] === 'unhandled')?.place, ways[n]))
for (const m of r.missing) console.log('NOT TRIED ' + m)
// Without an end: only the core has a limit.
const end = await check(got, made.wasm, tests([4]), { node: false, limits: { steps: 2000000, megabytes: 16 } })
same('a loop without an end', end.all['JZ on WasmCore'][0].flat().find(e => e[0] === 'breaks')?.place, line('how === 4'))

// The compiler sees the text with the notes in it. What it says is about the author's, so each word is found again, but those that were written anew.
const { modules, edits } = got, name = './fails.ts', words = (s) => [...s.matchAll(/\w+/g)]
modules[name].split('\n').forEach((l, i) => { for (const m of words(l)) if (!m[0].startsWith('glue_') && !['return', 'throw', 'other'].includes(m[0]) && words(text[i]).filter(w => w[0] === m[0]).length === 1 && words(l).filter(w => w[0] === m[0]).length === 1) same(`${m[0]} in line ${i + 1}`, JSON.stringify(original(edits[name].text, edits[name].list, i + 1, m.index + 1)), JSON.stringify({ line: i + 1, column: text[i].search(new RegExp(`\\b${m[0]}\\b`)) + 1 })) })
console.log(`lines: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0)
