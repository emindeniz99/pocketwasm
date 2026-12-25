// Whether each rule says what rules/differences.ts expects, on that line and nowhere else, and whether JZ really refuses the lines with an error or gives something else for those with a warning.
import fs from 'node:fs'
import { fileURLToPath } from 'node:url'
import { bundle } from '../bundle.mjs'
const file = fileURLToPath(new URL('rules/differences.ts', import.meta.url)), lines = fs.readFileSync(file, 'utf8').split('\n'), { messages } = bundle(file)
let wrong = 0, right = 0
lines.forEach((line, i) => {
  if (i === 0) return
  const want = line.match(/ \/\/ ([!?]) (.*)$/), got = messages.filter(m => m.line === i + 1 && m.file.endsWith('differences.ts'))
  const good = want ? got.length === 1 && got[0].level === (want[1] === '!' ? 'error' : 'warning') && got[0].text.includes(want[2]) : got.length === 0
  if (good) { right++; return }
  wrong++; console.log(`WRONG line ${i + 1}: ${line.trim()}\n  got: ${got.map(m => m.level + ' ' + m.text).join('; ') || 'nothing'}`)
})
console.log(`rules: ${right} lines right, ${wrong} wrong`)
process.exit(wrong ? 1 : 0)
