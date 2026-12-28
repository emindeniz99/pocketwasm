#!/usr/bin/env node
// module.mjs FILE: a module with a function for each instruction that has one operand of 32 bits. module.mjs FILE run [NAME...]: its answers for all 2^32 operands in V8, which gives them to the processor: a line with the name and 16 checksums.
// run(from, count) goes over count operands from a number on: h = (h ^ result) * an odd number. Each step can be undone, so a single wrong result always changes the end; for several to hide each other has a chance of 1 in 2^64.
import { writeFileSync } from "node:fs";
import { Worker, isMainThread, workerData, parentPort } from "node:worker_threads";
import { availableParallelism } from "node:os";
import { fileURLToPath } from "node:url";

// The name, the bytes, and what makes 64 bits of its operand and its result: r32 is f32.reinterpret_i32 before it.
const float = [0xbe], int = [], long = [0xad], bits32 = [0xbc, 0xad], bits64 = [0xbd], none = [];
export const list = [
  ["i32.eqz", int, [0x45], long], ["i32.clz", int, [0x67], long], ["i32.ctz", int, [0x68], long], ["i32.popcnt", int, [0x69], long], ["i32.extend8_s", int, [0xc0], long], ["i32.extend16_s", int, [0xc1], long],
  ["i64.extend_i32_s", int, [0xac], none], ["i64.extend_i32_u", int, [0xad], none], ["f32.convert_i32_s", int, [0xb2], bits32], ["f32.convert_i32_u", int, [0xb3], bits32], ["f64.convert_i32_s", int, [0xb7], bits64], ["f64.convert_i32_u", int, [0xb8], bits64],
  ["f32.abs", float, [0x8b], bits32], ["f32.neg", float, [0x8c], bits32], ["f32.ceil", float, [0x8d], bits32], ["f32.floor", float, [0x8e], bits32], ["f32.trunc", float, [0x8f], bits32], ["f32.nearest", float, [0x90], bits32], ["f32.sqrt", float, [0x91], bits32], ["f64.promote_f32", float, [0xbb], bits64],
  ["i32.trunc_sat_f32_s", float, [0xfc, 0], long], ["i32.trunc_sat_f32_u", float, [0xfc, 1], long], ["i64.trunc_sat_f32_s", float, [0xfc, 4], none], ["i64.trunc_sat_f32_u", float, [0xfc, 5], none],
];
const u = (n) => { const r = []; do { r.push((n & 127) | (n > 127 ? 128 : 0)); n >>>= 7; } while (n); return r; };
const s = (n) => { const r = []; for (;;) { const b = Number(n & 127n); n >>= 7n; if ((n === 0n && !(b & 64)) || (n === -1n && b & 64)) { r.push(b); return r; } r.push(b | 128); } };
const vec = (l) => [...u(l.length), ...l.flat()], section = (id, l) => [id, ...u(l.length), ...l], text = (t) => vec([...Buffer.from(t)]);
export function make() {
  const odd = s(BigInt.asIntN(64, 0x9e3779b97f4a7c15n));
  const bodies = list.map(([, before, op, after]) => {
    // (param $x i32) (param $n i32) (local $h i64)  loop: h = (h ^ result) * odd; x += 1; br_if (n -= 1)
    const b = [1, 1, 0x7e, 0x03, 0x40, 0x20, 2, 0x20, 0, ...before, ...op, ...after, 0x85, 0x42, ...odd, 0x7e, 0x21, 2, 0x20, 0, 0x41, 1, 0x6a, 0x21, 0, 0x20, 1, 0x41, 1, 0x6b, 0x22, 1, 0x0d, 0, 0x0b, 0x20, 2, 0x0b];
    return [...u(b.length), ...b];
  });
  return Uint8Array.from([0, 97, 115, 109, 1, 0, 0, 0, ...section(1, vec([[0x60, 2, 0x7f, 0x7f, 1, 0x7e]])), ...section(3, vec(list.map(() => [0]))), ...section(7, vec(list.map(([n], i) => [...text(n), 0, ...u(i)]))), ...section(10, vec(bodies))]);
}
if (!isMainThread) {
  const f = new WebAssembly.Instance(new WebAssembly.Module(make())).exports;
  parentPort.on("message", ([name, k]) => parentPort.postMessage([name, k, BigInt.asUintN(64, f[name]((k << 28) | 0, 1 << 28)).toString(16).padStart(16, "0")]));
} else if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const [file, run, ...names] = process.argv.slice(2);
  writeFileSync(file, make());
  if (run) {
    const todo = [], done = {}; for (const [n] of list) if (!names.length || names.includes(n)) { done[n] = Array(16).fill(null); for (let k = 0; k < 16; k++) todo.push([n, k]); }
    const order = Object.keys(done);
    for (let i = 0; i < availableParallelism(); i++) {
      const w = new Worker(fileURLToPath(import.meta.url), { workerData });
      const next = () => { const one = todo.shift(); one ? w.postMessage(one) : w.terminate(); };
      w.on("message", ([n, k, h]) => { done[n][k] = h; while (order.length && done[order[0]].every(Boolean)) console.log(order[0] + " " + done[order.shift()].join(" ")); next(); }); next();
    }
  }
}
