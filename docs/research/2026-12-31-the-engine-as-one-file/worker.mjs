// A Worker of Cloudflare: POST a question, and the answer comes back. The engine is sent with the Worker; plugins and scripts come later, as data.
import engine from './engine.wasm'
import { PocketWasm } from './pocketwasm.mjs'
let pocket
export default {
  async fetch(request) {
    pocket ??= new PocketWasm(engine, name => name === 'coins' ? '120' : '1')
    return new Response(pocket.ask(new Uint8Array(await request.arrayBuffer())), { headers: { memory: String(pocket.memory >> 20) } })
  },
}
