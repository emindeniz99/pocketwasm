#!/usr/bin/env node
// node alone.mjs [-exports NAME,...] IN.wasm OUT.wasm: a plugin or a program that asks its game for nothing but the class Services and the game's own functions. What it wants of its host stands in it afterwards: for Java (TeaVM), Dart and MoonBit (wasm-gc) the functions of the language, and for all others WASI 0.1.
// -exports: for OCaml, whose compiler exports nothing: the names of the functions in the table game.functions, in their order there.
// The module gets _initialize, which runs main, and _start, which also runs the timers of Dart until none is left. "dart.update" runs those that are due, and gives the microseconds until the next one, or -1.
// Needs Node 18, wasm-tools (WASM_TOOLS: its place), and the files of build.sh beside it. For a small app tools/lower comes after it.
import { execFileSync } from "node:child_process";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const all = process.argv.slice(2), names = all[0] === "-exports" ? all.splice(0, 2)[1].split(",") : [], [from, to] = all, tools = process.env.WASM_TOOLS || "wasm-tools";
if (all.length !== 2) { console.error("node alone.mjs [-exports NAME,...] IN.wasm OUT.wasm"); process.exit(2); }
const read = name => readFileSync(new URL(name, import.meta.url), "utf8"), fail = why => { console.error(from + ": " + why); process.exit(1); };

// A name of the text format: $x, or $"x y".
const NAME = String.raw`\$(?:"(?:[^"\\]|\\.)*"|[^\s()";]+)`, TEXT = String.raw`"((?:[^"\\]|\\.)*)"`;
// Each name through a function, and nothing of what stands in a text such as the data of a memory.
const rename = (form, how) => form.replace(new RegExp(`${NAME}|${TEXT}`, "g"), x => (x[0] === "$" ? how(x) : x));
// Whose functions stand in host.wat. What is not there ends in a trap, and the tool says so.
const LANGUAGES = /^(wasm:js-string|dart|teavm(Jso|Console|Date|Memory|Math)?|spectest|wasi_snapshot_preview1)$/;

/** The forms of a text one below the other: "(func ...)". */
function forms(text) {
	const r = [];
	for (let i = 0, depth = 0, start = 0; i < text.length; i++) {
		const c = text[i];
		if (c === '"') { while (text[++i] !== '"') if (text[i] === "\\") i++; }
		else if (c === ";" && text[i + 1] === ";") i = text.indexOf("\n", i) < 0 ? text.length : text.indexOf("\n", i);
		else if (c === "(" && text[i + 1] === ";") i = text.indexOf(";)", i) + 1;
		else if (c === "(") { if (depth++ === 0) start = i; }
		else if (c === ")" && --depth === 0) r.push(text.slice(start, i + 1));
	}
	return r;
}
const bytes = text => { const r = []; for (let i = 0; i < text.length; i++) if (text[i] !== "\\") r.push(...Buffer.from(String.fromCodePoint(text.codePointAt(i)))), i += text.codePointAt(i) > 0xFFFF; else if (/[0-9a-f]{2}/i.test(text.slice(i + 1, i + 3))) { r.push(parseInt(text.slice(i + 1, i + 3), 16)); i += 2; } else if (text[i + 1] === "u") { const end = text.indexOf("}", i); r.push(...Buffer.from(String.fromCodePoint(parseInt(text.slice(i + 3, end), 16)))); i = end; } else r.push({ t: 9, n: 10, r: 13 }[text[++i]] ?? text.charCodeAt(i)); return Buffer.from(r).toString(); };

