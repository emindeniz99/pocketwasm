// Puts PocketWasm in the place of V8's WebAssembly: node --import webassembly.mjs program.mjs, with ADDON as the add-on that run.sh builds. Threads and child processes get it too.
// Nothing here hides a fault of the core. What it cannot do ends in an error that says "PocketWasm:".
import { createRequire } from 'node:module'

const native = createRequire(import.meta.url)(process.env.ADDON), REAL = globalThis.WebAssembly
// As V8's, they work without new too.
const error = (name) => { const C = { [name]: function (message) { const e = Reflect.construct(Error, [message], new.target ?? C); return e } }[name]; C.prototype = Object.create(Error.prototype, { constructor: { value: C, writable: true, configurable: true }, name: { value: name, writable: true, configurable: true } }); Object.setPrototypeOf(C, Error); return C }
const CompileError = error('CompileError'), LinkError = error('LinkError'), RuntimeError = error('RuntimeError')

const secret = Symbol('native'), forget = new FinalizationRegistry(id => native.free(id))
const own = (o, id) => { Object.defineProperty(o, secret, { value: id }); forget.register(o, id); return o }
const slots = new BigInt64Array(native.start(id => functions.get(id)()))
const doubles = new Float64Array(slots.buffer), floats = new Float32Array(slots.buffer)

// A trap of the core as V8 names it.
const names = { 'out of bounds memory access': 'memory access out of bounds', 'integer divide by zero': 'divide by zero', 'integer overflow': 'float unrepresentable in integer range', 'invalid conversion to integer': 'float unrepresentable in integer range', 'undefined element': 'table index is out of bounds', 'indirect call type mismatch': 'null function or function signature mismatch', 'uninitialized element': 'null function or function signature mismatch', 'out of bounds table access': 'table index is out of bounds' }
function fail(e) {
  const m = e instanceof Error && Object.getPrototypeOf(e) === Error.prototype && e.message.match(/^(Malformed|Invalid|Unlinkable|Trap|Limit|Exception|[A-Z]\w*Exception): ([^]*)$/)
  if (!m) throw e
  const [, kind, text] = m
  if (kind === 'Malformed' || kind === 'Invalid') throw new CompileError('WebAssembly.Module(): ' + text)
  if (kind === 'Unlinkable') throw new LinkError('WebAssembly.Instance(): ' + text)
  if (kind === 'Trap') throw new RuntimeError(names[text] ?? text)
  if (kind === 'Exception') throw own(new Exception(null, []), +text)
  if (kind === 'Limit') throw /stack/.test(text) ? new RangeError('Maximum call stack size exceeded') : new RuntimeError('PocketWasm: ' + text)
  throw new Error('PocketWasm: ' + kind + ': ' + text)
}
const guard = (f) => { try { return f() } catch (e) { fail(e) } }

const outside = [null], ids = new Map()
const refer = (v) => { if (v === null) return 0n; let i = ids.get(v); if (i === undefined) { ids.set(v, i = outside.length); outside.push(v) } return BigInt(i) }
function put(type, i, v) {
  if (type === 'i') slots[i] = BigInt(v | 0)
  else if (type === 'l') slots[i] = BigInt.asIntN(64, typeof v === 'bigint' ? v : typeof v === 'boolean' || typeof v === 'string' ? BigInt(v) : nope(v))
  else if (type === 'd') doubles[i] = +v
  else if (type === 'f') { slots[i] = 0n; floats[i * 2] = +v }
  else if (type === 'e') slots[i] = refer(v)
  else throw new TypeError('PocketWasm: a value of type ' + type + ' cannot cross here')
}
const nope = (v) => { throw new TypeError(`Cannot convert ${v} to a BigInt`) }
function get(type, i) {
  if (type === 'i') return Number(BigInt.asIntN(32, slots[i]))
  if (type === 'l') return slots[i]
  if (type === 'd') return doubles[i]
  if (type === 'f') return floats[i * 2]
  if (type === 'e') return outside[Number(slots[i])]
  throw new TypeError('PocketWasm: a value of type ' + type + ' cannot cross here')
}
const results = (type) => type.length === 0 ? undefined : type.length === 1 ? get(type, 0) : Array.from(type, (t, i) => get(t, i))

