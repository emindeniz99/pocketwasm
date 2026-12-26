// The same file as tools/sign.mjs makes, with the browser's own Ed25519. The key stays in the memory of the page.
import { checked } from '../../order.mjs'

const u = (n) => { const r = []; do { r.push(n > 127 ? n & 127 | 128 : n); n >>>= 7 } while (n); return r }
const join = (...all) => new Uint8Array(all.flatMap(a => [...a]))
const text = (s) => { const b = new TextEncoder().encode(s); return join(u(b.length), b) }
const section = (name, content) => { const body = join(text(name), content); return join([0], u(body.length), body) }

function sections(b) {
  const r = []
  let p = 8
  const number = () => { let n = 0, s = 0, x; do { x = b[p++]; n += (x & 127) * 2 ** s; s += 7 } while (x > 127); return n }
  while (p < b.length) { const start = p, id = b[p++], size = number(), body = p; let name = ''; if (id === 0) { const l = number(); name = new TextDecoder().decode(b.subarray(p, p + l)) } p = body + size; r.push([id, name, start, p]) }
  return r
}

// pem: the file of `node tools/sign.mjs new-key`.
async function read(pem, extractable = false) {
  const [begin, end] = ['BEGIN', 'END'].map(word => `-----${word} PRIVATE KEY-----`), inner = pem.split(begin)[1]?.split(end)[0]
  if (!inner || !/^[A-Za-z0-9+/=\s]+$/.test(inner)) throw new Error('this file is no key of tools/sign.mjs')
  return crypto.subtle.importKey('pkcs8', Uint8Array.from(atob(inner.replace(/\s/g, '')), c => c.charCodeAt(0)), 'Ed25519', extractable, ['sign'])
}

/** Whether this key signed an order. */
export async function isSigned(pem, order) {
  const { x } = await crypto.subtle.exportKey('jwk', await read(pem, true)), key = await crypto.subtle.importKey('jwk', { kty: 'OKP', crv: 'Ed25519', x }, 'Ed25519', false, ['verify'])
  const end = order.lastIndexOf(',\n  "signature": "')
  return end > 0 && crypto.subtle.verify('Ed25519', key, Uint8Array.from(atob(JSON.parse(order).signature), c => c.charCodeAt(0)), new TextEncoder().encode(order.slice(0, end)))
}

/** An order, as order.mjs writes it, with the signature as its last field. */
export async function signOrder(pem, order) {
  checked(order)
  const before = order.replace(/\s*\}\s*$/, ''), signature = new Uint8Array(await crypto.subtle.sign('Ed25519', await read(pem), new TextEncoder().encode(before)))
  return `${before},\n  "signature": "${btoa(String.fromCharCode(...signature))}"\n}\n`
}

/** A module. */
export async function sign(pem, name, version, module) {
  if (!/^[a-z0-9-]+$/.test(name)) throw new Error('a name has small letters, digits and -')
  if (!/^\d{1,9}$/.test(String(version))) throw new Error('a version is a whole number')
  const key = await read(pem)
  const kept = sections(module).filter(([id, n]) => !(id === 0 && (n === 'about' || n === 'signature' || n === 'signature.ed25519'))).map(([, , from, to]) => module.subarray(from, to))
  const body = join(module.subarray(0, 8), ...kept, section('about', join(text(name), u(Number(version)))))
  return join(body, section('signature.ed25519', new Uint8Array(await crypto.subtle.sign('Ed25519', key, body))))
}
