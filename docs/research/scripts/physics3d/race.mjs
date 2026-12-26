// race.mjs KIND FILE.wasm [BODIES [SLEEP]]: what Race.cs does, with the same calls in Node: the time of V8, and the places at the end as one number, which has to be the same.
import { readFileSync } from 'node:fs'
const [kind, file, bodiesWanted = '50', sleep] = process.argv.slice(2), count = +bodiesWanted, sleeps = sleep ? 1 : 0, f = Math.fround
const module = new WebAssembly.Module(readFileSync(file)), imports = {}
let x, world
for (const { module: m, name, kind: k } of WebAssembly.Module.imports(module)) if (k === 'function') (imports[m] ??= {})[name] = (...a) => { throw Error(`${m}.${name}(${a})`) }
const make = () => (x = new WebAssembly.Instance(module, imports).exports)
const at = (p, n) => new Float32Array(x[kind === 'jolt' ? 'o' : 'memory'].buffer, p, n)
if (kind === 'box3d') {
  imports.env.emscripten_notify_memory_growth = () => {}
  imports.wasi_snapshot_preview1.clock_time_get = (a, b, to) => { new BigUint64Array(x.memory.buffer)[to / 8] = process.hrtime.bigint(); return 0 }
  make(); x._initialize(); x.start(0, f(-9.81), 0, sleeps)
  let places
  world = { box: (...a) => x.box(...a), step: () => { places = x.step(1 / 60, 4) }, place: (i) => { const p = at(places + i * 32, 8); return [...p.slice(0, 3), ...p.slice(4)] } }
} else if (kind === 'rapier') {
  const four = new Float32Array(4)
  for (const m in imports) for (const n in imports[m])
    if (n.startsWith('__wbg_set_index_')) imports[m][n] = (_, i, v) => { four[i] = v }
    else if (n.startsWith('__wbg_now_') || n === '__wbindgen_object_drop_ref' || n.startsWith('__wbg___wbindgen_is_undefined_')) imports[m][n] = () => 0
    else if (n.startsWith('__wbg_static_accessor_') || n.startsWith('__wbg_performance_') || n === '__wbindgen_object_clone_ref') imports[m][n] = () => 1
  make()
  const zero = x.rawvector_new(0, 0, 0), straight = x.rawrotation_identity(), all = []
  const parts = [x.rawphysicspipeline_new(), x.rawvector_new(0, f(-9.81), 0), ...['integrationparameters', 'islandmanager', 'broadphase', 'narrowphase', 'rigidbodyset', 'colliderset', 'softbodyset', 'impulsejointset', 'multibodyjointset', 'ccdsolver'].map((n) => x[`raw${n}_new`]())], [bodies, colliders] = parts.slice(6)
  world = {
    box(moves, a, b, c, hx, hy, hz) {
      const body = x.rawrigidbodyset_createRigidBody(bodies, 1, x.rawvector_new(a, b, c), straight, 1, 0, 0, zero, zero, zero, zero, straight, 1, 1, 1, 1, 1, 1, 0, 0, moves ? 0 : 1, sleeps, 0, 0, 0, 0, 0, 0)
      const shape = x.rawshape_cuboid(hx, hy, hz), to = x.__wbindgen_add_to_stack_pointer(-16)
      x.rawcolliderset_createCollider(to, colliders, 1, shape, zero, straight, 0, 0, zero, zero, straight, 1, 0.5, 0, 0, 0, 0, 0xffffffff, 0xffffffff, 15, 0, 0, 0, 0, 1, body, bodies)
      x.__wbindgen_add_to_stack_pointer(16); all.push(body)
    },
    step: () => x.rawphysicspipeline_step(...parts),
    place(i) { x.rawrigidbodyset_rbTranslation(bodies, all[i], 1); const p = [...four.slice(0, 3)]; x.rawrigidbodyset_rbRotation(bodies, all[i], 1); return [...p, ...four] },
  }
} else {
  Object.assign(imports.a, {
    h: (size) => { x.o.grow(Math.ceil((size >>> 0) / 65536) - x.o.buffer.byteLength / 65536); return 1 },
    b: () => 0, k: () => 0, l: (a, b) => { new Int32Array(x.o.buffer)[a >> 2] = new Int32Array(x.o.buffer)[b >> 2] = 0; return 0 },
  })
  make(); x.p()
  const settings = x.CBa(), pairs = x.hBa(2), table = x.bBa(2, 2), all = []
  x.kBa(pairs, 0, 1); x.kBa(pairs, 1, 1); x.cBa(table, 0, x.WAa(0)); x.cBa(table, 1, x.WAa(1))
  x.QBa(settings, pairs); x.MBa(settings, table); x.OBa(settings, x.fBa(table, 2, pairs, 2))
  const jolt = x.UBa(settings), bodies = x.Aca(x.WBa(jolt))
  world = {
    box(moves, a, b, c, hx, hy, hz) {
      const one = x.kh(x.Ny(x.nn(hx, hy, hz), f(0.05)), x.yo(a, b, c), x.Aq(0, 0, 0, 1), moves ? 2 : 0, moves ? 1 : 0)
      x.Zh(one, sleeps); x.$h(one, 0.5)
      const body = x.b0(bodies, one); x.o0(bodies, x.O_(body), moves ? 0 : 1); all.push(body)
    },
    step: () => x.VBa(jolt, 1 / 60, 1),
    place: (i) => [...at(x.L$(all[i]), 3), ...at(x.M$(all[i]), 4)],
  }
}
world.box(0, 0, -0.5, 0, 50, 0.5, 50)
for (let i = 0; i < count; i++) { const layer = Math.floor(i / 10); world.box(1, (i % 5) * 1.125 + layer * 0.3125, 0.625 + layer * 1.0625, (Math.floor(i / 5) % 2) * 1.125, 0.5, 0.5, 0.5) }
const times = []
for (let n = 0; n < 300; n++) { const t = process.hrtime.bigint(); world.step(); for (let i = 0; i <= count; i++) world.place(i); times.push(Number(process.hrtime.bigint() - t) / 1e6) }
let hash = 2166136261, highest = 0
for (let i = 1; i <= count; i++) { const p = world.place(i); highest = Math.max(highest, p[1]); for (const b of new Uint32Array(new Float32Array(p).buffer)) hash = Math.imul(hash ^ b, 16777619) >>> 0 }
const mean = (a, b) => (times.slice(a, b).reduce((s, t) => s + t, 0) / (b - a)).toFixed(3)
console.log(`a step while they fall ${mean(10, 100)} ms, when they lie ${mean(200, 300)}`)
console.log(`${kind} ${count}${sleeps ? ' sleep' : ''} ${hash.toString(16).padStart(8, '0')} highest ${highest.toFixed(3)}`)
