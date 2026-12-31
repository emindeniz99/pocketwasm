// tools/run in a worker, as .NET WebAssembly. { id, name, file, words, engine } -> { id, said } or { id, error }: file is a text or bytes, words what stands behind it in the command, engines the files that a script needs: its engine, and for TypeScript what takes the types away.
// A name that the bundler does not know: the file stands beside this one.
const { dotnet } = await import(new URL('./_framework/dotnet.js', import.meta.url).href)
const { getAssemblyExports, getConfig, runMain } = await dotnet.create()
await runMain()
const { Exports } = await getAssemblyExports(getConfig().mainAssemblyName), there = new Set()

const load = async (engine) => {
  if (there.has(engine)) return
  const r = await fetch(new URL(engine, import.meta.url))
  if (!r.ok) throw new Error(`${engine} did not load`)
  Exports.Keep(engine, new Uint8Array(await r.arrayBuffer()))
  there.add(engine)
}
addEventListener('message', async ({ data: { id, name, file, words, engines = [] } }) => {
  try {
    for (const one of engines) await load(one)
    Exports.Keep(name, typeof file === 'string' ? new TextEncoder().encode(file) : file)
    postMessage({ id, said: Exports.Run([name, ...words]) })
  } catch (e) { postMessage({ id, error: String(e?.message ?? e) }) }
})
await load('engines/quickjs.wasm')
postMessage({ ready: true })
