// What a Worker of Cloudflare may do with a module: one that was sent with it, one that comes later as bytes, and one in a Dynamic Worker. POST the file of plugin.wat to it.
import bundled from './p.wasm'
const inner = `import p from './p.wasm'
export default { async fetch() { return new Response(String(new WebAssembly.Instance(p, { game: { say: () => 0 } }).exports.add(2, 3))) } }`
export default {
  async fetch(request, env) {
    const say = { game: { say: () => 0 } }, bytes = await request.arrayBuffer(), out = {}
    out.bundled = (await WebAssembly.instantiate(bundled, say)).exports.add(2, 3)
    try { out.fromBytes = new WebAssembly.Instance(new WebAssembly.Module(bytes), say).exports.add(2, 3) } catch (e) { out.fromBytes = String(e) }
    try {
      const loaded = env.LOADER.get('a', async () => ({ compatibilityDate: '2026-11-01', mainModule: 'm.js', modules: { 'm.js': inner, 'p.wasm': { wasm: bytes } } }))
      out.dynamicWorker = await (await loaded.getEntrypoint().fetch('http://x/')).text()
    } catch (e) { out.dynamicWorker = String(e) }
    return Response.json(out)
  },
}
