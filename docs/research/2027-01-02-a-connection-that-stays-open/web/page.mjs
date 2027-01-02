// page.mjs APP URL: the program in a page, until it says END.
import { createServer } from "node:http";
import { createRequire } from "node:module";
import { readFileSync, readdirSync, statSync } from "node:fs";
import { join } from "node:path";
const [, , app, url] = process.argv, files = [], add = (path, name) => { if (statSync(path).isDirectory()) for (const f of readdirSync(path)) add(join(path, f), name + "/" + f); else files.push([name, path]); };
add(join(app, "Data"), "/app");
const page = `<!doctype html><script src="app.js"></script><script>(async () => { try {
  const m = await makeApp({ thisProgram: "/app/app", print: t => console.log(t), printErr: t => console.log(t) });
  for (const name of ${JSON.stringify(files.map(f => f[0]))}) { m.FS.mkdirTree(name.slice(0, name.lastIndexOf("/"))); m.FS.writeFile(name, new Uint8Array(await (await fetch("f" + name)).arrayBuffer())); }
  try { m.callMain(["/app/door.wasm", ${JSON.stringify(url)}]); } catch (e) { if (e !== "unwind") throw e; }
} catch (e) { console.log("THE PAGE ENDS: " + (e && e.stack || e)); console.log("END 99"); } })();</script>`;
const server = createServer((q, r) => { const f = files.find(x => "/f" + x[0] === q.url); r.setHeader("content-type", q.url.endsWith(".wasm") ? "application/wasm" : q.url.endsWith(".js") ? "text/javascript" : f ? "application/octet-stream" : "text/html"); r.end(q.url === "/" ? page : f ? readFileSync(f[1]) : q.url === "/app.js" || q.url === "/app.wasm" ? readFileSync(join(app, q.url)) : ""); });
await new Promise(r => server.listen(0, "127.0.0.1", r));
const browser = await createRequire(import.meta.url)("playwright").chromium.launch(), tab = await browser.newPage();
const end = new Promise(r => { tab.on("console", m => m.text().startsWith("END ") ? r(+m.text().slice(4)) : console.log(m.text())); tab.on("pageerror", e => { console.log(String(e)); r(98); }); setTimeout(() => { console.log("nothing came for a minute"); r(97); }, 60000); });
await tab.goto("http://127.0.0.1:" + server.address().port + "/");
const code = await end; await browser.close(); server.close(); process.exit(code);