const file = readFileSync(from), print = f => execFileSync(tools, ["print", "--name-unnamed", f], { encoding: "utf8", maxBuffer: 1 << 30 });
let module = print(from);
// Whether its functions have names, which a trap says. If not, those that this made stay out.
const isNamed = /^  \(func \$(?!"?#func)/m.test(module);
// What of host.wat somebody asks for, by its name, and "own" for what stands in the plugin's place.
const own = [], wanted = [], trapped = [], find = (pattern, what) => { const m = module.match(new RegExp(pattern, "m")); return m ? m[1] : fail("it has no " + what); };
const imported = {};
module = module.replace(new RegExp(`^  \\(import ${TEXT} ${TEXT} \\((func|global|memory|table) (${NAME}) \\(;\\d+;\\) ?(.*)\\)\\)\\n`, "gm"), (line, of, name, kind, id, rest) => {
	const key = bytes(of) + " " + bytes(name);
	(imported[bytes(of)] ??= []).push(id);
	if (kind === "func" && LANGUAGES.test(bytes(of))) { wanted.push({ key, id, type: rest.match(new RegExp(`^\\(type ${NAME}\\)`))[0] }); return ""; }
	if (kind === "table" && key === "game functions") { own.push(`(table ${id} ${rest})`); return ""; }
	if (kind === "memory" && key === "env memory" && imported.teavmMemory !== null && file.includes("teavm.memoryRequirements")) {
		const about = JSON.parse(file.subarray(file.lastIndexOf('{"min"')).toString("latin1").match(/^\{[^}]*\}/)[0]);
		// Behind its data come the lines that wait, and then its heap.
		java = { id, pages: about.min + 1, scratch: (about.dataSize + 7) & ~7 };
		return "";
	}
	if (kind !== "global") return line;
	if (of === "teavmMemory") { own.push(`(global ${id} i32 (i32.const ${name === "heapOffset" ? java.scratch + 1024 : 0x7FFFFFFF}))`); return ""; }
	// A constant text is a variable with that text as its name.
	if (!/externref|\(ref extern\)/.test(rest)) return line;
	const text = bytes(name);
	own.push(`(global ${id} ${rest} (extern.convert_any (array.new_fixed $chars ${text.length} ${Array.from({ length: text.length }, (_, i) => `(i32.const ${text.charCodeAt(i)})`).join(" ")})))`);
	return "";
});
var java;
if (!wanted.length && !own.length) fail("it asks nothing of WASI 0.1, nor of what Java, Dart, MoonBit or OCaml want of their host");

const host = new Map(), given = new Map();
for (const form of forms(read("host.wat"))) {
	const id = form.match(new RegExp(NAME))[0];
	host.set(id, form);
	const rec = form.startsWith("(rec") ? id : null;
	if (!rec && id.startsWith('$"')) given.set(id.slice(2, -1), form);
}
// The plugin for WASI works in the memory of the program and has none of its own, so its functions stand here as those of host.wat do.
if (imported.wasi_snapshot_preview1) {
	const said = read("wasi.wat"), its = forms(said.slice(said.indexOf("\n"), said.lastIndexOf(")"))).filter(f => !/^\((export|@|table|import "env")/.test(f)), first = f => f.match(new RegExp(NAME))[0];
	const top = new Set(its.map(first)), named = its.map(f => rename(f, id => (top.has(id) ? "$wasi:" + id.slice(1) : id)));
	for (const f of named) host.set(first(f), f);
	for (const [, name, id] of said.matchAll(new RegExp(`^  \\(export ${TEXT} \\(func (${NAME})\\)\\)`, "gm"))) given.set("wasi_snapshot_preview1 " + name, host.get("$wasi:" + id.slice(1)));
}
const body = [], added = new Set();
for (const { key, id, type } of wanted) {
	const form = given.get(key);
	if (!form) trapped.push(key);
	body.push(form ? form.replace(new RegExp(NAME), () => id).replace("TYPE", () => type) : `(func ${id} ${type} (unreachable))`);
}
const isDart = wanted.some(w => w.key.startsWith("dart ")), exports_ = [];
if (isDart) {
	const main = find(`^  \\(export "\\$invokeMain" \\(func (${NAME})\\)\\)`, "$invokeMain"), quoted = main.replace(/[$.*+?()[\]{}|\\^]/g, "\\$&");
	const list = find(`^  \\(func ${quoted} .*?\\(param ${NAME} \\(ref (?:null )?(${NAME})\\)\\)`, "list of arguments");
	for (const [id, form] of host) host.set(id, form.replace("LIST", () => list).replace("MAIN", () => (form.startsWith("(func $dart") ? main : "MAIN")));
	exports_.push('(export "_initialize" (func $dart))', '(export "_start" (func $all))', '(export "dart.update" (func $update))');
}
if (java) {
	const main = find(`^  \\(export "main" \\(global (${NAME})\\)\\)`, "main");
	host.set("$java", host.get("$java").replace("MAIN", () => main));
	exports_.push('(export "_initialize" (func $java))', '(export "_start" (func $java))');
}
// MoonBit runs main when the module starts. A line without an end still waits then.
if (wanted.some(w => w.key.startsWith("spectest "))) for (const name of ["_initialize", "_start"]) if (!module.includes(`(export "${name}"`)) exports_.push(`(export "${name}" (func $flush))`);
// Everything that these need, and what that needs.
const work = [...body, ...own, ...exports_];
for (let i = 0; i < work.length; i++) for (const [id] of work[i].matchAll(new RegExp(NAME, "g"))) if (host.has(id) && !added.has(id)) { added.add(id); work.push(host.get(id)); }
// In the order of host.wat, for a type stands behind those that it names.
const forms_ = [...host.keys()].filter(id => added.has(id)).map(id => host.get(id)), imports = forms_.filter(f => f.startsWith("(import")), rest = forms_.filter(f => !f.startsWith("(import"));
const texts = work.join("\n"), needsNumbers = texts.includes("$n."), needsPlace = texts.includes("$SCRATCH");

let numbers = [], memory = "", scratch = 0;
if (java) { memory = `(memory ${java.id} (export "memory") ${java.pages} 32768)`; scratch = java.scratch; if (needsNumbers) fail("numbers of Dart in a module of Java"); }
else if (needsNumbers || needsPlace) {
	let pages = 0, its = module.match(new RegExp(`^  \\(memory ${NAME} \\(;0;\\) (\\d+)`, "m"));
	if (needsNumbers && its) fail("it has a memory of its own, and so have the numbers");
	// Its own memory gets one page more behind what it knows of.
	if (its) { pages = Number(its[1]); module = module.replace(its[0], () => its[0].replace(/\d+$/, pages + 1)); }
	if (needsNumbers) {
		const said = read("numbers.wat"), names = {};
		for (const [, name, id] of said.matchAll(new RegExp(`^  \\(export ${TEXT} \\(func (${NAME})\\)\\)`, "gm"))) names[id] = "$n." + name;
		// Its names beside those of the plugin, and its own table where the text means the first one.
		const table = said.match(new RegExp(`^  \\(table (${NAME})`, "m"))?.[1];
		numbers = forms(said.slice(said.indexOf("\n"), said.lastIndexOf(")"))).filter(f => !/^\((export|@)/.test(f)).map(f => {
			if (f.startsWith("(memory")) { pages = Number(f.match(/ (\d+)( \d+)?\)$/)[1]); return ""; }
			if (table) f = f.replace(/call_indirect \(/g, () => `call_indirect ${table} (`).replace(new RegExp(`^(\\(elem ${NAME} \\(;\\d+;\\)) \\(i32`), (_, x) => `${x} (table ${table}) (i32`);
			return rename(f, id => names[id] ?? (id.startsWith('$"') ? '$"n:' + id.slice(2) : "$n:" + id.slice(1)));
		});
	}
	scratch = pages * 65536; memory = its ? (/\(export "memory" /.test(module) ? "" : '(export "memory" (memory 0))') : `(memory (export "memory") ${pages + 1})`;
}
if (needsPlace) rest.push(`(global $SCRATCH i32 (i32.const ${scratch}))`);
// The functions of OCaml, by their place in the table.
if (names.length) {
	const table = own.find(f => f.startsWith("(table")) ?? fail("it takes no table game.functions"), id = table.match(new RegExp(NAME))[0].replace(/[$.*+?()[\]{}|\\^]/g, "\\$&");
	const places = find(`^  \\(elem ${NAME} \\(;\\d+;\\) (?:\\(table ${id}\\) )?\\(i32.const 0\\) func (.*)\\)$`, "functions in the table").match(new RegExp(NAME, "g"));
	names.forEach((name, i) => exports_.push(`(export "${name}" (func ${places[i] ?? fail("the table has " + places.length + " functions")}))`));
}

// Names of host.wat beside those of the plugin. Its imports go first, where the others stand.
const apart = f => rename(f, id => (host.has(id) || id === "$SCRATCH" ? '$"alone ' + id.slice(1).replace(/^"|"$/g, "") + '"' : id));
const where = module.search(/^  \((?!type|rec|import)/m), head = module.slice(0, where), tail = module.slice(where, module.lastIndexOf(")"));
const made = [head, ...imports.map(apart), tail, memory, ...numbers, ...rest.map(apart), ...own.map(apart), ...body.map(apart), ...exports_.map(apart), ")"].join("\n");
const folder = mkdtempSync(join(tmpdir(), "alone-"));
try {
	writeFileSync(join(folder, "made.wat"), made);
	execFileSync(tools, ["parse", join(folder, "made.wat"), "-o", to], { stdio: ["ignore", "inherit", "inherit"] });
	if (!isNamed) execFileSync(tools, ["strip", "--delete", "^name$", to, "-o", to], { stdio: ["ignore", "inherit", "inherit"] });
	execFileSync(tools, ["validate", "--features", "all", to], { stdio: ["ignore", "inherit", "inherit"] });
} catch (error) {
	if (process.env.KEEP) writeFileSync(process.env.KEEP, made);
	fail("it did not work: " + error.message);
} finally {
	rmSync(folder, { recursive: true, force: true });
}
if (trapped.length) console.log("nobody gives these, and a call of one ends in a trap: " + trapped.join(", "));
