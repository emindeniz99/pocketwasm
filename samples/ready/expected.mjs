// expected.mjs FOLDER > Expected.cs: what the packages give in Node with their own JavaScript. FOLDER has them as npm installs them (node_modules).
//   npm install --prefix FOLDER md4w@0.2.7 harfbuzzjs@1.6.4 @dimforge/rapier2d@0.21.0 yoga-wasm-web@0.3.3 box2d-wasm@7.0.0 @jsquash/webp@1.5.0 dejavu-fonts-ttf@2.37.3 @recast-navigation/core@0.44.0 @recast-navigation/generators@0.44.0
import { readFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
import { zstdCompressSync } from 'node:zlib'

const folder = process.argv[2] + '/node_modules/'
const of = (file) => import(pathToFileURL(folder + file).href)
const text = (s) => JSON.stringify(s)

let arrows = ''
for (let i = 0; i < 1000; i++) arrows += `arrow ${i}, `
const packed = zstdCompressSync(arrows).toString('base64')

const md = await of('md4w/js/md4w.js')
md.initWasm(new WebAssembly.Module(readFileSync(folder + 'md4w/js/md4w-small.wasm')))
const source = '# News 1.4\n\nThe **dragon** is *back*, ~~again~~:\n\n- new `sword`\n- see https://example.com\n\n| item | price |\n|---|---:|\n| Trank "groß" | 5 |\n'
const F = md.ParseFlags
const html = md.mdToHtml(source, { parseFlags: F.DEFAULT | 0x20 | 0x40 })

const hb = await of('harfbuzzjs/dist/index.mjs')
const font = new hb.Font(new hb.Face(new hb.Blob(readFileSync(folder + 'dejavu-fonts-ttf/ttf/DejaVuSans.ttf'))))
const texts = ['Tale of fire', 'سلام عليكم', 'שלום 123', 'é ⚔', 'سَلَامٌ']
const shaped = texts.map((t) => {
  const buffer = new hb.Buffer()
  buffer.addText(t)
  buffer.guessSegmentProperties()
  hb.shape(font, buffer)
  return buffer.getGlyphInfosAndPositions()
})
// harfbuzzjs counts letters of UTF-16, and C# gives it UTF-8.
const byte = (t, at) => Buffer.byteLength(t.slice(0, at))
const glyphs = shaped.map((all, i) => all.map((g) => `${g.codepoint}=${byte(texts[i], g.cluster)}+${g.xAdvance}${g.xOffset || g.yOffset ? `@${g.xOffset},${g.yOffset}` : ""}`).join("|"))

const raw = await of('@dimforge/rapier2d/rapier_wasm2d_bg.js')
const { instance } = await WebAssembly.instantiate(readFileSync(folder + '@dimforge/rapier2d/rapier_wasm2d_bg.wasm'), { './rapier_wasm2d_bg.js': raw })
raw.__wbg_set_wasm(instance.exports)
instance.exports.__wbindgen_start?.()
const R = raw
const zero = new R.RawVector(0, 0), straight = R.RawRotation.identity()
const world = [new R.RawVector(0, -9.81), new R.RawIntegrationParameters(), new R.RawIslandManager(), new R.RawBroadPhase(), new R.RawNarrowPhase(), new R.RawRigidBodySet(), new R.RawColliderSet(), new R.RawSoftBodySet(), new R.RawImpulseJointSet(), new R.RawMultibodyJointSet(), new R.RawCCDSolver()]
const bodies = world[5], colliders = world[6], pipeline = new R.RawPhysicsPipeline()
function add(x, y, w, h, fixed = false, bounce = 0) {
  const body = bodies.createRigidBody(true, new R.RawVector(x, y), straight, 1, 0, false, zero, zero, 0, 0, true, true, true, 0, 0, fixed ? 1 : 0, true, false, 0, false, 0, 0, 0)
  const shape = h > 0 ? R.RawShape.cuboid(w / 2, h / 2) : R.RawShape.ball(w / 2)
  colliders.createCollider(true, shape, zero, straight, 0, 0, zero, 0, 1, 0.5, bounce, 0, 0, false, 0xffffffff, 0xffffffff, 15, 0, 0, 0, 0, true, body, bodies)
  return body
}
const f = Math.fround
add(0, -0.5, 100, 1, true)
const all = []
for (let i = 0; i < 20; i++) all.push(add(f((i % 4) * f(1.1)), f(f((i >> 2) * f(1.05)) + f(0.6)), 1, 1))
all.push(add(f(1.7), 12, 1.5, 0, false, 0.5))
for (let i = 0; i < 300; i++) pipeline.step(...world)
const two = new Float32Array(2), bits = (x) => new Uint32Array(new Float32Array([x]).buffer)[0].toString(16).padStart(8, '0')
const places = all.map((b) => (bodies.rbTranslation(b, two), `${bits(two[0])} ${bits(two[1])} ${bits(bodies.rbRotation(b))}`)).join(' ')

const Y = await (await of('yoga-wasm-web/dist/index.js')).default(readFileSync(folder + 'yoga-wasm-web/dist/yoga.wasm'))
const [win, title, list, buttons, no, yes] = Array.from({ length: 6 }, () => Y.Node.create())
win.setPadding(Y.EDGE_ALL, 16)
title.setHeight(40)
list.setFlexGrow(1)
buttons.setFlexDirection(Y.FLEX_DIRECTION_ROW)
buttons.setJustifyContent(Y.JUSTIFY_FLEX_END)
buttons.setHeight(48)
for (const b of [no, yes]) b.setWidth(120), b.setMargin(Y.EDGE_LEFT, 8), buttons.insertChild(b, buttons.getChildCount())
for (const b of [title, list, buttons]) win.insertChild(b, win.getChildCount())
const window = [400, 1000].map((w) => (win.calculateLayout(w, 300, Y.DIRECTION_LTR), [win, title, list, buttons, no, yes].map((n) => { const l = n.getComputedLayout(); return `${l.left} ${l.top} ${l.width} ${l.height};` }).join(' '))).join(' ')

const B = await createRequire(import.meta.url)(folder + 'box2d-wasm/dist/umd/Box2D.js')({ instantiateWasm: (i, done) => (done(new WebAssembly.Instance(new WebAssembly.Module(readFileSync(folder + 'box2d-wasm/dist/umd/Box2D.wasm')), i)), {}) })
const fall = new B.b2World(new B.b2Vec2(0, -10))
const box = (y, w, h, moves) => {
  const d = new B.b2BodyDef(), s = new B.b2PolygonShape()
  d.set_type(moves ? 2 : 0), d.set_position(new B.b2Vec2(0, y)), s.SetAsBox(w, h)
  const body = fall.CreateBody(d)
  body.CreateFixture(s, moves ? 1 : 0)
  return body
}
box(-10, 50, 10, false)
const falls = box(4, 1, 1, true)
for (let i = 0; i < 120; i++) fall.Step(1 / 60, 8, 3)
const boxed = `${bits(falls.GetPosition().get_y())} ${bits(falls.GetAngle())}`

// 16 x 8 pixels, packed without loss.
const enc = await of('@jsquash/webp/encode.js')
await enc.init(new WebAssembly.Module(readFileSync(folder + '@jsquash/webp/codec/enc/webp_enc.wasm')))
const data = Uint8ClampedArray.from({ length: 512 }, (_, i) => (i % 4 === 3 ? 255 : (i * 7) % 251))
const picture = Buffer.from(await enc.default({ data, width: 16, height: 8 }, { lossless: 1, exact: 1 })).toString('base64')

// A floor of 40 x 40 with three walls that leave a way around, and a place behind the last one that is too high.
const { init: recast, NavMeshQuery } = await of('@recast-navigation/core/dist/index.mjs'), { generateSoloNavMesh } = await of('@recast-navigation/generators/dist/index.mjs')
await recast()
const points = [], sides = [2, 6, 3, 3, 6, 7, 0, 1, 4, 1, 5, 4, 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5], triangles = []
for (const [x, y, z, X, Y, Z] of [[0, -1, 0, 40, 0, 40], [10, 0, 0, 11, 3, 30], [20, 0, 10, 21, 3, 40], [30, 0, 0, 31, 3, 30], [34, 0, 34, 38, 3, 38]]) {
  for (const i of sides) triangles.push(points.length / 3 + i)
  for (let i = 0; i < 8; i++) points.push(i & 1 ? X : x, i & 2 ? Y : y, i & 4 ? Z : z)
}
const { navMesh } = generateSoloNavMesh(points, triangles, { cs: 0.25, ch: 0.125, walkableSlopeAngle: 45, walkableRadius: 2, walkableHeight: 16, walkableClimb: 3 })
const query = new NavMeshQuery(navMesh, { maxNodes: 2048 })
const ways = [[2, 0, 2, 38, 0, 2], [2, 0, 2, 36, 3, 36], [5, 0, 5, 100, 0, 100], [2, 0, 2, 2, 0, 2]].map(([x, y, z, X, Y, Z]) => query.computePath({ x, y, z }, { x: X, y: Y, z: Z }, { halfExtents: { x: 2, y: 4, z: 2 } }).path.map((p) => [p.x, p.y, p.z].map(bits).join(' ')).join(' '))

console.log(`// Made by expected.mjs. Do not change it by hand.
static class Expected
{
    public const string Packed = ${text(packed)};
    public const string Markdown = ${text(source)};
    public const string Html = ${text(html)};
    public static readonly string[] Texts = { ${texts.map(text).join(', ')} };
    public static readonly string[] Glyphs = { ${glyphs.map(text).join(', ')} };
    public const string Places = ${text(places)};
    public const string Window = ${text(window)};
    public const string Box = ${text(boxed)};
    public static readonly float[] Level = { ${points.map((x) => `${x}f`).join(', ')} };
    public static readonly int[] Triangles = { ${triangles.join(', ')} };
    public static readonly string[] Ways = { ${ways.map(text).join(', ')} };
    public const string Picture = ${text(picture)};
}`)
