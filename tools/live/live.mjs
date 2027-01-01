#!/usr/bin/env node
// Save a script, and the game that runs shows it: in Unity's editor or on a phone, with the sample Script Games and its component Live Link.
//   node tools/live/live.mjs serve FILE.. [--lan] [--port 8123]
//        The server, until Ctrl+C. The game gets the first file when it comes, and each file when you save it. Shows what the game prints and what goes wrong.
//        --lan: also for a phone in the same network. Without it only this computer reaches it.
// With the server running, in another terminal:
//   node tools/live/live.mjs send FILE [--new]          a script, now. --new: from the front, without the state of before
//        A FILE that ends in .ts loses its types before the game gets it. Your editor checks them, and nothing here does.
//   node tools/live/live.mjs run CODE                   a line in the script that plays, and its value
//   node tools/live/live.mjs touch X Y [X2 Y2] [SECONDS]   a finger, as the script counts: 0 0 is the middle
//   node tools/live/live.mjs look [OUT.svg]             what is on the screen, and the state. With a file also as a picture
//   node tools/live/live.mjs lines                      what the game said since the server began, the last 200 lines
// The end: 0 it went well, 1 the script or the game said no, 2 the question was wrong, 3 no server or no game is there.
// Node 18 or later, and nothing else. The code that game and server know is in ~/.pocketwasm-live, made at the first start.
import crypto from "node:crypto";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { isTypeScript, stripper } from "../typescript/typescript.mjs";
import { draw } from "./draw.mjs";

const end = (code, text) => { (code ? console.error : console.log)(text); process.exit(code); };
const usage = fs.readFileSync(fileURLToPath(import.meta.url), "utf8").split("\n").filter(line => line.startsWith("//")).map(line => line.slice(3)).join("\n");
const [what, ...rest] = process.argv.slice(2);
const has = name => { const at = rest.indexOf(name); if (at >= 0) rest.splice(at, 1); return at >= 0; };
const value = (name, other) => { const at = rest.indexOf(name); return at < 0 ? other : rest.splice(at, 2)[1]; };
const isLan = has("--lan"), isNew = has("--new"), port = Number(value("--port", process.env.LIVE_PORT ?? 8123));
const strange = what === "run" ? undefined : rest.find(one => /^--/.test(one));
if (strange) end(2, `no option ${strange}\n\n${usage}`);

// The code. It never goes over the network: each message has a sum over its text, a new number and the code.
const file = process.env.LIVE_CODE_FILE ?? path.join(os.homedir(), ".pocketwasm-live");
function codeOf() {
  try { fs.writeFileSync(file, crypto.randomBytes(12).toString("hex") + "\n", { flag: "wx", mode: 0o600 }); }
  catch (e) { if (e.code !== "EEXIST") throw e; }
  const code = fs.readFileSync(file, "utf8").trim();
  if (code.length < 12) end(2, `${file} has no code of 12 letters or more. Delete it, and the next start makes one`);
  return code;
}
const sum = text => crypto.createHmac("sha256", codeOf.kept ??= codeOf()).update(text).digest("hex");
const same = (a, b) => typeof a === "string" && a.length === b.length && crypto.timingSafeEqual(Buffer.from(a), Buffer.from(b));

// Unity takes only files that end in .txt for texts: arena.js.txt is arena.js.
const nameOf = one => path.basename(one).replace(/\.txt$/, "");
function read(one) {
  try { return fs.readFileSync(one, "utf8"); } catch (e) { end(2, `${one} cannot be read: ${e.code}`); }
}
// As the game runs it. An Error says where a script has more than types.
const plain = (one, code) => isTypeScript(one) ? (plain.strip ??= stripper(fs.readFileSync(new URL("../typescript/typescript.wasm", import.meta.url))))(code, nameOf(one)) : code;
function script(one, on) {
  const code = read(one);
  try { return { do: "script", name: nameOf(one), code: plain(one, code), on }; } catch (e) { end(1, e.message); }
}

