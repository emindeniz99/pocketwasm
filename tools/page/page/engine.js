// tools/run in a worker, as .NET WebAssembly. { id, name, file, words, engine } -> { id, said } or { id, error }: file is a text or bytes, words what stands behind it in the command, engine the script engine that it needs, quickjs or lua.
// A file whose name ends in .ts loses its types here, with what tools/typescript has for that, and comes as the script.js that the engine runs. { id, name, file, strip: true } -> { id, script }: only that, and nothing runs.
import { stripper } from '../../typescript/typescript.mjs'
// A name that the bundler does not know: the file stands beside this one.
const { dotnet } = await import(new URL('./_framework/dotnet.js', import.meta.url).href)
const { getAssemblyExports, getConfig, runMain } = await dotnet.create()
await runMain()
const { Exports } = await getAssemblyExports(getConfig().mainAssemblyName), there = new Set()

const GONE = 'A part of this page did not load. Load the page again.'
let strip
/** JavaScript of a script in TypeScript. Its file loads when somebody runs the first one. */
const plain = async (text) => {
  if (!strip) { const r = await fetch(new URL('./engines/typescript.wasm', import.meta.url)); if (!r.ok) throw new Error(GONE); strip = stripper(new Uint8Array(await r.arrayBuffer())) }
  return strip(text, 'script.ts')
}
const load = async (engine) => {
  if (!engine || there.has(engine)) return
  const file = engine + '.wasm', r = await fetch(new URL('./engines/' + file, import.meta.url))
  if (!r.ok) throw new Error(GONE)
  // Where tools/run looks for it. The address is another one: site/names.mjs.
  Exports.Keep(['engines', file].join('/'), new Uint8Array(await r.arrayBuffer()))
  there.add(engine)
}
addEventListener('message', async ({ data: { id, name, file, words, engine, strip: only } }) => {
  try {
    if (name.endsWith('.ts')) { file = await plain(file); name = name.slice(0, -2) + 'js' }
    if (only) return postMessage({ id, script: file })
    await load(engine)
    Exports.Keep(name, typeof file === 'string' ? new TextEncoder().encode(file) : file)
    postMessage({ id, said: Exports.Run([name, ...words]) })
  } catch (e) { postMessage({ id, error: String(e?.message ?? e) }) }
})
await load('quickjs')
postMessage({ ready: true })
