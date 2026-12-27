// The programs of Loads.cs in an engine that a browser or a phone has: what an app gets from JavaScriptCore without its JIT, as on an iPhone:
//   JSC_useJIT=0 jsc loads.js -- plain.wasm quickjs.wasm games.js     (Ubuntu: libjavascriptcoregtk-bin; the files: bench/modules.sh)
// Prints what Loads.cs prints: the name, the best time in milliseconds, the result, which has to be the same everywhere.
const now = globalThis.preciseTime ? () => preciseTime() * 1000 : () => performance.now();
let x;
function open(path) {
  const memory = () => new DataView(x.memory.buffer);
  const functions = { clock_time_get: (id, precision, to) => (memory().setBigUint64(to, BigInt(Math.floor(now() * 1e6)), true), 0), fd_write: () => 0, random_get: () => 0, fd_fdstat_get: () => 8, fd_close: () => 8, fd_seek: () => 8, proc_exit: () => { throw new Error("exit"); } };
  const module = new WebAssembly.Module(readFile(path, "binary")), imports = {};
  for (const { module: from, name, kind } of WebAssembly.Module.imports(module)) if (kind === "function") (imports[from] ??= {})[name] = functions[name] ?? (() => 0);
  x = new WebAssembly.Instance(module, imports).exports;
}
function time(what, rounds, f) {
  let best = 1e9, r = 0;
  for (let i = 0; i < rounds; i++) { const t = now(); r = f(); const taken = now() - t; best = Math.min(best, taken); if (taken > 700 && i > 0) break; }
  print(what + "\t" + best.toFixed(3) + "\t" + Number(r));
}
function evaluate(s) {
  const at = x.wasm_malloc(s.length + 1), u = new Uint8Array(x.memory.buffer, at, s.length + 1);
  for (let i = 0; i < s.length; i++) u[i] = s.charCodeAt(i);
  u[s.length] = 0;
  return x.qjs_get_float64(x.qjs_eval(at, s.length, at + s.length, 0));
}
const [plain, quickjs, games] = arguments;
const Js = "function run(n){let s=0;let i=0;do{s=((s+i)|0)^(i<<1);i=(i+1)|0}while(i<n);return s} function fib(n){return n<2?n:fib(n-1)+fib(n-2)} function obj(n){let a=[];for(let i=0;i<n;i++)a.push({x:i,y:i*2});let s=0;for(const o of a)s+=o.x+o.y;return s} ";
open(plain);
for (const [name, n] of [["loop", 3000000], ["fib", 24], ["sieve", 3], ["planets", 3000], ["matrix", 2], ["checksum", 1], ["sort", 5000], ["particles", 50]]) time("C " + name, 7, () => x[name](n));
const start = () => { open(quickjs); x._initialize(); x.qjs_init(); return 0; };
time("QuickJS starts", 5, start);
start(); evaluate(Js + "0");
time("JS fib(20)", 7, () => evaluate("fib(20)"));
time("JS 20,000 objects", 4, () => evaluate("obj(20000)"));
const text = readFile(games).trimEnd().replace(/;$/, "");
evaluate("var G=(" + text.slice(text.indexOf("(function")) + ");0");
for (const n of ["entities", "vectors", "particles", "path", "events", "inventory", "results", "behaviour", "parse"]) time("JS " + n, 4, () => evaluate("Number(G.game_" + n + "(Math.ceil(G.game_" + n + ".steps/20)))"));
