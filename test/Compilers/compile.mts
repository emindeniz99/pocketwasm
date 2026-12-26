// compile.mts OUT PART OF COUNT SEED: a random part of test262 as modules of js2, with what V8 does with each, for Program.cs. Runs inside a checkout of js2 (run.sh), with js2's own runner, whose verdicts make js2's published share.
// PART of OF: which share of the COUNT tests this process takes. A line of OUT/list-PART.txt: a test, js2's verdict (pass, fail, compile_error, skip), and for each of its modules (a test runs plain and in strict mode) the file and what V8 gives.
import fs from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";
const js2 = process.cwd(), from = (f: string) => import(pathToFileURL(path.join(js2, f)).href);
const { runTest262File } = await from("tests/test262-runner.ts"), { printedText } = await from("src/shared/contracts/native-output.ts");
const [out, part, of, count, seed] = [process.argv[2], ...process.argv.slice(3).map(Number)];

const all: string[] = [], root = path.join(js2, "test262/test");
for (const area of ["language", "built-ins"]) for (const f of fs.readdirSync(path.join(root, area), { recursive: true }) as string[]) if (f.endsWith(".js") && !f.includes("_FIXTURE")) all.push(area + "/" + f);
all.sort();
let state = seed;
const random = () => { state = (state + 0x6d2b79f5) | 0; let t = Math.imul(state ^ (state >>> 15), 1 | state); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return (t ^ (t >>> 14)) >>> 0; };
const chosen = Array.from({ length: count }, () => all[random() % all.length]).filter((_, i) => i % of === part);

// The modules that the runner makes instances of.
const W = WebAssembly as any, Module = W.Module, instantiate = W.instantiate, bytesOf = new WeakMap<object, Uint8Array>();
let made: Uint8Array[] = [];
W.Module = new Proxy(Module, { construct(target, [bytes]) { const m = new target(bytes); bytesOf.set(m, new Uint8Array(bytes)); return m; } });
W.instantiate = (what: any, imports: any) => { const bytes = bytesOf.get(what) ?? (what instanceof Module ? undefined : new Uint8Array(what)); if (bytes && bytes.length > 1000) made.push(bytes); return instantiate.call(W, what, imports); };

// As the runner does it: the script, then what waits for promises, then what it printed.
function inV8(bytes: Uint8Array) {
	const module = new Module(bytes), imports = Module.imports(module);
	if (imports.length) return "imports " + [...new Set(imports.map((x: any) => x.module + "." + x.name))].join(" ");
	const steps: string[] = [], e: any = new W.Instance(module, {}).exports;
	for (const name of ["__module_init", "__drain_microtasks"]) if (e[name]) {
		try { e[name](); steps.push("ok"); } catch (x) { steps.push(x instanceof W.Exception ? "exception" : x instanceof W.RuntimeError ? "trap" : x instanceof RangeError ? "stack" : "?" + x); }
	}
	return steps.join(" ") + " " + printedText(e).split("").map(c => c >= " " && c <= "~" && c !== "\\" ? c : "\\" + c.charCodeAt(0).toString(16)).join("");
}

const lines: string[] = [];
for (const [i, test] of chosen.entries()) {
	made = [];
	let verdict = "error";
	try { verdict = (await runTest262File(path.join(root, test), test.split("/").slice(0, 2).join("/"), 120000, "standalone")).status; } catch (x: any) { verdict = "error " + String(x?.message ?? x).split("\n")[0].slice(0, 100); }
	const line = [test, verdict];
	for (const [k, bytes] of made.entries()) {
		const file = part + "-" + i + "-" + k + ".wasm";
		fs.writeFileSync(path.join(out, file), bytes);
		line.push(file, inV8(bytes));
	}
	lines.push(line.join("\t"));
	fs.writeFileSync(path.join(out, "list-" + part + ".txt"), lines.join("\n") + "\n");
}
process.exit(0);
