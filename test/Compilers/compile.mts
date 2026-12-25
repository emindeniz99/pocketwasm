// compile.mts OUT PART OF COUNT SEED: a random part of test262 as modules of js2, with what V8 does with each, for Program.cs. Runs inside a checkout of js2 (run.sh), with its own reading and wrapping of the tests.
// PART of OF: which share of the COUNT tests this process takes. A line of OUT/list-PART.txt: the file of the module, its test, what V8 gives: a number, "exception", "trap" or why there is no module.
import fs from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";
const js2 = process.cwd(), from = (f: string) => import(pathToFileURL(path.join(js2, f)).href);
const { compile } = await from("src/index.ts"), { parseMeta, wrapTest } = await from("tests/test262-runner.ts");
const [out, part, of, count, seed] = [process.argv[2], ...process.argv.slice(3).map(Number)];

const all: string[] = [], root = path.join(js2, "test262/test");
for (const area of ["language", "built-ins"]) for (const f of fs.readdirSync(path.join(root, area), { recursive: true }) as string[]) if (f.endsWith(".js") && !f.includes("_FIXTURE")) all.push(area + "/" + f);
all.sort();
let state = seed;
const random = () => { state = (state + 0x6d2b79f5) | 0; let t = Math.imul(state ^ (state >>> 15), 1 | state); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return (t ^ (t >>> 14)) >>> 0; };
const chosen = Array.from({ length: count }, () => all[random() % all.length]).filter((_, i) => i % of === part);

const lines: string[] = [];
for (const [i, test] of chosen.entries()) {
	const source = fs.readFileSync(path.join(root, test), "utf8"), meta = parseMeta(source), name = part + "-" + i;
	let result = "no module: a test for the parser";
	if (!meta.negative && !(meta.flags || []).includes("module")) {
		try {
			const r: any = await Promise.race([compile(wrapTest(source, meta, "standalone").source, { fileName: "test.ts", emitWat: false, validate: false, target: "standalone", deferTopLevelInit: true, skipSemanticDiagnostics: true, inferModuleStrictArguments: false }), new Promise((_, no) => setTimeout(() => no(new Error("too slow")), 60000))]);
			const imports = r.success ? WebAssembly.Module.imports(new WebAssembly.Module(r.binary)) : [];
			if (!r.success || !r.binary?.length) result = "no module: js2 refuses it";
			else if (imports.length) result = "no module: it imports " + imports.map(x => x.module + "." + x.name).join(" ");
			else {
				fs.writeFileSync(path.join(out, name + ".wasm"), r.binary);
				const e: any = new WebAssembly.Instance(new WebAssembly.Module(r.binary), {}).exports;
				try { e.__module_init?.(); result = String(e.test()); }
				catch (x) { result = x instanceof (WebAssembly as any).Exception ? "exception" : x instanceof WebAssembly.RuntimeError ? "trap" : x instanceof RangeError ? "stack" : "?" + x; }
			}
		} catch (x: any) { result = "no module: " + String(x?.message ?? x).split("\n")[0].slice(0, 100); }
	}
	lines.push([name + ".wasm", test, result].join("\t"));
}
fs.writeFileSync(path.join(out, "list-" + part + ".txt"), lines.join("\n") + "\n");
process.exit(0);
