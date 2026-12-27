// make.mjs TOOL.wasm QUICKJS.wasm LIBRARY.js OUT.wasm: what Started.cs does on a device, on the machine that builds the scripts, with V8. The game gives the function `log`; the start may not call it.
import { readFileSync, writeFileSync } from 'node:fs'
const [toolFile, file, library, out] = process.argv.slice(2), utf8 = new TextEncoder(), text = new TextDecoder(), t0 = performance.now()

let running
const exported = (at, length) => running.exports[text.decode(new Uint8Array(tool.exports.memory.buffer, at, length))]
const { instance: tool } = await WebAssembly.instantiate(readFileSync(toolFile), {
  state: {
    global: (at, length, kind) => BigInt(exported(at, length).value), // QuickJS has one, of 32 bits
    size: (at, length) => exported(at, length).buffer.byteLength,
    read: (at, length, to) => new Uint8Array(tool.exports.memory.buffer).set(new Uint8Array(exported(at, length).buffer), to),
  },
})
const run = (what, bytes) => {
  const at = tool.exports.room(bytes.length)
  new Uint8Array(tool.exports.memory.buffer).set(bytes, at)
  const r = tool.exports[what](at, bytes.length), from = Number(r & 0xffffffffn), length = Number(BigInt.asUintN(64, r) >> 33n), result = new Uint8Array(tool.exports.memory.buffer, from, length).slice()
  if (r >> 32n & 1n) throw new Error(text.decode(result))
  return result
}

const module = readFileSync(file), instrumented = await WebAssembly.compile(run('instrument', module))
// The start gets a clock that stands and no random bytes, so the same script always gives the same file. What else it asks for ends it.
const imports = {}
for (const { module: from, name } of WebAssembly.Module.imports(instrumented)) (imports[from] ??= {})[name] = () => { throw new Error('the start calls ' + name) }
const memory = () => new Uint8Array(running.exports.memory.buffer)
Object.assign(imports.wasi_snapshot_preview1, {
  clock_time_get: (clock, precision, to) => { memory().fill(0, to, to + 8); return 0 },
  random_get: (to, length) => { memory().fill(1, to, to + length); return 0 },
  environ_sizes_get: (a, b) => { memory().fill(0, a, a + 4); memory().fill(0, b, b + 4); return 0 },
  environ_get: () => 0,
})
for (const name of ['host_interrupt', 'host_get_timezone_offset', 'host_promise_rejection']) if (imports.env[name]) imports.env[name] = () => 0
running = await WebAssembly.instantiate(instrumented, imports)
const js = running.exports, put = s => { const b = utf8.encode(s + '\0'), at = js.wasm_malloc(b.length); memory().set(b, at); return [at, b.length - 1] }
js._initialize?.()
js.qjs_init()
const [name, length] = put('log'), f = js.qjs_new_host_function(name, length, 0), all = js.qjs_get_global()
js.qjs_set_prop_string(all, name, f)
for (const x of [f, all]) js.qjs_free_value(x)
js.wasm_free(name)
const [code, size] = put(readFileSync(library, 'utf8')), [script] = put('script.js'), result = js.qjs_eval(code, size, script, 0)
if (js.qjs_is_exception(result)) throw new Error('the library throws')
for (const x of [code, script]) js.wasm_free(x)
js.qjs_free_value(result)
writeFileSync(out, run('snapshot', module))
console.log(`made in ${Math.round(performance.now() - t0)} ms`)
