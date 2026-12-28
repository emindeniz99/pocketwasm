// meta.mjs FOLDER FROM TO: what V8 gives for the plain form of each seed, against ours-FROM.txt of the core.
import fs from "fs";
const [folder, from, to] = [process.argv[2], +process.argv[3], +process.argv[4]];
const ours = new Map(fs.readFileSync(`${folder}/ours-${from}.txt`, "utf8").split("\n").filter(x => x).map(l => [l.slice(0, l.indexOf(" ")), l.slice(l.indexOf(" ") + 1)]));
const args = [[0, 0, 0n], [1, 2, 3n], [0xFFFFFFFF | 0, 7, -5n], [12345, 0x80000000 | 0, 0x123456789ABCDEFn]];
let differ = 0;
for (let seed = from; seed < to; seed++) {
  const module = new WebAssembly.Module(fs.readFileSync(`${folder}/${seed}-plain.wasm`));
  let got = "";
  for (const a of args) {
    const i = new WebAssembly.Instance(module);
    try { got += BigInt.asUintN(64, i.exports.f(...a)) + "," + BigInt.asUintN(64, i.exports.sum()) + " "; } catch (e) { got += "trap "; }
  }
  const mine = (ours.get("" + seed) || "").replace(/trap:\S+(:[^ ]* ?)*?(?= |$)/g, "trap");
  if (!mine.includes("trap") && mine.trim() !== got.trim()) { differ++; console.log(`seed ${seed}\n  v8   ${got}\n  ours ${mine}`); }
}
console.log(`v8 against the core: ${differ} differ`);
