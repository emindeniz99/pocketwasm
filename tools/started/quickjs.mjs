// The start of QuickJS (quickjs.wasm of the package quickjs-wasi) with scripts of the game: node start.mjs quickjs.wasm -o started.wasm --with quickjs.mjs -- [-f NAME]... LIBRARY.js...
// -f NAME: a function that the game gives to scripts, as samples/two-engines/QuickJs.cs does with Give. A library may use it, and not call it while it loads.
import { readFileSync } from 'node:fs'
import path from 'node:path'

export const imports = instance => ({
  env: {
    host_interrupt: () => 0, host_get_timezone_offset: () => 0, host_promise_rejection: () => 0,
    host_call: (at, length) => { throw new Error(`the library calls ${new TextDecoder().decode(new Uint8Array(instance().exports.memory.buffer, at, length))} while it loads, and there is no game yet`) },
  },
})

export function begin(instance, words) {
  const js = instance.exports, memory = () => new Uint8Array(js.memory.buffer)
  const put = s => { const b = new TextEncoder().encode(s + '\0'), at = js.wasm_malloc(b.length); memory().set(b, at); return [at, b.length - 1] }
  const free = (...all) => all.forEach(at => js.wasm_free(at))
  const read = value => {
    const [room] = put('    '), at = js.qjs_get_string_len(value, room), length = new DataView(js.memory.buffer).getUint32(room, true), s = new TextDecoder().decode(memory().slice(at, at + length))
    js.qjs_free_cstring(at); free(room)
    return s
  }
  js.qjs_init()
  for (let i = 0; i < words.length; i++) {
    if (words[i] === '-f') {
      const [at, length] = put(words[++i]), f = js.qjs_new_host_function(at, length, 0), all = js.qjs_get_global()
      js.qjs_set_prop_string(all, at, f)
      js.qjs_free_value(f); js.qjs_free_value(all); free(at)
      continue
    }
    const [code, length] = put(readFileSync(words[i], 'utf8')), [name] = put(path.basename(words[i])), result = js.qjs_eval(code, length, name, 0)
    if (js.qjs_is_exception(result)) throw new Error(`${words[i]}: ${read(js.qjs_get_exception())}`)
    js.qjs_free_value(result); free(code, name)
  }
}
