#!/usr/bin/env node
// rewrite.mjs FOLDER...: gives each module below the folders to the rewriting of browser.jslib, and asks V8 whether it is as valid as before. Prints what the trial does not take, with its reason.
import { readFileSync, readdirSync, statSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
const library = {}; globalThis.LibraryManager = { library }; globalThis.mergeInto = Object.assign;
(0, eval)(readFileSync(join(dirname(fileURLToPath(import.meta.url)), "browser.jslib"), "utf8"));
globalThis.WasmWeb = library.$WasmWeb;
const files = [], walk = f => statSync(f).isDirectory() ? readdirSync(f).forEach(x => walk(join(f, x))) : f.endsWith(".wasm") && files.push(f);
process.argv.slice(2).forEach(walk);
let valid = 0, good = 0, bad = 0; const reasons = new Map();
for (const f of files) {
  const b = new Uint8Array(readFileSync(f)); if (f.endsWith("gc_type-subtyping/all.75.wasm")) { console.log("left out: V8 of node 22 never answers whether " + f + " is valid"); continue; } if (!WebAssembly.validate(b)) continue;
  valid++;
  try { if (WebAssembly.validate(WasmWeb.rewrite(b, 65536, true))) good++; else { bad++; console.log("WRONG " + f); } }
  catch (e) { if (typeof e !== "string") { bad++; console.log("WRONG " + f + ": " + e.stack); } else reasons.set(e, (reasons.get(e) ?? 0) + 1); }
}
console.log(`${files.length} modules, ${valid} valid for V8, ${good} valid with a counter, ${bad} wrong`);
for (const [why, n] of [...reasons].sort((a, b) => b[1] - a[1])) console.log(`  ${n} not taken: ${why}`);
process.exit(bad ? 1 : 0);
