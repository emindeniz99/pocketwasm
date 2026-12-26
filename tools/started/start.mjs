// start.mjs MODULE.wasm -o OUT.wasm [--with START.mjs] [--call FUNCTION]... [--seconds 60] [-- ARGUMENTS]: starts a module here, once, and writes a module that stands where the start ended. README.md beside this file explains it.
import { readFileSync, realpathSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs } from 'node:util'
import { Worker } from 'node:worker_threads'

const text = new TextDecoder()

/** Why Wizer refuses a module, in words that say what to do. */
function why(said) {
  const word = said.match(/`([^`]+)`/)?.[1] ?? ''
  if (said.startsWith('wasm validation failed')) return 'it is no valid module: ' + said.replace(/^wasm validation failed: /, '')
  const imported = said.match(/^imported (global|table|memor|tag)/)?.[1]
  if (imported) return `it imports a ${imported === 'memor' ? 'memory' : imported}. Only functions can come from outside: let the module have its own and export it (wasm-ld: without --import-memory)`
  if (said.startsWith('a global of 128')) return 'it has a global of 128 bits that changes, which nothing outside can read'
  if (/^(table|elem)\./.test(word)) return `it has ${word}, which changes a table while the module runs. Tables are not saved, so it is refused also when the start never comes there`
  if (word === 'data.drop') return 'it has data.drop, and the tool cannot see which data are gone. Programs in C for threads have it, and those of --passive-segments'
  if (/^(struct|array)\./.test(word) || said.includes('reference type')) return 'it uses garbage collection or references that change, as Kotlin, Dart, Java and OCaml do. They are not saved'
  return said
}

/**
 * Starts `file` with `begin(instance)` and gives the bytes of the started module.
 * `step(name)` hears what runs next. Nothing here ends an endless loop: the command does, and a program of yours needs a process of its own for it.
 * `imports(module)` gives what the module asks for. What is not there ends the start with its name, when it is called.
 */
export async function start(file, { tool, imports = () => ({}), begin = () => {}, step = () => {} } = {}) {
  let instance
  const exported = (at, length) => instance.exports[text.decode(new Uint8Array(wizer.memory.buffer, at, length))]
  const wizer = (await WebAssembly.instantiate(tool ?? readFileSync(new URL('started.wasm', import.meta.url)), {
    state: {
      // kind: 0 to 3 for i32, i64, f32, f64. The answer is the bits of the value.
      global: (at, length, kind) => {
        const v = exported(at, length).value, bits = new DataView(new ArrayBuffer(8))
        if (kind === 1) return v
        kind === 0 ? bits.setInt32(0, v, true) : kind === 2 ? bits.setFloat32(0, v, true) : bits.setFloat64(0, v, true)
        return bits.getBigInt64(0, true)
      },
      size: (at, length) => exported(at, length).buffer.byteLength,
      read: (at, length, to) => { const from = new Uint8Array(exported(at, length).buffer); new Uint8Array(wizer.memory.buffer).set(from, to) },
    },
  })).instance.exports
  const run = what => {
    const at = wizer.room(file.length)
    new Uint8Array(wizer.memory.buffer).set(file, at)
    const r = BigInt.asUintN(64, wizer[what](at, file.length)), from = Number(r & 0xffffffffn), length = Number(r >> 33n), result = new Uint8Array(wizer.memory.buffer, from, length).slice()
    if (r >> 32n & 1n) throw new Error('this module cannot be started ahead: ' + why(text.decode(result)))
    return result
  }
  const module = await WebAssembly.compile(run('instrument')), given = imports(() => instance), all = {}
  for (const { module: from, name, kind } of WebAssembly.Module.imports(module))
    (all[from] ??= {})[name] = given[from]?.[name] ?? (() => { throw new Error(`the start calls ${from}.${name}, which nobody gave to it`) })
  step('its start function')
  instance = await WebAssembly.instantiate(module, all)
  step('_initialize')
  instance.exports._initialize?.()
  await begin(instance)
  return run('snapshot')
}

/** WASI for a start that is the same each time: a clock that stands at 0, no random bytes, no arguments, no files. What the program prints comes out here. */
export function wasi(instance) {
  const view = () => new DataView(instance().exports.memory.buffer), bytes = (at, length) => new Uint8Array(instance().exports.memory.buffer, at, length), said = {}
  const none = (count, size) => { view().setUint32(count, 0, true); view().setUint32(size, 0, true); return 0 }
  return {
    args_sizes_get: none, environ_sizes_get: none, args_get: () => 0, environ_get: () => 0, sched_yield: () => 0,
    clock_res_get: (clock, to) => { view().setBigUint64(to, 1n, true); return 0 },
    clock_time_get: (clock, precision, to) => { view().setBigUint64(to, 0n, true); return 0 },
    random_get: (to, length) => { bytes(to, length).fill(0); return 0 },
    fd_prestat_get: () => 8, fd_prestat_dir_name: () => 8, fd_close: () => 0, fd_seek: () => 70,
    fd_fdstat_get: (fd, to) => { if (fd > 2) return 8; bytes(to, 24).fill(0); bytes(to, 1)[0] = 2; return 0 },
    fd_write: (fd, list, count, wrote) => {
      if (fd !== 1 && fd !== 2) return 8
      let length = 0
      for (let i = 0; i < count; i++) {
        const at = view().getUint32(list + i * 8, true), n = view().getUint32(list + i * 8 + 4, true)
        process.stderr.write(bytes(at, n).slice()); length += n
      }
      view().setUint32(wrote, length, true)
      return 0
    },
  }
}

if (process.argv[1] && realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) {
  let o
  try { o = parseArgs({ allowPositionals: true, options: { out: { type: 'string', short: 'o' }, with: { type: 'string' }, call: { type: 'string', multiple: true, default: [] }, seconds: { type: 'string', default: '60' } } }) } catch (e) { console.error(e.message) }
  if (!o?.values.out || !o.positionals.length || !(+o.values.seconds > 0 && +o.values.seconds < 1e6)) { console.error(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\n')[0].slice(3)); process.exit(2) }
  const [name, ...more] = o.positionals, file = readFileSync(name), began = performance.now()
  // A module that never ends keeps this thread, so another one looks at the time.
  const watch = new Worker(`const { parentPort, workerData: d } = require('node:worker_threads')
