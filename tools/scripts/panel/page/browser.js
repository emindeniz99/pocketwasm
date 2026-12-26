// The script in the browser's own engine, to compare: as text, and JZ's module. It runs in a worker of frame.html, which reaches no network and nothing of the page. { plan, modules, imports, wasm } -> { text, jz } or { error }.
import { instantiate } from 'jz/interop'
import { play } from '../../check/steps.mjs'

// Waits until no promise has anything to do.
const channel = new MessageChannel(), waiting = []
channel.port1.onmessage = () => waiting.shift()()
const settled = async () => { for (let i = 0; i < 2; i++) await new Promise(r => { waiting.push(r); channel.port2.postMessage(0) }) }

const address = (text) => URL.createObjectURL(new Blob([text], { type: 'text/javascript' }))

function asText({ plan, modules, imports }) {
  const names = {}
  const load = async (host, now) => {
    globalThis.$host = host; globalThis.$now = now
    await import(address(plan.prelude))
    const made = {}, open = new Set()
    // Each test gets new modules, because an address is loaded once.
    const make = (name) => {
      if (made[name]) return made[name]
      if (open.has(name)) throw new Error('files that import each other cannot be compared here: check.mjs can')
      open.add(name)
      let text = modules[name]
      for (const { name: other, pos } of [...imports[name]].sort((a, b) => b.pos - a.pos)) text = text.slice(0, pos) + make(other) + text.slice(pos + other.length)
      made[name] = address(text); names[made[name]] = name
      return made[name]
    }
    return import(make('game:main'))
  }
  const place = () => new Error().stack.split('\n').map(l => l.match(/(blob:[^\s():]*(?::\/\/[^\s():]*)?(?::\d+)?\/[0-9a-f-]+):(\d+):\d+/)).filter(Boolean).map(m => [, names[m[1]], m[2]]).find(m => m[1]?.startsWith('.'))
  return play(plan, load, settled, place)
}

function asModule({ plan, wasm }) {
  const own = Date.now, module = new WebAssembly.Module(wasm), names = WebAssembly.Module.imports(module).filter(i => i.module === 'host').map(i => i.name)
  return play(plan, async (host, now) => {
    Date.now = now
    return instantiate(module, { imports: { host: Object.fromEntries(names.map(n => { const [, name, count] = n.match(/^(.*)\$(\d+)$/); return [n, (...a) => host(name, ...a.slice(0, +count))] })) } }).exports
  }, settled).finally(() => { Date.now = own })
}

addEventListener('message', async ({ data }) => {
  try { const jz = await asModule(data); postMessage({ jz, text: await asText(data) }) }
  catch (e) { postMessage({ error: String(e?.message ?? e) }) }
})
postMessage({ ready: true })