if (what === "serve") serve(rest);
else if (what === "send" && rest.length === 1) ask(script(rest[0], isNew));
else if (what === "run" && rest.length === 1) ask({ do: "run", code: rest[0] });
else if (what === "touch" && [2, 3, 4, 5].includes(rest.length) && rest.every(one => Number.isFinite(Number(one)))) {
  const n = rest.map(Number), isWay = n.length > 3, seconds = (isWay ? n[4] : n[2]) ?? (isWay ? 0.3 : 0.05);
  ask({ do: "touch", x: n[0], y: n[1], toX: isWay ? n[2] : n[0], toY: isWay ? n[3] : n[1], seconds }, (seconds + 0.2) * 1000);
} else if (what === "look" && rest.length < 2) ask({ do: "look" });
else if (what === "lines" && !rest.length) ask({ do: "lines" });
else end(2, usage);

// ---- a command, from another terminal

async function ask(command, waits = 0) {
  const body = JSON.stringify(command), number = crypto.randomUUID();
  let answer, got;
  try {
    answer = await fetch(`http://127.0.0.1:${port}/ask`, { method: "POST", body, headers: { "x-live-number": number, "x-live-sum": sum(`terminal\n/ask\n${number}\n${body}`) } });
    got = await answer.text();
  } catch { end(3, `no server on port ${port}: node tools/live/live.mjs serve FILE`); }
  if (answer.status === 403) end(3, `the server on port ${port} has another code than ${file}`);
  if (!same(answer.headers.get("x-live-sum"), sum(`server\n${number}\n${got}`))) end(3, `on port ${port} is another server`);
  const all = JSON.parse(got);
  if (all.lines) end(0, all.lines.join("\n"));
  if (!all.answers.length) end(3, "no game is there: press Play with the component Live Link beside Script Games");
  if (waits) await new Promise(done => setTimeout(done, waits));
  for (const one of all.answers) {
    // With several games each line says which one it is.
    const who = all.answers.length > 1 ? one.game + ": " : "";
    if (command.do === "look" && one.ok) show(JSON.parse(one.text), who, one.game);
    else (one.ok ? console.log : console.error)(who + (one.text || "done"));
  }
  process.exit(all.answers.every(one => one.ok) ? 0 : 1);
}

function show(all, who, game) {
  const s = all.screen;
  console.log(`${who}${all.game || "no script"}: the screen shows ${s.width} x ${s.height} at least, pace ${s.pace}, scripts take ${all.milliseconds} ms of a frame`);
  console.log("state: " + JSON.stringify(all.state));
  for (const t of s.things.filter(t => !t.spark))
    console.log([`#${t.id}`, t.look || "text", `at ${t.x} ${t.y}`, `size ${t.width} ${t.height}`, t.color, `layer ${t.layer}`, t.group && `group ${t.group}`, t.button && "button", t.words && JSON.stringify(t.words)].filter(Boolean).join("  "));
  if (!rest[0]) return;
  const out = who ? rest[0].replace(/(\.svg)?$/, `-${game}.svg`) : rest[0];
  fs.writeFileSync(out, draw(s));
  console.log(`${out}: a picture of it`);
}

// ---- the server

