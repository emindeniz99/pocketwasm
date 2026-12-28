// where.mjs LOWER: the map of tools/lower leads from each instruction that can end in a trap to the same one in the module before, through tools/where.mjs. And names of functions stay.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const lower = process.argv[2], here = path.dirname(fileURLToPath(import.meta.url)), folder = fs.mkdtempSync(path.join(os.tmpdir(), "lower-where-"));
const run = (file, ...args) => { const r = spawnSync(file, args, { encoding: "utf8" }); if (r.status !== 0) throw new Error(file + ": " + r.stderr); return r.stdout; };
const at = name => path.join(folder, name);
// Its instructions become calls first, and then the whole module is translated.
fs.writeFileSync(at("switching.wat"), `(module (type $f (func (param i32))) (type $c (cont $f)) (type $g (func)) (type $d (cont $g)) (tag $t) (memory 1) (elem declare func $deep)
	(func $deep (param i32) (call $even (local.get 0)) (suspend $t) (call $odd (local.get 0)) (call $even (i32.const 5)))
	(func $even (param i32) (drop (i32.load (local.get 0)))) (func $odd (param i32) (call $even (i32.const 1)) (suspend $t))
	(func $chain (export "run") (param $k (ref null $c)) (call $odd (i32.const 1))
		(drop (block $h (result (ref $d)) (resume $c (on $t $h) (i32.const 0) (cont.new $c (ref.func $deep))) (call $even (i32.const 2)) (return)))
		(call $even (i32.const 3)) (call $odd (i32.const 4))))`);
let right = 0, wrong = 0;
const is = (good, what) => { if (good) right++; else if (wrong++ < 10) console.log("WRONG " + what); };
for (const source of [path.join(here, "objects.wat"), at("switching.wat")]) {
	run("wasm-tools", "parse", "-g", source, "-o", at("a.wasm"));
	run(lower, "-map", at("b.wasm.map"), at("a.wasm"), at("b.wasm"));
	// Of each function: what it does, in order, with the places.
	function code(file) {
		const all = new Map(); let now;
		for (const line of run("wasm-tools", "print", "--print-offsets", file).split("\n")) {
			const m = /^\(;@([0-9a-f]+)\s*;\)\s*(.*)$/.exec(line); if (!m) continue;
			const f = /^\(func (\S+) /.exec(m[2]);
			if (f) { now = []; all.set(f[1], now); } else now?.push([parseInt(m[1], 16), m[2]]);
		}
		return all;
	}
	const before = code(at("a.wasm")), after = code(at("b.wasm"));
	// Calls of functions with a name are the same in both, one by one: each has to lead to its own.
	for (const [name, list] of before) {
		if (!name.startsWith("$")) continue;
		is(after.has(name), "the name " + name);
		const calls = l => (l ?? []).filter(([, text]) => /^(return_)?call \$(chain|sum|churn|deep|even|odd)\b/.test(text)), one = calls(list), two = calls(after.get(name));
		if (one.length !== two.length) continue;
		const said = two.length ? run(process.execPath, path.join(here, "../../tools/where.mjs"), at("b.wasm"), ...two.map(([p]) => "0x" + p.toString(16))).trim().split("\n") : [];
		said.forEach((line, k) => is(line.includes("a.wasm:0x" + one[k][0].toString(16) + ": " + name.slice(1)), name + ": " + line + ", not 0x" + one[k][0].toString(16)));
	}
}
fs.rmSync(folder, { recursive: true });
console.log("the way back after a trap: " + right + " right, " + wrong + " wrong");
process.exit(wrong || right < 20 ? 1 : 0);
