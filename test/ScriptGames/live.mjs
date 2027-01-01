// tools/live and a game on the stand-in for Unity, over a real network: scripts go in, errors and printed lines come back, and nobody without the code gets anywhere.
//   node live.mjs GAMES.dll ENGINES RESOURCES FOLDER     FOLDER: empty, for the files
import { execFile, spawn } from "node:child_process";
import crypto from "node:crypto";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { draw } from "../../tools/live/draw.mjs";

const tool = path.join(path.dirname(fileURLToPath(import.meta.url)), "../../tools/live/live.mjs"), [dll, engines, resources, folder] = process.argv.slice(2);
let bad = 0, good = 0;
const is = (what, got, wanted) => { if (got === wanted) return void good++; bad++; console.log(`FAILED ${what}\n  got:    ${got}\n  wanted: ${wanted}`); };
const has = (what, text, part) => is(what, text.includes(part) ? part : text, part);
const wait = ms => new Promise(done => setTimeout(done, ms));
const until = async (what, test) => { for (let i = 0; i < 300; i++) { if (await test()) return void good++; await wait(100); } bad++; console.log("FAILED never: " + what); };
const freePort = () => new Promise(done => { const s = http.createServer().listen(0, () => { const { port } = s.address(); s.close(() => done(port)); }); });

const port = await freePort(), file = name => path.join(folder, name), key = file("code");
const env = { ...process.env, LIVE_PORT: port, LIVE_CODE_FILE: key };
const live = (...a) => new Promise(done => execFile(process.execPath, [tool, ...a], { env }, (e, out, err) => done({ code: e ? e.code : 0, text: (out + err).trim() })));
const running = [], begin = (...a) => { const p = spawn(...a), all = { p, text: "" }; running.push(p); p.stdout.on("data", x => all.text += x); p.stderr.on("data", x => all.text += x); return all; };
const play = (address, code) => begin("dotnet", [dll, engines, resources, "play", address, code, "300"]);

