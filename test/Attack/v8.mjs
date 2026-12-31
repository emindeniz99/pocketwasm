// v8.mjs LIST OUT [PART OF]: runs the programs of a list in V8, with the same small WASI as src/PocketWasm/Wasi.cs, and writes the same lines as Programs.cs. Run node with --experimental-wasm-exnref.
// A program that V8 does not end in ten seconds gets the end "endless", and the core has to stop it at its limit.
import fs from "node:fs"; import { Worker, isMainThread, parentPort, workerData } from "node:worker_threads"; import { fileURLToPath } from "node:url";
const [list, to, part = "0", of = "1"] = process.argv.slice(2);
const lines = fs.readFileSync(list, "utf8").split("\n").filter(x => x);
if (isMainThread) {
	fs.writeFileSync(to, "");
	for (let from = +part; from < lines.length;) from = await new Promise(done => {
		let now = from, clock;
		const worker = new Worker(fileURLToPath(import.meta.url), { workerData: from, argv: process.argv.slice(2), resourceLimits: { stackSizeMb: 3.8 } });
		const wait = () => { clearTimeout(clock); clock = setTimeout(async () => { await worker.terminate(); fs.appendFileSync(to, [now, lines[now], "endless", 0, "0", 10000, 0].join("\t") + "\n"); done(now + +of); }, 10000); };
		worker.on("message", i => { if (i < 0) { clearTimeout(clock); done(lines.length); } else { now = i; wait(); } });
		worker.on("error", e => { clearTimeout(clock); console.error(lines[now] + " ended the worker: " + e); fs.appendFileSync(to, [now, lines[now], "WORKER " + e.message, 0, "0", 0, 0].join("\t") + "\n"); done(now + +of); });
	});
	process.exit(0);
}
const log = fs.openSync(to, "a");
class Exit { constructor(code) { this.code = code; } }
const why = m => /unreachable/.test(m) ? "unreachable" : /divide by zero|remainder by zero/.test(m) ? "integer divide by zero" : /divide result unrepresentable|float unrepresentable/.test(m) ? "integer overflow" : /memory access out of bounds/.test(m) ? "out of bounds memory access"
	: /table index is out of bounds/.test(m) ? "undefined element" : /null function or function signature mismatch|rethrowing null/.test(m) ? "indirect call type mismatch" : m;
for (let i = workerData; i < lines.length; i += +of) {
	parentPort.postMessage(i);
	const p = lines[i].split("\t"), said = [], began = Date.now();
	let input = Buffer.alloc(0), at = 0, size = 0, end, memory, gone; // gone: V8 lets a module catch an exception of JavaScript, so what comes after the end does not count
	if (p.at(-1).startsWith("<")) input = fs.readFileSync(p.pop().slice(1));
	const args = ["main", ...p.slice(1)].map(x => Buffer.from(x + "\0"));
	const view = () => new DataView(memory.buffer), bytes = () => new Uint8Array(memory.buffer);
	const stream = write => (fd, list, count, result) => {
		if (gone !== undefined) return 0;
		if (write ? fd !== 1 && fd !== 2 : fd !== 0) return 8;
		let all = 0;
		for (let k = 0; k < count; k++) {
			const v = view(), a = v.getUint32(list + k * 8, true), n = v.getUint32(list + k * 8 + 4, true);
			if (write) { if (size < 50000000) { said.push(Buffer.from(bytes().slice(a, a + n))); size += n; } all += n; continue; }
			const got = input.subarray(at, at + n); at += got.length; bytes().set(got, a); all += got.length;
			if (got.length < n) break;
		}
		view().setUint32(result, all, true); return 0;
	};
	const has = {
		args_sizes_get: (a, b) => { view().setUint32(a, args.length, true); view().setUint32(b, args.reduce((s, x) => s + x.length, 0), true); return 0; },
		args_get: (a, b) => { args.forEach((x, k) => { view().setUint32(a + k * 4, b, true); bytes().set(x, b); b += x.length; }); return 0; },
		environ_sizes_get: (a, b) => { view().setUint32(a, 0, true); view().setUint32(b, 0, true); return 0; }, environ_get: () => 0,
		clock_res_get: (c, a) => { view().setBigUint64(a, 1000n, true); return 0; }, clock_time_get: (c, x, a) => { view().setBigUint64(a, c === 0 ? 1700000000000000000n : process.hrtime.bigint(), true); return c > 3 ? 28 : 0; },
		random_get: (a, n) => { for (let k = 0; k < n; k++) bytes()[a + k] = k * 7 + 1; return 0; },
		proc_exit: c => { gone ??= c; throw new Exit(c); }, sched_yield: () => 0, fd_write: stream(true), fd_read: stream(false), fd_close: () => 8, fd_prestat_get: () => 8, fd_prestat_dir_name: () => 8,
		fd_fdstat_get: (fd, a) => { if (fd > 2 || fd < 0) return 8; const v = view(); v.setUint32(a, 2, true); v.setBigUint64(a + 8, 0x42n, true); v.setBigUint64(a + 16, 0n, true); return 0; },
	};
	try {
		const module = new WebAssembly.Module(fs.readFileSync(p[0])), imports = { wasi_snapshot_preview1: {} };
		for (const x of WebAssembly.Module.imports(module)) imports[x.module][x.name] = has[x.name] || (() => 58);
		const one = new WebAssembly.Instance(module, imports);
		memory = one.exports.memory; one.exports._start(); end = "exit 0";
	} catch (e) { end = e instanceof Exit ? "exit " + e.code : e instanceof WebAssembly.RuntimeError ? "trap " + why(e.message) : e instanceof RangeError ? "Limit call stack exhausted" : e instanceof WebAssembly.Exception ? "Exception uncaught exception" : "EXCEPTION " + String(e.stack).replace(/\n/g, " "); }
	if (gone !== undefined) end = "exit " + gone;
	const all = Buffer.from(Buffer.concat(said).toString("latin1").replace(/finished in [^s]*/g, "finished in "), "latin1"); let h = 2166136261; // Rust's tests print a time
	for (const b of all) h = Math.imul(h ^ b, 16777619);
	fs.writeFileSync(to + "." + i, all);
	fs.writeSync(log, [i, lines[i], end, all.length, (h >>> 0).toString(16).padStart(8, "0"), Date.now() - began, 0].join("\t") + "\n");
}
parentPort.postMessage(-1);
