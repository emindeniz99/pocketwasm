// jz.mjs SCRIPT.js OUT.wasm: compiles a script with JZ. modules.sh puts it beside the package.
import { compile } from "jz";
import fs from "node:fs";
const out = compile(fs.readFileSync(process.argv[2], "utf8"), { host: "wasi" });
fs.writeFileSync(process.argv[3], out.wasm ?? out);
