// Plays the tests of a script in Node: node --experimental-vm-modules play.mjs text PLAN MODULES, or play.mjs jz PLAN MODULE for JZ's module on V8.
import fs from 'node:fs'
import vm from 'node:vm'
import { play } from './steps.mjs'

const [how, planFile, file] = process.argv.slice(2), plan = JSON.parse(fs.readFileSync(planFile, 'utf8'))
const settled = async () => { for (let i = 0; i < 3; i++) await new Promise(r => setImmediate(r)) }
// The line of the script that called.
const place = () => new Error().stack.split('\n').map(l => l.match(/(\.{1,2}\/[^():]*):(\d+):\d+\)?$/)).find(Boolean)

const load = how === 'text' ? async (host, now) => {
  const modules = JSON.parse(fs.readFileSync(file, 'utf8')), context = vm.createContext({ $host: host, $now: now }), made = {}
  vm.runInContext(plan.prelude, context)
  const get = (name) => made[name] ??= new vm.SourceTextModule(modules[name], { context, identifier: name })
  const main = get('game:main')
  await main.link(name => get(name)); await main.evaluate()
  return main.namespace
} : async (host, now) => {
  const { instantiate } = await import('jz/interop')
  Date.now = now
  const module = new WebAssembly.Module(fs.readFileSync(file)), names = WebAssembly.Module.imports(module).filter(i => i.module === 'host').map(i => i.name)
  const { exports } = instantiate(module, { imports: { host: Object.fromEntries(names.map(n => { const [, name, count] = n.match(/^(.*)\$(\d+)$/); return [n, (...a) => host(name, ...a.slice(0, +count))] })) } })
  return exports
}

fs.writeSync(1, await play(plan, load, settled, how === 'text' ? place : undefined))
process.exit(0)
