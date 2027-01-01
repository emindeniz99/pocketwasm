// .NET, the measure for the others.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'

/** Writes the question of each case into work/ask, asks OUT/net, and puts the answer into the case as net. most: the limits of who shall give the same, and each case has as at what it may use of them. */
export function net(out, work, all, most) {
  fs.mkdirSync(path.join(work, 'ask')); fs.mkdirSync(path.join(work, 'net'))
  all.forEach((c, i) => {
    const { event, tests, script, language, name, function: called, arguments: a, clock, seed, steps = most.steps, megabytes = most.megabytes } = c, at = { steps: Math.min(steps, event === undefined ? most.steps : most.steps / 5), megabytes: Math.min(megabytes, most.megabytes) }
    c.at = at
    const question = event === undefined ? { language, name: 'script.' + language, function: called, arguments: a ?? [], clock, seed, ...at } : { tests, steps: at.steps, allSteps: most.steps, megabytes: at.megabytes }
    fs.writeFileSync(path.join(work, 'ask', i + '.ask'), Buffer.concat([Buffer.from(JSON.stringify(question) + '\n'), event === undefined ? Buffer.from(script) : Buffer.from(event, 'base64')]))
  })
  execFileSync('dotnet', [path.join(out, 'net/engine.dll'), path.join(work, 'ask'), path.join(work, 'net')], { stdio: 'inherit' })
  all.forEach((c, i) => { c.net = fs.readFileSync(path.join(work, 'net', i + '.json'), 'utf8') })
}

/** Where two texts begin to differ. */
export const apart = (a, b) => { let i = 0; while (i < a.length && a[i] === b[i]) i++; return `\n  ${JSON.stringify(a.slice(Math.max(0, i - 60), i + 120))}\n  ${JSON.stringify(b.slice(Math.max(0, i - 60), i + 120))}` }