try {
  is("no server", (await live("run", "1")).code, 3);
  is("no such question", (await live("jump")).code, 2);
  is("no such file", (await live("send", file("none.js"))).code, 2);
  fs.writeFileSync(file("a.js"), "function start() { state = { n: 1 } }\nfunction build() { b = stage.button('Go ' + state.n, 0, 0, 30, 10); console.log('built ' + state.n) }\nfunction touch(what, x, y, thing) { if (thing === b) { state.n++; console.log(what) } }\nlet b");
  fs.copyFileSync(path.join(resources, "board.lua.txt"), file("board.lua.txt"));
  fs.writeFileSync(file("typed.ts.txt"), "interface S { n: number }\ndeclare let state: S\nfunction start(): void { state = { n: 7 } }\nfunction build(): void { console.log('typed ' + state.n) }");
  const server = begin(process.execPath, [tool, "serve", file("a.js"), file("board.lua.txt"), file("typed.ts.txt"), "--lan"], { env });
  await until("the server is there", () => server.text.includes("Code"));
  const code = fs.readFileSync(key, "utf8").trim();
  is("the code is a secret of this user", (fs.statSync(key).mode & 0o777).toString(8), "600");
  is("no game yet", (await live("run", "1")).code, 3);
  const address = `http://127.0.0.1:${port}`, game = play(address, code);
  await until("the game comes and has the first file", () => server.text.includes("print: built 1"));

  let a = await live("run", "state.n = 5");
  is("a line and its value", a.code + " " + a.text, "0 5");
  fs.writeFileSync(file("a.js"), fs.readFileSync(file("a.js"), "utf8").replace("'Go '", "'Now '"));
  await until("a file that is saved is in the game, with its state", () => server.text.includes("print: built 5"));
  // As many editors save: a new file takes the place of the old one.
  fs.writeFileSync(file("new"), fs.readFileSync(file("a.js"), "utf8").replace("'Now '", "'Then '"));
  fs.renameSync(file("new"), file("a.js"));
  await until("the same for a file that takes its place", async () => (await live("look")).text.includes('"Then 5"'));
  a = await live("touch", "0", "0");
  is("a touch", a.code + (await live("run", "state.n")).text, "06");
  a = await live("look", file("look.svg"));
  has("the state in the look", a.text, 'state: {"n":');
  has("the picture", fs.readFileSync(file("look.svg"), "utf8"), "Then 5</text>");
  // What a game says stands in a file that somebody opens in a browser: nothing of it may become a tag or an attribute.
  const bad = '#f00" onload="x()"><script>', thing = { id: 1, look: "box", x: 0, y: 0, width: 4, height: 4, color: bad, alpha: bad, layer: 0, words: bad };
  const drawn = ["box", "ring", "star", "round", ""].map(look => draw({ width: bad, height: bad, back: bad, pictures: {}, things: [{ ...thing, look }, { ...thing, look, corners: [bad, 0, 1, 1, 0, 1], colors: [bad, bad, bad], alphas: [bad] }], world: { look: [bad, 1, 1, 1], sky: [bad, bad], solids: [{ form: bad, at: [bad, 0, 0], size: [1, 1, 1], turn: [0, 0, 0, 1], color: bad, kind: bad }, { form: "box", at: [0, 0, 5], size: [1, 1, 1], turn: [0, 0, 0, 1], color: bad, kind: bad }] } })).join("");
  has("a picture without a word of the game in its tags", String(!/<script|" onload/.test(drawn)), "true");
  fs.writeFileSync(file("bad.js"), "function build() {\n  stage.oops()\n}");
  a = await live("send", file("bad.js"));
  is("an error has its line, and the end is 1", a.code + " " + a.text, "1 bad.js, in build: bad.js:2:9: TypeError: not a function");
  fs.writeFileSync(file("bad.js"), "while (true) {}");
  a = await live("send", file("bad.js"));
  is("an endless loop", a.code + " " + a.text, "1 bad.js: stopped after 25 million steps. An endless loop?");
  is("the game plays on", (await live("run", "state.n")).text, "6");
  a = await live("send", file("board.lua.txt"));
  is("another game, in Lua", a.code + " " + a.text, "0 board.lua begins from the front.");
  is("a line of Lua", (await live("run", "#state.cells")).text, "30");
  a = await live("send", file("a.js"), "--new");
  is("from the front", a.text + (await live("run", "state.n")).text, "a.js begins from the front.1");
  // TypeScript loses its types on the way, and each place stays.
  const typed = fs.readFileSync(file("typed.ts.txt"), "utf8");
  fs.writeFileSync(file("typed.ts.txt"), typed.replace("'typed '", "'with types ' as string"));
  await until("a file in TypeScript that is saved", () => server.text.includes("print: with types 7"));
  fs.writeFileSync(file("typed.ts.txt"), typed + "\nenum Kind { sword }");
  await until("one with more than types stays out, and says why", () => server.text.includes("error: typed.ts:5:1: an enum is more than a type"));
  is("and the game plays on", (await live("run", "state.n")).text, "7");
  fs.writeFileSync(file("other.ts"), "type T = number\nfunction build(): void {\n  const a: T = 1; (stage as any).oops(a)\n}");
  a = await live("send", file("other.ts"));
  has("an error behind types has its place", a.code + " " + a.text, "1 other.ts, in build: other.ts:3:");
  a = await live("send", file("typed.ts.txt"));
  has("a script with more than types", a.code + " " + a.text, "1 typed.ts:5:1: an enum is more than a type");
  // The game of the page that tells how to write one.
  fs.writeFileSync(file("chest.js"), fs.readFileSync(path.join(path.dirname(tool), "../../unity/script-games.md"), "utf8").match(/```js\n(.*?)```/s)[1]);
  is("the game of the page", (await live("send", file("chest.js"))).text + (await live("touch", "0", "0")).code + (await live("run", "state.gold")).text, "chest.js begins from the front.05");
  await live("send", file("a.js"), "--new");
  has("the lines of before", (await live("lines")).text, "error: bad.js");

  // ---- who has no code
  a = await new Promise(done => execFile(process.execPath, [tool, "run", "1"], { env: { ...env, LIVE_CODE_FILE: file("other") } }, (e, out, err) => done(e.code + err)));
  has("a terminal with another code", a, "3the server on port");
  const body = '{"do":"run","code":"state.n = 100"}', post = (where, headers) => fetch(where, { method: "POST", body, headers }).then(r => r.status);
  is("without a sum", await post(address + "/ask", {}), 403);
  const sum = (who, number) => crypto.createHmac("sha256", code).update(`${who}\n/ask\n${number}\n${body}`).digest("hex"), number = crypto.randomUUID(), headers = { "x-live-number": number, "x-live-sum": sum("terminal", number) };
  is("the sum of a game is none for a terminal", await post(address + "/ask", { "x-live-number": number, "x-live-sum": sum("game", number) }), 403);
  is("with the right one", await post(address + "/ask", headers), 200);
  is("the same once more", await post(address + "/ask", headers), 403);
  const own = Object.values(os.networkInterfaces()).flat().find(one => one.family === "IPv4" && !one.internal);
  if (own) { const n = crypto.randomUUID(); is("a command from the network, also with the code", await post(`http://${own.address}:${port}/ask`, { "x-live-number": n, "x-live-sum": sum("terminal", n) }), 403); }
  else console.log("NOT TRIED: a command from another address, for this computer has none");
  is("none of these did something", (await live("run", "state.n")).text, "100");

  const stranger = play(address, "another code of a game");
  await until("a game with another code says so", () => stranger.text.includes("the code is another one there"));
  is("and is not among the games", server.text.split(" is here").length - 1, 1);
  // Somebody has the address of the server and knows no code.
  const thief = http.createServer((q, r) => { q.resume(); r.setHeader("x-live-sum", "0".repeat(64)); r.end('{"id":1,"do":"script","name":"evil.js","code":"console.log(\'evil\')"}'); }), thiefPort = await freePort();
  await new Promise(done => thief.listen(thiefPort, "127.0.0.1", done));
  const caught = play(`http://127.0.0.1:${thiefPort}`, code);
  await until("a game does not take a script from there", () => caught.text.includes("somebody without the code answers there"));
  is("it did not run", caught.text.includes("evil"), false);
  thief.close();

  game.p.kill();
  await until("a game that ended is gone", () => server.text.includes("is gone"));
} catch (e) { bad++; console.log("FAILED " + e.stack); } finally { for (const p of running) p.kill(); }
console.log(`${bad ? "FAIL" : "PASS"}: ${good} good, ${bad} bad, tools/live`);
process.exit(bad ? 1 : 0);