// Memories whose buffer JavaScript saw: growing one takes its old buffer away, at the next crossing.
const seen = new Set()
function fresh() {
  for (const r of seen) { const m = r.deref(); if (!m) seen.delete(r); else if (m.shown && native.pages(m[secret]) * 65536 !== m.size) { native.detach(m.shown); m.shown = null } }
}

let count = 0
const functions = new Map()
function hosted(f, type) {
  const [takes, gives] = type.split(':'), id = ++count
  functions.set(id, () => {
    fresh()
    const a = Array.from(takes, (t, i) => get(t, i))
    let r
    try { r = f(...a) } catch (e) { if (e instanceof Exception && e[secret] !== undefined) return e[secret]; throw e }
    if (gives.length === 1) put(gives, 0, r)
    else if (gives.length > 1) { const all = [...r]; if (all.length !== gives.length) throw new TypeError('multi-return length mismatch'); all.forEach((v, i) => put(gives[i], i, v)) }
  })
  return id
}

const exported = new WeakMap()
function wrap(id, type, index, holder) {
  const [takes, gives] = type.split(':')
  const f = { [index]: (...a) => {
    for (let i = 0; i < takes.length; i++) put(takes[i], i, a[i])
    try { native.call(id) } catch (e) { fresh(); fail(e) }
    fresh()
    return results(gives)
  } }[index]
  Object.defineProperty(f, 'length', { value: takes.length })
  Object.defineProperty(f, secret, { value: id }); Object.defineProperty(f, 'holder', { value: holder })
  forget.register(f, id); exported.set(f, { id, type })
  return f
}

const bytesOf = (b) => { if (b instanceof ArrayBuffer || b instanceof SharedArrayBuffer) return new Uint8Array(b); if (ArrayBuffer.isView(b)) return new Uint8Array(b.buffer, b.byteOffset, b.byteLength); throw new TypeError('WebAssembly.Module(): Argument 0 must be a buffer source') }
class Module {
  constructor(source) {
    const bytes = bytesOf(source).slice()
    const { id, imports, exports } = JSON.parse(guard(() => native.module(bytes.buffer)))
    own(this, id); Object.defineProperty(this, 'about', { value: { imports, exports, bytes } })
  }
  static imports(m) { return m.about.imports.map(({ module, name, kind }) => ({ module, name, kind })) }
  static exports(m) { return m.about.exports.map(({ name, kind }) => ({ name, kind })) }
  static customSections(m, wanted) {
    const b = m.about.bytes, out = []
    let i = 8
    const leb = () => { let r = 0, s = 0, x; do { x = b[i++]; r += (x & 127) * 2 ** s; s += 7 } while (x & 128); return r }
    while (i < b.length) { const id = b[i++], end = leb() + i; if (id === 0) { const n = leb(), name = Buffer.from(b.subarray(i, i + n)).toString(); if (name === wanted) out.push(b.slice(i + n, end).buffer) } i = end }
    return out
  }
}
class Memory {
  constructor(d) {
    for (const k of ['shown', 'size', 'known']) Object.defineProperty(this, k, { value: null, writable: true })
    if (d === secret) return
    if (typeof d !== 'object' || d === null) throw new TypeError('WebAssembly.Memory(): Argument 0 must be a memory descriptor')
    if (d.shared) throw new Error('PocketWasm: there is no shared memory')
    own(this, guard(() => native.memory(d.initial ?? d.minimum, d.maximum ?? 65536)))
  }
  get buffer() {
    if (!this.shown) {
      this.size = native.pages(this[secret]) * 65536
      this.shown = this.size ? native.buffer(this[secret]) : new ArrayBuffer(0)
      if (!this.known) { this.known = true; seen.add(new WeakRef(this)) }
    }
    return this.shown
  }
  grow(by) { const was = native.pages(this[secret]); if (guard(() => native.grow(this[secret], by)) < 0) throw new RangeError('WebAssembly.Memory.grow(): Maximum memory size exceeded'); fresh(); return was }
}
const letter = { i32: 'i', i64: 'l', f32: 'f', f64: 'd', externref: 'e', anyfunc: 'r', funcref: 'r' }
class Global {
  constructor(d, v) {
    if (d === secret) return
    const type = letter[d.value]
    put(type, 0, v === undefined ? (type === 'l' ? 0n : type === 'e' ? null : 0) : v)
    Object.defineProperty(this, 'type', { value: type }); Object.defineProperty(this, 'mutable', { value: !!d.mutable }); this.first = slots[0]
    Object.defineProperty(this, 'first', { enumerable: false })
    own(this, native.global(type.charCodeAt(0), d.mutable ? 1 : 0))
  }
  get value() { if (!native.getGlobal(this[secret])) slots[0] = this.first; return get(this.type, 0) }
  set value(v) { if (!this.mutable) throw new TypeError("set WebAssembly.Global.value: Can't set the value of an immutable global."); put(this.type, 0, v); native.setGlobal(this[secret]) }
  valueOf() { return this.value }
}
class Table {
  constructor(d) { if (d !== secret) throw new Error('PocketWasm: this stand-in makes no tables') }
  get length() { return native.tableLength(this[secret]) }
  get(i) { const r = guard(() => native.tableGet(this[secret], i)); if (!r) return null; const [id, type] = r.split(' '); return wrap(+id, type, String(i), this) }
}
class Tag { }
class Exception { constructor(tag, values) { this.tag = tag; this.values = values } is(tag) { return this.tag === tag || this.tag === null } getArg(tag, i) { return this.values[i] } }

