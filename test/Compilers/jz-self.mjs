// jz-self.mjs JZ-SELF.wasm SCRIPT.js...: compiles each script with the compiler JZ as a module, in V8, and writes SCRIPT.js.v8.wasm: what the core has to give too. The way in is that of Jz in Program.cs.
import fs from "node:fs";
const module = new WebAssembly.Module(fs.readFileSync(process.argv[2]));
const imports = {};
for (const i of WebAssembly.Module.imports(module)) if (i.kind === "function") (imports[i.module] ??= {})[i.name] = () => { throw new Error("no function " + i.name); };
const e = new WebAssembly.Instance(module, imports).exports;
const memory = Object.values(e).find(x => x instanceof WebAssembly.Memory);
const undefinedValue = 0x7FF8000200000000n;
const text = s => {
  const at = e.__jz_alloc(4 + s.length * 2), v = new DataView(memory.buffer);
  v.setInt32(at, s.length, true);
  for (let k = 0; k < s.length; k++) v.setUint16(at + 4 + 2 * k, s.charCodeAt(k), true);
  return 0x7FF8000000000000n | 4n << 47n | BigInt(at + 4);
};
const short = s => { // a text of up to 6 letters is in the value itself
  let p = 0n;
  for (let k = 0; k < s.length; k++) p |= BigInt(s.charCodeAt(k)) << BigInt(k * 7);
  p |= BigInt(s.length) << 42n;
  return 0x7FF8000000000000n | 4n << 47n | (p >> 32n | 0x4000n) << 32n | p & 0xFFFFFFFFn;
};
for (const file of process.argv.slice(3)) {
  const r = BigInt.asUintN(64, e.compileSelf(text(fs.readFileSync(file, "utf8")), undefinedValue, undefinedValue, undefinedValue, short("wasi"), undefinedValue, undefinedValue));
  const v = new DataView(memory.buffer);
  let at = Number(r & 0xFFFFFFFFn), length = v.getInt32(at - 8, true);
  if (v.getUint32(at, true) !== 0x6D736100) { length = v.getInt32(at, true); at = v.getInt32(at + 4, true); }
  fs.writeFileSync(file + ".v8.wasm", new Uint8Array(memory.buffer.slice(at, at + length)));
  e.__jz_clear();
}
