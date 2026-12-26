#!/usr/bin/env node
// web-stack.mjs APP MODULES [--with chromium|jsc] [--stack KB]... [--hold NESTING NATIVE | --native] [--ways PART]: how deep each way of StackPart.cs goes in a browser before the page ends. APP and MODULES: what stack.sh web printed.
// A browser gives calls a stack of its own, which nobody can look at, and ends the page with a RangeError that C# never sees. So this makes a new program for each try and halves the distance.
// jsc: Safari's engine as a program (Ubuntu: libjavascriptcoregtk-bin). It allows 5 MB, or all but 128 KB of a smaller thread: --stack 1024 is the main thread of an iPhone, which has 1 MB. chromium: Playwright's, about 1 MB, --stack is its flag.
// --native: for the ways of compiled functions the largest Limits.NativeStack, in bytes, that stops them before the page ends. 1048576 is where Limits.Depth stops them.
// --hold: goes along each way until these limits stop it, 0 for the usual ones, and says where the page ends before that. Then it ends with 1.
import { spawnSync } from "node:child_process";
import { createRequire } from "node:module";
import { mkdtempSync, readFileSync, readdirSync, statSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
const take = process.argv.slice(2), stacks = [], places = [];
let how = "chromium", hold = null, part = "";
while (take.length) {
  const one = take.shift();
  if (one === "--with") how = take.shift(); else if (one === "--stack") stacks.push(+take.shift()); else if (one === "--hold") hold = [take.shift(), take.shift()]; else if (one === "--native") { hold = ["native"]; part ||= "compiled"; } else if (one === "--ways") part = take.shift(); else places.push(resolve(one));
}
const [app, modules] = places, files = [];
const add = (path, name) => { if (statSync(path).isDirectory()) for (const f of readdirSync(path)) add(join(path, f), name + "/" + f); else files.push([name, path]); };
add(join(app, "Data"), "/app"); add(modules, "/modules");

// Runs in the engine that is tested: needs makeApp, code (the bytes of app.wasm), files ([name, bytes]) and say.
const asks = String(async function (makeApp, code, files, say, hold, part) {
  const module = new WebAssembly.Module(code);
  const run = async (...words) => {
    const lines = [];
    const m = await makeApp({ thisProgram: "/app/app", print: t => lines.push(t), printErr: t => lines.push(t), instantiateWasm: (i, done) => { const r = new WebAssembly.Instance(module, i); done(r, module); return r.exports; }, quit: (c, e) => { throw e; } });
    for (const [name, bytes] of files) { m.FS.mkdirTree(name.slice(0, name.lastIndexOf("/"))); m.FS.writeFile(name, bytes); }
    try { m.callMain([...words.map(String), "/modules"]); } catch (e) { if (e instanceof RangeError || /call stack|recursion/i.test(e && e.message)) return null; if (!(e && e.name === "ExitStatus")) lines.push("" + (e && e.stack || e)); }
    return lines.join("\n");
  };
  for (const way of (await run("names", "x")).split("\n")) {
    if (!way.includes(part)) continue;
    if (hold && hold[0] === "native") {
      let good = 0, bad = (1 << 20) + 1;
      for (let n = 1 << 20; bad - good > 8192; n = good + bad >> 1) if (await run("hold", 1 << 30, n, way) === null) bad = n; else good = n;
      say(way + "\t" + good); continue;
    }
    if (hold) { const r = await run("hold", ...hold, way); say(way + "\t" + (r === null ? "THE PAGE ENDS" : r.replace(/\s+/g, " "))); continue; }
    let good = 0, bad = 1 << 18, other = "";
    for (let n = 64; good < bad - 1 && bad - good > good / 50; n = bad === 1 << 18 ? n * 2 : good + bad >> 1) {
      if (n >= bad) break;
      const r = await run("reach", way, n);
      if (r === null) bad = n; else { good = n; if (!/^REACHED $/.test(r)) other = r; }
    }
    say(way + "\t" + good + "\t" + other.replace(/\s+/g, " ").slice(0, 200));
  }
});

async function ask(stack) {
  const lines = [];
  if (how === "jsc") {
    const script = join(mkdtempSync(join(tmpdir(), "stack-")), "ask.js");
    writeFileSync(script, `globalThis.crypto ??= { getRandomValues: a => a.map(() => Math.random() * 256) }; globalThis.performance ??= { now: () => preciseTime() * 1000 }; globalThis.console ??= { log: print, warn: print, error: print };
load(${JSON.stringify(join(app, "app.js"))});
(${asks})(makeApp, readFile(${JSON.stringify(join(app, "app.wasm"))}, "binary"), ${JSON.stringify(files)}.map(([n, p]) => [n, readFile(p, "binary")]), print, ${JSON.stringify(hold)}, ${JSON.stringify(part)}).catch(e => print("FAILED " + e + e.stack));`);
    const r = spawnSync("bash", ["-c", `ulimit -s ${stack ?? 8192}; exec jsc "$1"`, "x", script], { encoding: "utf8", maxBuffer: 1 << 26 });
    lines.push(...r.stdout.trim().split("\n")); if (r.status !== 0) lines.push("jsc ended with " + (r.signal ?? r.status) + " " + r.stderr.slice(-300));
  } else {
    const play = await createRequire(import.meta.url)("playwright")[how].launch(stack ? { args: ["--js-flags=--stack-size=" + stack] } : {});
    const tab = await play.newPage(); tab.on("crash", () => { console.log("THE PAGE CRASHED"); process.exit(1); });
    await tab.exposeFunction("say", t => lines.push(t)); await tab.addScriptTag({ path: join(app, "app.js") });
    const b64 = p => readFileSync(p).toString("base64");
    await tab.evaluate(async ([asks, code, files, hold, part]) => {
      const bytes = t => Uint8Array.from(atob(t), c => c.charCodeAt(0));
      await (0, eval)("(" + asks + ")")(makeApp, bytes(code), files.map(([n, t]) => [n, bytes(t)]), window.say, hold, part);
    }, [asks, b64(join(app, "app.wasm")), files.map(([n, p]) => [n, b64(p)]), hold, part]);
    await play.close();
  }
  return lines;
}
const all = new Map(), kinds = stacks.length ? stacks : [undefined];
for (const s of kinds) for (const line of await ask(s)) { const [way, ...rest] = line.split("\t"); if (!all.has(way)) all.set(way, []); all.get(way).push(rest.join(" ").trim()); }
console.log("way\t" + kinds.map(s => how + (s ? " " + s + " KB" : "")).join("\t"));
for (const [way, cells] of all) console.log(way + "\t" + cells.join("\t"));
if (hold && [...all.values()].flat().some(c => c.includes("THE PAGE ENDS") || c.includes("Unhandled")) || [...all.keys()].some(w => /^(FAILED|jsc ended)/.test(w))) process.exitCode = 1;
