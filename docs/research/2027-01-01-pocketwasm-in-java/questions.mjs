// questions.mjs REPOSITORY FOLDER: writes the question of each case as NUMBER.ask, and names.txt. `dotnet OUT/net/engine.dll FOLDER ANSWERS` gives the answers of .NET.
import fs from 'node:fs'
const { cases } = await import(process.argv[2] + '/tools/server/test/cases.mjs')
const to = process.argv[3]; fs.mkdirSync(to, { recursive: true }); const names = []
cases().forEach((c, i) => {
  const { event, tests, script, language, function: called, arguments: a, clock, seed, steps = 20e6, megabytes = 32 } = c, at = { steps: Math.min(steps, event === undefined ? 20e6 : 4e6), megabytes }
  const q = event === undefined ? { language, name: 'script.' + language, function: called, arguments: a ?? [], clock, seed, ...at } : { tests, steps: at.steps, allSteps: 20e6, megabytes }
  const n = String(i).padStart(3, '0'); names.push(n + ' ' + c.name)
  fs.writeFileSync(`${to}/${n}.ask`, Buffer.concat([Buffer.from(JSON.stringify(q) + '\n'), event === undefined ? Buffer.from(script) : Buffer.from(event, 'base64')]))
})
fs.writeFileSync(to + '/names.txt', names.join('\n'))
