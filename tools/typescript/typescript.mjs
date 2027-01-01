// Takes the types out of a script in TypeScript, with typescript.wasm beside this file. It asks for nothing of Node, so it runs in a browser too. TypeScript.cs is the same for C#.
// It takes types away and checks none: a wrong one is a red line in your editor, and nothing here.

/** file: the bytes of typescript.wasm. Gives a function that makes JavaScript of a text, each line and each column where it was. A mistake is an Error whose message begins with the place: "shop.ts:3:7: ...". */
export function stripper(file) {
  const compiled = new WebAssembly.Module(file)
  return (text, name = 'script.ts') => {
    // A new one each time: it gives no memory back.
    const { exports: e } = new WebAssembly.Instance(compiled), bytes = new TextEncoder().encode(text), at = e.room(bytes.length)
    new Uint8Array(e.memory.buffer).set(bytes, at)
    let isWrong
    try { isWrong = e.strip(at, bytes.length) } catch (error) { throw new Error(`${name}:1:1: the types cannot be taken away: ${error.message}`) }
    const said = new TextDecoder('utf-8', { ignoreBOM: true }).decode(new Uint8Array(e.memory.buffer, e.text(), e.length()))
    if (isWrong) throw new Error(said.trimEnd().split('\n').map(line => `${name}:${line}`).join('\n'))
    return said
  }
}

/** Whether a file holds a script in TypeScript, and no types alone. Unity's own way to have a text, shop.ts.txt, counts too. */
export const isTypeScript = (name) => /\.ts(\.txt)?$/i.test(name) && !/\.d\.ts(\.txt)?$/i.test(name)
