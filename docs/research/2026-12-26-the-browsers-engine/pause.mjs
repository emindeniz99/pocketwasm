// pause.mjs: can a call in the browser's own engine pause? With JSPI (JavaScript Promise Integration): 100 endless loops beside each other on the page's one thread, each with a slice of fuel for a turn, while the page draws its frames. Prints the cost of a pause.
import { createRequire } from "node:module"; import { execFileSync } from "node:child_process"; import { fileURLToPath } from "node:url"; import { mkdtempSync, readFileSync } from "node:fs"; import { join } from "node:path"; import { tmpdir } from "node:os";
const { chromium } = createRequire(import.meta.url)("playwright"), made = join(mkdtempSync(join(tmpdir(), "pause-")), "pause.wasm"); execFileSync("wasm-tools", ["parse", fileURLToPath(new URL("pause.wat", import.meta.url)), "-o", made]); const hex = readFileSync(made).toString("hex");
const b = await chromium.launch(), p = await b.newPage();
console.log(b.version(), await p.evaluate(async hex => {
  if (!WebAssembly.Suspending) return "has no JSPI";
  const m = new WebAssembly.Module(new Uint8Array(hex.match(/../g).map(x => parseInt(x, 16)))), waiting = [];
  const start = (slice, first) => { const i = new WebAssembly.Instance(m, { e: { wait: new WebAssembly.Suspending(() => new Promise(r => waiting.push(() => r(slice)))) } }); WebAssembly.promising(i.exports.endless)(first); return i.exports; };
  const all = Array.from({ length: 100 }, () => start(60000n, 60000n)), said = {};
  let frames = 0; const from = performance.now();
  while (performance.now() - from < 1000) { await new Promise(requestAnimationFrame); frames++; for (const go of waiting.splice(0)) go(); }
  said["frames in a second, 100 endless loops"] = frames; said["rounds of the slowest"] = Number(all.reduce((x, e) => e.rounds.value < x ? e.rounds.value : x, 1n << 60n));
  waiting.length = 0;
  start(1n, 1n); let t = performance.now(), n = 20000;
  for (let k = 0; k < n; k++) { waiting.pop()(); while (!waiting.length) await 0; }
  said["ns for a pause and going on"] = Math.round((performance.now() - t) * 1e6 / n);
  const many = []; try { for (let k = 0; k < 5000; k++) many.push(start(1n, 1n)); said["paused at once"] = "5000 and more"; } catch (e) { said["paused at once"] = many.length + ": " + e; }
  return said;
}, hex)); await b.close();
