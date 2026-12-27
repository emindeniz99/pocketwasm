// alone.mjs FILE: whether alone.wat does the same after lower -memory, and wants nothing for its threads. Ends with 1 if not.
import { readFileSync } from "node:fs";
const module = new WebAssembly.Module(readFileSync(process.argv[2])), said = [], say = name => x => void said.push(name + x);
said.push(WebAssembly.Module.imports(module).map(x => x.name).join());
const one = new WebAssembly.Instance(module, { a: { f: say("f"), g: say("g") }, wasi: { "thread-spawn": say("t") } });
said.push(one.exports.s(7), one.exports.t.get(1)(7));
one.exports.t.get(0)(5);
const want = "f,g,thread-spawn f1 g-1 t-1 -1 -1 g5";
if (said.join(" ") !== want) { console.log(`WRONG ${said.join(" ")}\nwanted ${want}`); process.exit(1); }