class Instance {
  constructor(module, imports) {
    if (!(module instanceof Module)) throw new TypeError('WebAssembly.Instance(): Argument 0 must be a WebAssembly.Module')
    const { about } = module
    if (about.imports.length && (imports === undefined || imports === null)) throw new TypeError('WebAssembly.Instance(): Imports argument must be present and must be an object')
    const wanted = about.imports.map((one, i) => {
      const where = `WebAssembly.Instance(): Import #${i} "${one.module}"`, from = imports[one.module]
      if (from === undefined || from === null || typeof from !== 'object' && typeof from !== 'function') throw new TypeError(`${where}: module is not an object or function`)
      const v = from[one.name], what = `${where} "${one.name}"`
      if (one.kind === 'function') {
        if (typeof v !== 'function') throw new LinkError(`${what}: function import requires a callable`)
        const known = exported.get(v)
        return known ? known.id : -hosted(v, one.type)
      }
      if (one.kind === 'global' && (typeof v === 'number' || typeof v === 'bigint')) return new Global({ value: { i: 'i32', l: 'i64', f: 'f32', d: 'f64' }[one.type] }, v)
      const kind = { global: Global, memory: Memory, table: Table, tag: Tag }[one.kind]
      if (!(v instanceof kind)) throw new LinkError(`${what}: ${one.kind} import must be a WebAssembly.${kind.name} object`)
      return v
    })
    wanted.forEach((w, i) => { slots[i] = BigInt(typeof w === 'number' ? w : w[secret]) })
    try { native.instance(module[secret], wanted.length) } catch (e) { fresh(); fail(e) }
    fresh()
    const got = about.exports.map((_, i) => Number(slots[i])), byId = new Map(), exports = Object.create(null)
    Object.defineProperty(this, 'kept', { value: wanted })
    about.exports.forEach((one, i) => {
      const id = got[i]
      if (!byId.has(id)) {
        let v
        if (one.kind === 'function') v = wrap(id, one.type, String(i), this)
        else if (one.kind === 'memory') v = wanted.find(w => w instanceof Memory && false) ?? own(new Memory(secret), id)
        else if (one.kind === 'global') { v = own(new Global(secret), id); Object.defineProperty(v, 'type', { value: one.type }); Object.defineProperty(v, 'mutable', { value: one.mutable }) }
        else if (one.kind === 'table') v = own(new Table(secret), id)
        else v = own(new Tag(), id)
        byId.set(id, v)
      }
      exports[one.name] = byId.get(id)
    })
    this.exports = Object.freeze(exports)
  }
}
const compile = async (b) => new Module(b)
const instantiate = async (what, imports) => { if (what instanceof Module) return new Instance(what, imports); const module = new Module(what); return { module, instance: new Instance(module, imports) } }
const validate = (b) => { try { new Module(b); return true } catch (e) { if (e instanceof CompileError) return false; throw e } }
Object.defineProperty(globalThis, 'WebAssembly', { configurable: true, writable: true, value: { Module, Instance, Memory, Global, Table, Tag, Exception, CompileError, LinkError, RuntimeError, compile, instantiate, validate, PocketWasm: true, REAL } })
