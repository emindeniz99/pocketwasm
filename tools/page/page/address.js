// A script as the part of the address behind #, which no browser sends to a server: its name, such as js= or arena.lua=, then the text, deflated, as base64url.
const most = 200_000
const through = (stream, bytes) => new Blob([bytes]).stream().pipeThrough(stream).getReader()

async function all(reader) {
  const parts = []
  // A short address can hold a text without end.
  for (let size = 0, r; !(r = await reader.read()).done;) { if ((size += r.value.length) > most) { reader.cancel(); throw new Error('too long') } parts.push(r.value) }
  return new Uint8Array(await new Blob(parts).arrayBuffer())
}

export async function toAddress(name, text) {
  const bytes = await all(through(new CompressionStream('deflate-raw'), new TextEncoder().encode(text)))
  return `#${name}=` + btoa(Array.from(bytes, b => String.fromCharCode(b)).join('')).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
}

/** What Safari shares, and what a search engine takes for the address of this page. It begins as the page alone. */
export const own = () => { const link = document.querySelector('link[rel=canonical]'); if (link) link.href = location.href }

/** Puts the script into the address of this page and copies that. Gives what to say of it. */
export async function share(name, text) {
  const address = toAddress(name, text).then(hash => { history.replaceState(null, '', hash); own(); return location.href })
  // Safari lets a page copy only in the moment in which somebody presses a button, so it gets what is still to come.
  try { await navigator.clipboard.write([new ClipboardItem({ 'text/plain': address.then(a => new Blob([a], { type: 'text/plain' })) })]); return 'The address is copied. The script is in it.' }
  catch { await address; return 'The script is in the address above: copy it.' }
}

/** { name, text }, null when the address has no script, and an exception when it is broken. */
export async function fromAddress(hash) {
  const [, name, packed] = /^#([\w.-]+)=(.*)$/s.exec(hash) ?? []
  if (name || /[?&]game=/.test(location.search)) own()
  if (!name) return null
  const bytes = Uint8Array.from(atob(packed.replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0))
  return { name, text: new TextDecoder().decode(await all(through(new DecompressionStream('deflate-raw'), bytes))) }
}