let step = 'the module'
parentPort.on('message', s => { step = s })
setTimeout(() => { require('node:fs').writeSync(2, d.name + ': ' + step + ' ran longer than ' + d.seconds + ' seconds. An endless loop? --seconds allows more\\n'); process.kill(process.pid, 'SIGKILL') }, d.seconds * 1000)`, { eval: true, workerData: { name, seconds: +o.values.seconds } })
  watch.unref()
  try {
    const own = o.values.with ? await import(pathToFileURL(path.resolve(o.values.with))) : {}
    const made = await start(file, {
      step: what => watch.postMessage(what),
      imports: instance => ({ wasi_snapshot_preview1: wasi(instance), ...own.imports?.(instance) }),
      begin: async instance => {
        if (own.begin) watch.postMessage(o.values.with)
        await own.begin?.(instance, more)
        for (const one of o.values.call) {
          if (typeof instance.exports[one] !== 'function') throw new Error(`the module exports no function ${one}`)
          watch.postMessage(one)
          instance.exports[one]()
        }
        watch.postMessage('the tool')
      },
    })
    new WebAssembly.Module(made)
    writeFileSync(o.values.out, made)
    console.log(`${o.values.out}: ${made.length} bytes, ${name} has ${file.length}; ${Math.round(performance.now() - began)} ms`)
  } catch (e) {
    console.error(`${name}: ${e instanceof WebAssembly.RuntimeError ? 'the start ends in a trap: ' + e.message : e.message}`)
    process.exit(1)
  }
}
