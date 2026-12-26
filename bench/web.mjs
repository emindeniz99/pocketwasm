#!/usr/bin/env node
// web.mjs APP [--files FOLDER]... [--browser chromium|webkit|firefox|jsc] [--stack KB] [--time SECONDS] [--] ARGUMENTS: runs a program that bench/common.sh made with WEB in a browser without a window, prints what it writes, and ends with its code.
// jsc: the engine of Safari as a program, without a page (Ubuntu: libjavascriptcoregtk-bin). --stack: of the thread, for jsc; 1024 is what the main thread of an iPhone has.
// FOLDER: its files stand in the program under the same path. Needs Playwright. The page gives the program one long run, as a game has one frame: nothing is freed before its end.
import { createServer } from "node:http";
import { createRequire } from "node:module";
import { readFileSync, readdirSync, statSync, existsSync } from "node:fs";
import { join, resolve } from "node:path";
import { spawnSync } from "node:child_process";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
const require = createRequire(import.meta.url);
const take = [...process.argv.slice(2)], folders = [], own = [];
let app, browser = "chromium", time = 600, stack = 8192;
while (take.length) {
  const one = take.shift();
  if (one === "--files") folders.push(resolve(take.shift())); else if (one === "--browser") browser = take.shift(); else if (one === "--time") time = +take.shift(); else if (one === "--stack") stack = +take.shift();
  else if (one === "--") own.push(...take.splice(0)); else if (!app) app = resolve(one); else own.push(one);
}
const list = [], add = (path, name) => { if (statSync(path).isDirectory()) for (const f of readdirSync(path)) add(join(path, f), name + "/" + f); else list.push([name, path]); };
add(join(app, "Data"), "/app");
for (const f of folders) add(f, f);
if (browser === "jsc") {
  const script = join(mkdtempSync(join(tmpdir(), "web-")), "run.js");
  writeFileSync(script, `globalThis.crypto ??= { getRandomValues: a => a.map(() => Math.random() * 256) }; globalThis.performance ??= { now: () => preciseTime() * 1000 }; globalThis.console ??= { log: print, warn: print, error: print };
load(${JSON.stringify(join(app, "app.js"))});
(async () => {
  let code = 0;
  try {
    const module = new WebAssembly.Module(readFile(${JSON.stringify(join(app, "app.wasm"))}, "binary"));
    const m = await makeApp({ thisProgram: "/app/app", print, printErr: print, instantiateWasm: (i, done) => { const r = new WebAssembly.Instance(module, i); done(r, module); return r.exports; }, quit: (c, e) => { code = c; throw e; } });
    for (const [name, path] of ${JSON.stringify(list)}) { m.FS.mkdirTree(name.slice(0, name.lastIndexOf("/")) || "/"); m.FS.writeFile(name, readFile(path, "binary")); }
    m.callMain(${JSON.stringify(own)});
  } catch (e) { if (!(e && e.name === "ExitStatus")) { print("THE PAGE ENDS: " + e + "\\n" + (e && e.stack || "").slice(0, 2000)); code = 99; } }
  print("END " + code);
})();`);
  const r = spawnSync("bash", ["-c", `ulimit -s ${stack}; exec jsc "$1"`, "x", script], { encoding: "utf8", maxBuffer: 1 << 28, timeout: time * 1000 });
  const said = r.stdout.trimEnd().split("\n"), last = said.at(-1).startsWith("END ") ? +said.pop().slice(4) : 98;
  console.log(said.join("\n")); if (last === 98) console.log("jsc ended with " + (r.signal ?? r.status) + " " + r.stderr.slice(-300));
  process.exit(last);
}
const page = `<!doctype html><title>app</title><script src="app.js"></script><script>
(async () => {
  const pack = await (await fetch("pack")).arrayBuffer(), n = new DataView(pack).getUint32(0, true), index = JSON.parse(new TextDecoder().decode(new Uint8Array(pack, 4, n)));
  let at = 4 + n, lines = [], code = -1;
  const say = t => { lines.push(t); if (lines.length > 200) send(); }, send = () => { console.log("OUT" + lines.join("\\n")); lines = []; };
  try {
    const m = await makeApp({ thisProgram: "/app/app", print: say, printErr: say, onExit: c => code = c, quit: (c, e) => { code = c; throw e; } });
    for (const [name, size] of index) { const p = name.slice(0, name.lastIndexOf("/")) || "/"; m.FS.mkdirTree(p); m.FS.writeFile(name, new Uint8Array(pack, at, size)); at += size; }
    const from = performance.now();
    try { const r = m.callMain(${JSON.stringify(own)}); if (code === -1) code = r; } catch (e) { if (code === -1) { say("THE PAGE ENDS: " + (e && e.stack || e)); code = 99; } }
    window.took = performance.now() - from;
  } catch (e) { say("THE PAGE ENDS: " + (e && e.stack || e)); code = 98; }
  send(); console.log("END" + (code ?? 0));
})();
</script>`;
const server = createServer((q, a) => {
  const path = q.url.slice(1).split("?")[0];
  if (path === "") { a.setHeader("Content-Type", "text/html"); return a.end(page); }
  if (path === "pack") {
    const index = Buffer.from(JSON.stringify(list.map(([n, p]) => [n, statSync(p).size]))), n = Buffer.alloc(4);
    n.writeUInt32LE(index.length); a.write(n); a.write(index);
    for (const [, p] of list) a.write(readFileSync(p));
    return a.end();
  }
  const f = join(app, path);
  if (!f.startsWith(app) || !existsSync(f)) { a.statusCode = 404; return a.end(); }
  a.setHeader("Content-Type", f.endsWith(".wasm") ? "application/wasm" : "text/javascript"); a.end(readFileSync(f));
}).listen(0, "127.0.0.1");
await new Promise(r => server.on("listening", r));
const play = await require("playwright")[browser].launch();
const tab = await play.newPage();
const code = await new Promise(done => {
  const late = setTimeout(() => { console.log("NOT DONE after " + time + " s"); done(97); }, time * 1000);
  tab.on("console", m => { const t = m.text(); if (t.startsWith("OUT")) console.log(t.slice(3)); else if (t.startsWith("END")) { clearTimeout(late); done(+t.slice(3)); } else console.log(t); });
  tab.on("crash", () => { console.log("THE PAGE CRASHED"); done(96); }); tab.on("pageerror", e => console.log("page error: " + e));
  tab.goto("http://127.0.0.1:" + server.address().port + "/");
});
await play.close(); server.close(); process.exit(code & 255);
