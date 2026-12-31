// A script as the part of the address behind #, which no browser sends to a server: js=, ts= or lua=, then the text, deflated, as base64url.
const most = 200_000
const through = (stream, bytes) => new Blob([bytes]).stream().pipeThrough(stream).getReader()

async function all(reader) {
  const parts = []
  // A short address can hold a text without end.
  for (let size = 0, r; !(r = await reader.read()).done;) { if ((size += r.value.length) > most) { reader.cancel(); throw new Error('too long') } parts.push(r.value) }
  return new Uint8Array(await new Blob(parts).arrayBuffer())
}

export async function toAddress(language, text) {
  const bytes = await all(through(new CompressionStream('deflate-raw'), new TextEncoder().encode(text)))
  return `#${language}=` + btoa(Array.from(bytes, b => String.fromCharCode(b)).join('')).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
}

/** { language, text }, null when the address has no script, and an exception when it is broken. */
export async function fromAddress(hash) {
  const [, language, packed] = /^#(js|ts|lua)=(.*)$/s.exec(hash) ?? []
  if (!language) return null
  const bytes = Uint8Array.from(atob(packed.replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0))
  return { language, text: new TextDecoder().decode(await all(through(new DecompressionStream('deflate-raw'), bytes))) }
}
