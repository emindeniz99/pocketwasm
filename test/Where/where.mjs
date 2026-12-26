// where.mjs: tests of tools/where.mjs with a module and a map made here. test/Compilers/run.sh lines does it with a real compiler.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const tool = path.join(path.dirname(fileURLToPath(import.meta.url)), "../../tools/where.mjs"), folder = fs.mkdtempSync(path.join(os.tmpdir(), "where-"));
let right = 0, wrong = 0;
const text = s => [Buffer.byteLength(s), ...Buffer.from(s)], section = (id, ...content) => [id, content.length, ...content];
// Imports of each kind, of which one is a function: so the two functions here have the numbers 1 and 2.
const imports = [5, ...text("e"), ...text("m"), 2, 1, 1, 2, ...text("e"), ...text("t"), 1, 0x63, 0x70, 0, 1, ...text("e"), ...text("f"), 0, 0, ...text("e"), ...text("g"), 3, 0x7F, 0, ...text("e"), ...text("x"), 4, 0, 0];
const head = [0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, ...section(1, 1, 0x60, 0, 0), ...section(2, ...imports), ...section(3, 2, 0, 0)];
const code = section(10, 2, 5, 0, 1, 1, 0, 0x0B, 4, 0, 1, 0, 0x0B), first = head.length + 4, second = first + 6;
const names = section(0, ...text("name"), 0, 2, ...text("a"), 1, 6, 1, 2, ...text("sell")), link = section(0, ...text("sourceMappingURL"), ...text("my%20map.json"));

const DIGITS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
const vlq = n => { let v = n < 0 ? -n * 2 + 1 : n * 2, r = ""; do { r += DIGITS[v & 31 | (v > 31 ? 32 : 0)]; v = Math.floor(v / 32); } while (v); return r; };
// Entries as [offset, source, line from 0, column from 0, name].
function mappings(list) { const last = [0, 0, 0, 0, 0]; return list.map(e => e.map((x, i) => { const r = vlq(x - last[i]); last[i] = x; return r; }).join("")).join(","); }
const map = { version: 3, sourceRoot: "src", sources: ["a.ts", "b.ts"], names: ["buy"], mappings: mappings([[first + 1, 1, 9, 4, 0], [first + 3, 0, 1000, 0], [second + 2, 1, 2, 3]]) };

function run(args, input) { const r = spawnSync(process.execPath, [tool, ...args], { input, encoding: "utf8" }); return r.status + " " + r.stdout + r.stderr; }
function is(got, want, what) { if (got === want) right++; else { wrong++; console.log("WRONG " + what + "\n  got  " + JSON.stringify(got) + "\n  want " + JSON.stringify(want)); } }
function file(name, ...parts) { const at = path.join(folder, name); fs.writeFileSync(at, Buffer.from(parts.flat())); return at; }
const hex = n => "0x" + n.toString(16);

fs.writeFileSync(path.join(folder, "my map.json"), JSON.stringify(map));
const one = file("one.wasm", head, code, names, link);
is(run([one, hex(first + 1)]), `0 ${hex(first + 1)}: src/b.ts:10:5 (buy)\n`, "a line with a name in the map");
is(run([one, String(first + 2)]), `0 ${first + 2}: src/b.ts:10:5 (buy)\n`, "between two entries, as a plain number");
is(run([one, hex(first + 3), hex(second + 2)]), `0 ${hex(first + 3)}: src/a.ts:1001:1 (wasm-function[1])\n${hex(second + 2)}: src/b.ts:3:4 (sell)\n`, "two offsets");
is(run([one, hex(second + 1)]), `0 ${hex(second + 1)}: sell, no line in the map\n`, "an entry of the function before says nothing");
is(run([one, "3"]), "0 3: outside of the code, no line in the map\n", "before the code");
is(run([one, "99999"]), "0 99999: not in this file\n", "behind the file");
is(run([one], `Trap: x\n    at sell (a 3:wasm-function[2]:${hex(second + 2)})\n    at a function of C#\n`), `0 Trap: x\n    at sell (a 3:wasm-function[2]:${hex(second + 2)})\n        src/b.ts:3:4 (sell)\n    at a function of C#\n`, "a report");
const plain = file("plain.wasm", head, code);
is(run([plain, hex(first + 1)]), `0 ${hex(first + 1)}: wasm-function[1], no source map\n`, "without a map");
fs.writeFileSync(plain + ".map", JSON.stringify({ ...map, sourceRoot: "" }));
is(run([plain, hex(first + 1)]), `0 ${hex(first + 1)}: b.ts:10:5 (buy)\n`, "a map beside the file");
const inside = "data:application/json;base64," + Buffer.from(JSON.stringify({ version: 3, sources: ["c"], mappings: mappings([[first, 0, 0, 0], [first + 2]]) })).toString("base64");
const long = [...Buffer.from(inside)], size = n => [n & 127 | 128, n >> 7], body = [...text("sourceMappingURL"), ...size(long.length), ...long];
const whole = file("whole.wasm", head, code, [0, ...size(body.length), ...body]);
is(run([whole, hex(first + 1), hex(first + 2)]), `0 ${hex(first + 1)}: c:1:1 (wasm-function[1])\n${hex(first + 2)}: wasm-function[1], no line in the map\n`, "a map in the module, with an entry without a source");
is(run([one, "0xzz"]), "1 0xzz is no offset\n", "no offset");
is(run([]), "2 where.mjs FILE.wasm [OFFSET...]\n", "no file");
is(run([file("text", [1, 2, 3])]).slice(0, 2), "1 ", "no module");
is(run([file("short.wasm", head.slice(0, -2)), "1"]), "1 the file ends too early\n", "a file that ends too early");
const bad = file("bad.wasm", head, code);
for (const [what, m] of [["another version", { ...map, version: 2 }], ["a strange letter", { ...map, mappings: "A!" }]]) { fs.writeFileSync(bad + ".map", JSON.stringify(m)); is(run([bad, "1"]).slice(0, 2), "1 ", what); }
fs.rmSync(folder, { recursive: true });
console.log(right + " right, " + wrong + " wrong");
process.exit(wrong ? 1 : 0);
