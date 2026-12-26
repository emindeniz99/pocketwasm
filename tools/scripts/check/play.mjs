// Plays the tests of a script in Node: node --experimental-vm-modules play.mjs text PLAN MODULES, or play.mjs jz PLAN MODULE for JZ's module on V8.
// It writes the same lines as Program.cs, and does what csharp/Script.cs does for timers, errors and answers.
import fs from 'node:fs'
import vm from 'node:vm'

const [how, planFile, file] = process.argv.slice(2), plan = JSON.parse(fs.readFileSync(planFile, 'utf8')), lines = []
const wire = (v) => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? { number: Object.is(v, -0) ? '-0' : String(v) } : v instanceof Uint8Array || Object.prototype.toString.call(v) === '[object Uint8Array]' ? { bytes: Buffer.from(v).toString('base64') } : v ?? null
const plain = (v) => v === null || typeof v !== 'object' ? v : v.bytes !== undefined ? new Uint8Array(Buffer.from(v.bytes, 'base64')) : Number(v.number)
const write = (...all) => { lines.push(JSON.stringify(all.map(wire))) }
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

for (const test of plan.tests) {
  const timers = [], asked = [], counts = {}
  let time = 0, error, failed, script
  const host = (name, ...a) => {
    switch (name) {
      case '$after': timers.push({ id: a[0], due: time + a[1] }); return null
      case '$cancel': { const i = timers.findIndex(t => t.id === a[0]); if (i >= 0) timers.splice(i, 1); return null }
      case '$error': return error
      case '$first': return 1
      case '$fail': failed ??= a; return null
      case '$log': write('log', ...a); return null
    }
    const answers = test.game[name], id = plan.later[name]
    if (id !== undefined) { asked.push(a[id]); a[id] = null }
    const at = how === 'text' && place()
    write('game', name, ...a)
    if (at) lines.push(JSON.stringify(['at', at[1], +at[2]]))
    const r = answers.length ? answers[Math.min(counts[name] = (counts[name] ?? -1) + 1, answers.length - 1)] : null
    if (r?.error !== undefined) { error = r.error; return undefined }
    return plain(r)
  }
  const call = async (name, ...a) => {
    const r = script[name](...a)
    await settled()
    const e = failed; failed = undefined
    if (!e) return r
    if (r === undefined) throw e
    write('unhandled', ...e); return r
  }
  const attempt = async (act) => {
    try { write('gives', await act()) }
    catch (e) { if (Array.isArray(e)) write('throws', ...e); else { write('breaks', e?.name ?? 'Error', String(e?.message ?? e)); if (!script) return } }
  }
  write('test', test.name)
  await attempt(async () => { script = await load(host, () => plan.clock + time); await settled(); return null })
  for (const step of test.steps) {
    write('step')
    if (!script) break
    if (step.call) await attempt(() => call(step.call, ...step.with.map(plain)))
    else if (step.wait !== undefined) await attempt(async () => {
      const end = time + step.wait
      for (;;) {
        const first = timers.filter(t => t.due <= end).reduce((a, b) => a && a.due <= b.due ? a : b, null)
        if (!first) break
        timers.splice(timers.indexOf(first), 1); time = Math.max(time, first.due)
        await call('$answer', first.id, null)
      }
      time = end; return null
    })
    else if (!asked.length) write('breaks', 'Test', 'nobody asked')
    else await attempt(async () => { await call('$answer', asked.shift(), plain(step.answer)); return null })
  }
}
fs.writeSync(1, lines.join('\n') + '\n')
process.exit(0)
