#!/usr/bin/env node
// java.mjs OUT DOOR [--java HOME]... [--quick]: each case of cases.mjs through samples/server/java, and each has to give the bytes of .NET. Then java/Hostile.java: what strangers and mistakes try.
// OUT is that of build.sh. DOOR is that of GAME=tools/server/Door.cs build.sh: there the class of the demo page stands in Java, java/pocketwasm/Cases.java, and gives the same bytes as the one in C#.
// HOME: a JDK to run with, one after the other. Without it, the one that Maven takes. The jar is made for Java 11, and with one of 21 or newer virtual threads ask too.
// Then example/Server.java, at the port 8791.
// --quick: the cases with the door and on one JDK, and nothing else. Without it, also the engine of OUT, four threads at once, and the classes that Maven makes ahead.
// Needs Maven, a JDK, `pnpm install --frozen-lockfile` in tools/scripts, and the SDK of .NET 10.
import { execFileSync, spawn, spawnSync } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { cases } from './cases.mjs'
import { apart, net } from './net.mjs'

const { values, positionals: [out, door] } = parseArgs({ allowPositionals: true, options: { java: { type: 'string', multiple: true }, quick: { type: 'boolean' } } })
const here = path.dirname(fileURLToPath(import.meta.url)), sample = path.join(here, '../../../samples/server/java'), work = fs.mkdtempSync(path.join(os.tmpdir(), 'java-test.'))
const all = cases(), homes = values.java ?? [process.env.JAVA_HOME ?? '']
const tool = (home, name) => home ? path.join(home, 'bin', name) : name
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 900)}`) } }

// As somebody who copied the folder. Each artifact has to have a sum in .mvn/checksums.
function build(name, file, ...more) {
  const to = path.join(work, name)
  fs.cpSync(sample, to, { recursive: true, filter: f => path.basename(f) !== 'target' })
  fs.copyFileSync(path.join(file, 'engine.wasm'), path.join(to, 'src/main/resources/engine.wasm'))
  const r = spawnSync('mvn', ['-q', '-B', 'package', '-Daether.artifactResolver.postProcessor.trustedChecksums.failIfMissing=true', ...more], { cwd: to, encoding: 'utf8' })
  if (r.status) throw new Error(`Maven: ${r.error ?? ''}${r.stdout}${r.stderr}`)
  return [path.join(to, 'target/pocketwasm-server-0.jar'), path.join(to, 'target/lib/*')]
}

try {
  net(out, work, all, { steps: 20e6, megabytes: 32 })
  // For test/Faults/java.py.
  if (process.env.KEEP) for (const one of ['ask', 'net']) fs.cpSync(path.join(work, one), path.join(process.env.KEEP, one), { recursive: true })
  const jars = build('door', door), tests = path.join(work, 'tests')
  execFileSync(tool(homes[0], 'javac'), ['--release', '11', '-encoding', 'UTF-8', '-cp', jars.join(path.delimiter), '-d', tests, ...fs.globSync(path.join(here, 'java/**/*.java'))], { stdio: 'inherit' })
  const java = (home, paths, ...a) => spawnSync(tool(home, 'java'), ['-Xmx900m', '-cp', [...paths, tests].join(path.delimiter), ...a], { encoding: 'utf8', timeout: 900e3, maxBuffer: 1e9 })
  function play(what, home, paths, threads, ...more) {
    const to = fs.mkdtempSync(path.join(work, 'to.')), r = java(home, paths, 'pocketwasm.Cases', path.join(work, 'ask'), to, threads, ...more)
    is(`${what}: every question has an answer`, r.status === 0, r.stdout + r.stderr)
    all.forEach((c, i) => {
      for (let t = 0; t < threads; t++) {
        const file = path.join(to, i + (t ? '.' + t : '.json')), got = fs.existsSync(file) ? fs.readFileSync(file, 'utf8') : 'no answer'
        is(`${c.name}, ${what}: the bytes of .NET`, got === c.net, apart(c.net, got))
      }
    })
  }
  // The example, asked as its README says.
  async function example(home, jars) {
    const server = spawn(tool(home, 'java'), ['-Dport=8791', '-cp', jars.join(path.delimiter), path.join(sample, 'example/Server.java'), path.join(sample, 'example')], { stdio: ['ignore', 'pipe', 'inherit'] })
    try {
      await new Promise((yes, no) => { server.stdout.once('data', yes); server.once('exit', code => no(new Error(`the example ended with ${code}`))) })
      for (const [ask, want] of [
        ['claim?level=12&kills=30&seconds=80&gold=540', '200 {"right":true,"gold":540}'], ['claim?level=12&kills=30&seconds=80&gold=5400', '200 {"right":false,"gold":540}'],
        ['claim?level=12&kills=3000&seconds=80&gold=1', '422 rules.lua:5: so many are not in this level'], ['claim?level=x', '400 a number is missing'], ['claim?level=12&kills=30&seconds=80', '400 a number is missing'], ['claim?level=12&kills=0&seconds=80&gold=', '400 a number is missing'],
        ['buy?thing=potion', '200 {"gold":90}'], ['buy?thing=potion', '200 {"gold":90}'], ['buy?thing=horse', '422 shop.js:4:26: Error: not enough gold for horse'],
      ]) { const r = await fetch('http://127.0.0.1:8791/' + ask), got = `${r.status} ${await r.text()}`; is(`the example: ${ask}`, got === want, got) }
    } finally { server.kill() }
  }
  is('the rules are those of the Worker', fs.readFileSync(path.join(sample, 'example/rules.lua'), 'utf8') === fs.readFileSync(path.join(sample, '../worker/rules.lua'), 'utf8'))

  { // A module that is none of ours: load has to say so, and not wait for ever.
    fs.mkdirSync(path.join(work, 'empty')); fs.writeFileSync(path.join(work, 'empty/engine.wasm'), Buffer.from('0061736d01000000', 'hex'))
    const r = java(homes[0], [path.join(work, 'empty'), ...jars], 'Hostile'); is('a wrong engine.wasm ends the start', r.status === 1 && r.stderr.includes('the engine does not start'), r.stdout + r.stderr)
  }

  for (const home of homes) {
    const before = [right, wrong], version = spawnSync(tool(home, 'java'), ['-version'], { encoding: 'utf8' }).stderr.match(/version "([^"]+)"/)?.[1]
    play('game in Java', home, jars, 1, 'door')
    if (!values.quick) {
      fs.mkdirSync(path.join(work, 'plain'), { recursive: true }); fs.copyFileSync(path.join(out, 'engine.wasm'), path.join(work, 'plain/engine.wasm'))
      play('game in C#', home, [path.join(work, 'plain'), ...jars], 1)
      play('four at once', home, jars, 4, 'door')
      const made = path.join(work, 'ahead')
      if (!fs.existsSync(made)) { const jar = build('ahead', door, '-Pahead'), r = java(home, jar, 'Methods', jar[0]); is('the JVM compiles each method that was made ahead', r.status === 0, r.stdout + r.stderr) }
      play('made ahead', home, [path.join(made, 'target/pocketwasm-server-0.jar'), path.join(made, 'target/lib/*')], 1, 'door')
      const r = java(home, jars, 'Hostile'), said = r.stdout.trim().split('\n'), [, good, bad] = said.at(-1).match(/^hostile: (\d+) right, (\d+) wrong$/) ?? [0, 0, 1]
      right += +good; wrong += +bad
      if (r.status) console.log(r.stdout + r.stderr)
    }
    if (!values.quick) await example(home, jars)
    console.log(`Java ${version}: ${right - before[0]} right, ${wrong - before[1]} wrong`)
  }
} finally { fs.rmSync(work, { recursive: true }) }
console.log(`java: ${right} right, ${wrong} wrong`)
process.exit(wrong ? 1 : 0)
