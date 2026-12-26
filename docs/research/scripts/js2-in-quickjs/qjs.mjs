import fs from "node:fs";
const [ , , wasm, bundle, script] = process.argv;
const m = new WebAssembly.Module(fs.readFileSync(wasm)); if (process.env.SHOW) { console.log(WebAssembly.Module.exports(m).map(x => x.name).join(" ")); process.exit(); }
const e = new WebAssembly.Instance(m, {}).exports; e._initialize?.(); e.qjs_init();
const put = s => { const b = Buffer.from(s + "\0"); const at = e.wasm_malloc(b.length); new Uint8Array(e.memory.buffer).set(b, at); return [at, b.length - 1]; };
const run = (s) => { const [a, n] = put(s), [f] = put("x.js"); const r = e.qjs_eval(a, n, f, 0); e.wasm_free(a); if (e.qjs_is_exception(r)) { const x = e.qjs_get_exception(); globalThis.last = x; return "exception " + text(x); } return text(r); };
const text = v => { const o = put("        ")[0]; const s = e.qjs_to_string ? e.qjs_to_string(v) : v; const p = e.qjs_get_string_len(s, o); const n = new Uint32Array(e.memory.buffer, o & ~3, 1)[0]; return Buffer.from(new Uint8Array(e.memory.buffer, p, Math.min(n, 3000))).toString(); };
let t = Date.now(); const lap = w => { console.log(w, Date.now() - t, "ms", e.memory.buffer.byteLength >> 20, "MB"); t = Date.now(); };
if (e.qjs_set_max_stack_size) e.qjs_set_max_stack_size(1 << 30);
console.log(run(fs.readFileSync(bundle, "utf8") + "\n;'loaded'").slice(0, 800)); lap("load");
console.log(run('globalThis.done="waits"; js2(' + JSON.stringify(fs.readFileSync(script, "utf8")) + ', { fileName: "a.js", allowJs: true, target: "standalone", emitWat: false, validate: false, skipSemanticDiagnostics: true }).then(r => { globalThis.done = r.success + " " + (r.binary && r.binary.length) + " " + r.errors.map(e => e.message).join("; "); }, e => { globalThis.done = "threw " + e + e.stack; }); "started"').slice(0, 800)); lap("start");
for (const n of ["qjs_execute_pending_jobs", "qjs_execute_pending_job"]) if (e[n]) { for (let i = 0; i < 1e6 && (e.qjs_is_job_pending() > 0 && (e[n](), true)); i++); }
lap("jobs"); console.log(run("globalThis.done").slice(0, 1500));
