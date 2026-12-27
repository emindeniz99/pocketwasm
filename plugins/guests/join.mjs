// join.mjs ENGINE.wasm BRIDGE.wasm OUT.wasm WASM-TOOLS BINARYEN-FOLDER WORK-FOLDER: one module of an engine that exports its C functions, and a bridge that clang made with -shared.
// The bridge's data gets a page of its own behind the memory that the engine starts with. The engine's allocator took the end of its heap from the linker and asks for new pages later, so it never hands out that page.
import { execFileSync } from "node:child_process";
import { readFileSync, writeFileSync } from "node:fs";
const [engine, bridge, out, tools, binaryen, work] = process.argv.slice(2);
const run = (program, ...rest) => execFileSync(program, rest, { maxBuffer: 1 << 30, stdio: ["ignore", "pipe", "inherit"] }).toString();
const fail = message => { console.error(message); process.exit(1); };
const change = (text, what, to) => what.test(text) ? text.replace(what, to) : fail(`${what} is not there: the module is another one than this tool knows`);

let text = run(tools, "print", engine), pages, places;
text = change(text, /^(  \(memory \(;0;\)(?: \(export "[^"]*"\))?) (\d+)/m, (_, head, n) => { pages = +n; return `${head} ${pages + 1}`; });
const needs = run(tools, "print", bridge), [, size, slots] = needs.match(/\(mem-info \(memory (\d+) \d+\) \(table (\d+) \d+\)\)/) ?? fail("the bridge is no library");
if (+size > 65536) fail("the data of the bridge is larger than a page");
// What it would do at the start, with pointers in its data. Nobody calls it here.
const relocate = needs.match(/\(export "__wasm_apply_data_relocs" \(func (\d+)\)\)/);
if (relocate && !new RegExp(`^  \\(func \\(;${relocate[1]};\\) \\(type \\d+\\)\\n?\\s*(nop|return)?\\s*\\)`, "m").test(needs)) fail("the bridge has pointers in its data: make them when it starts");
text = change(text, /^(  \(table \(;0;\)(?: \(export "[^"]*"\))?) (\d+) funcref/m, (_, head, n) => { places = +n; return `${head} ${places + +slots} funcref`; });
writeFileSync(`${work}/engine.wat`, text);
// Its data and its places in the table begin at two globals that it imports, 1 and 2 behind the stack. From here on they are numbers.
const order = [...needs.matchAll(/\(import "env" "(\w+)" \(global/g)].map(m => m[1]);
if (order.join() !== "__stack_pointer,__memory_base,__table_base") fail("the bridge has other globals: " + order);
writeFileSync(`${work}/bridge.wat`, needs.replace(/global\.get 1\b/g, `i32.const ${pages * 65536}`).replace(/global\.get 2\b/g, `i32.const ${places}`).replace(/\(import "env" "(__memory_base|__table_base)"/g, '(import "places" "$1"').replace(/\(import "env"/g, '(import "engine"').replace(/^  \(export "__wasm_apply_data_relocs".*\n/m, ""));
writeFileSync(`${work}/places.wat`, `(module (global (export "__memory_base") i32 (i32.const ${pages * 65536})) (global (export "__table_base") i32 (i32.const ${places})))`);
for (const one of ["engine", "bridge", "places"]) run(tools, "parse", `${work}/${one}.wat`, "-o", `${work}/${one}.wasm`);
// The engine calls the bridge as "env", the bridge calls it as "engine".
const flags = ["--enable-bulk-memory", "--enable-sign-ext", "--enable-mutable-globals", "--enable-nontrapping-float-to-int", "--enable-multivalue", "--enable-reference-types", "--enable-exception-handling"];
run(`${binaryen}/wasm-merge`, `${work}/engine.wasm`, "engine", `${work}/bridge.wasm`, "env", `${work}/places.wasm`, "places", "-o", `${work}/joined.wasm`, ...flags);
// C# needs these exports. The others kept functions alive that nobody calls now.
const keep = /^(memory|_initialize|cabi_.*|guest_.*)$/;
const joined = run(tools, "print", `${work}/joined.wasm`).split("\n").filter(line => { const name = line.match(/^  \(export "([^"]*)"/); return !name || keep.test(name[1]); }).join("\n");
writeFileSync(`${work}/small.wat`, joined);
run(tools, "parse", `${work}/small.wat`, "-o", `${work}/small.wasm`);
run(`${binaryen}/wasm-opt`, `${work}/small.wasm`, "-O3", "--remove-unused-module-elements", "--strip-debug", "--strip-producers", "-o", out, ...flags);
run(tools, "validate", "--features=wasm2,exceptions", out);
const module = new WebAssembly.Module(readFileSync(out));
const left = WebAssembly.Module.imports(module).filter(i => i.module === "env" || i.module === "engine").map(i => i.name);
if (left.length) fail("nobody has the functions " + left);
console.log(`${out}: ${readFileSync(out).length} bytes, of them ${readFileSync(bridge).length} for the bridge; the published engine has ${readFileSync(engine).length}`);