function serve(files) {
  if (!files.length) end(2, usage);
  // By its name a game knows whether a script is a change, so two files cannot share one.
  const first = script(files[0], false), known = new Map(files.map(one => [path.resolve(one), read(one)]));
  if (new Set(files.map(nameOf)).size < files.length) end(2, "two files have the same name");
  const games = new Map(), said = [], seen = new Set();
  let last = first, next = 1;
  const time = () => new Date().toTimeString().slice(0, 8);
  const say = text => { const line = `${time()} ${text}`; console.log(line); said.push(line); if (said.length > 200) said.shift(); };

  // A command for one game: its answer, or null when none came.
  const give = (game, command) => new Promise(done => {
    const id = next++, timer = setTimeout(() => { game.open.delete(id); done(null); }, 15000);
    game.open.set(id, answer => { clearTimeout(timer); done({ game: game.name, ok: answer.ok, text: answer.text }); });
    game.queue.push({ id, ...command });
    game.wake?.();
  });
  const giveAll = async command => {
    if (command.do === "script") last = command;
    return (await Promise.all([...games.values()].map(game => give(game, command)))).filter(Boolean);
  };

  const server = http.createServer(async (q, r) => {
    const number = q.headers["x-live-number"], url = new URL(q.url, "http://x"), isTerminal = url.pathname === "/ask";
    const chunks = [];
    let size = 0;
    for await (const one of q) { if ((size += one.length) > 4 << 20) return q.destroy(); chunks.push(one); }
    const body = Buffer.concat(chunks).toString();
    const no = () => { r.writeHead(403); r.end(); };
    // A number serves once, so nobody can send again what he heard.
    if (!/^[\w-]{16,64}$/.test(number ?? "") || seen.has(number) || !same(q.headers["x-live-sum"], sum(`${isTerminal ? "terminal" : "game"}\n${q.url}\n${number}\n${body}`))) return no();
    seen.add(number);
    if (seen.size > 100000) seen.delete(seen.values().next().value);
    const reply = text => { r.writeHead(200, { "content-type": "application/json", "x-live-sum": sum(`server\n${number}\n${text}`) }); r.end(text); };
    if (isTerminal) {
      if (!/^(::1|(::ffff:)?127\.)/.test(q.socket.remoteAddress)) return no();
      const command = JSON.parse(body);
      return reply(JSON.stringify(command.do === "lines" ? { lines: said } : { answers: await giveAll(command) }));
    }
    const name = url.searchParams.get("game") ?? "game";
    let game = games.get(name);
    if (!game) {
      games.set(name, game = { name, queue: [], open: new Map() });
      say(`${name} is here`);
      give(game, last);
    }
    clearTimeout(game.gone);
    // A game asks again at once. One that is silent has ended, or its phone sleeps.
    const leave = () => { game.gone = setTimeout(() => { games.delete(name); say(`${name} is gone`); }, 8000); };
    if (url.pathname === "/said") {
      const { lines = [], answers = [] } = JSON.parse(body);
      for (const one of lines) say(`${games.size > 1 ? name + " " : ""}${one.kind}: ${one.text}`);
      for (const one of answers) { game.open.get(one.id)?.(one); game.open.delete(one.id); }
      if (!game.wake) leave();
      return reply("");
    }
    if (url.pathname !== "/next") return no();
    // Until there is a command, ten seconds at most.
    if (!game.queue.length) await new Promise(done => { game.wake = done; setTimeout(done, 10000); r.on("close", done); });
    game.wake = null;
    leave();
    if (r.destroyed) return;
    reply(game.queue.length ? JSON.stringify(game.queue.shift()) : "");
  });
  server.on("error", e => end(3, e.code === "EADDRINUSE" ? `port ${port} is taken: is another one running? --port takes another` : e.message));
  server.listen(port, isLan ? undefined : "127.0.0.1", () => {
    const own = Object.values(os.networkInterfaces()).flat().filter(one => one.family === "IPv4" && !one.internal).map(one => `http://${one.address}:${server.address().port}`);
    console.log(`Address  http://127.0.0.1:${server.address().port}${isLan ? ", from a phone " + (own.join(" or ") || "no network is there") : ""}`);
    console.log(`Code     ${codeOf()}`);
    console.log("Put both into the component Live Link of a development build. The editor on this computer finds them by itself.");
  });

  // Many editors write a new file in place of the old one, so the folder is watched and not the file.
  for (const folder of new Set([...known.keys()].map(one => path.dirname(one)))) {
    let timer;
    fs.watch(folder, () => {
      clearTimeout(timer);
      timer = setTimeout(async () => {
        for (const [one, before] of known) {
          let code;
          try { code = fs.readFileSync(one, "utf8"); } catch { continue; } // between two files of the editor
          if (path.dirname(one) !== folder || code === before || !code.length) continue;
          known.set(one, code);
          say(`${path.basename(one)} was saved`);
          let runs;
          try { runs = plain(one, code); } catch (e) { say(`error: ${e.message}`); continue; }
          await giveAll({ do: "script", name: nameOf(one), code: runs, on: false });
        }
      }, 60);
    });
  }
}
