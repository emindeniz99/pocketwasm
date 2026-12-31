// The page around a WebGL build of the sample Script Games, in Chromium with a game that only answers: the script goes to the game while somebody writes, a mistake marks its line, and an endless loop is written into it.
//   node page.mjs FOLDER [PICTURE.png]     FOLDER: for the files of the page. Needs Playwright
import fs from "node:fs";
import http from "node:http";
import path from "node:path";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url)), sample = path.join(here, "../../unity/Samples/ScriptGames"), [folder, picture] = process.argv.slice(2);
const { chromium } = createRequire(path.join(process.env.NODE_PATH || "/usr/lib/node_modules", "x"))("playwright");
let bad = 0, good = 0;
const is = (what, got, wanted) => { if (got === wanted) return void good++; bad++; console.log(`FAILED ${what}\n  got:    ${got}\n  wanted: ${wanted}`); };

// What Unity does with a template, as far as this one needs it.
fs.mkdirSync(path.join(folder, "Build"), { recursive: true });
const names = { PRODUCT_NAME: "Games", COMPANY_NAME: "Me", PRODUCT_VERSION: "1", LOADER_FILENAME: "g.loader.js", DATA_FILENAME: "g.data", FRAMEWORK_FILENAME: "g.framework.js", CODE_FILENAME: "g.wasm", SYMBOLS_FILENAME: "", USE_WASM: true };
let on = [true];
const page = fs.readFileSync(path.join(sample, "WebPage~/index.html"), "utf8").split("\n").filter(line => {
  const how = line.match(/^#(if|endif)\s*(\w*)/);
  if (how?.[1] === "if") on.push(on.at(-1) && !!names[how[2]]);
  if (how?.[1] === "endif") on.pop();
  return !how && on.at(-1);
}).join("\n").replace(/\{\{\{ (.*?) \}\}\}/g, (_, code) => new Function(...Object.keys(names), `return ${code}`)(...Object.values(names)));
fs.writeFileSync(path.join(folder, "index.html"), page);
fs.copyFileSync(path.join(sample, "WebPage~/style.css"), path.join(folder, "style.css"));
const games = Object.fromEntries(["arena.js", "board.lua"].map(name => [name, fs.readFileSync(path.join(sample, "Resources", name + ".txt"), "utf8")]));
// It answers as ScriptGames.cs does.
fs.writeFileSync(path.join(folder, "Build/g.loader.js"), `window.got = [];
window.createUnityInstance = async (canvas, settings, progress) => {
  progress(0.5);
  window.settings = settings;
  return { SendMessage(object, method, json) {
    const c = JSON.parse(json);
    got.push({ object, method, ...c });
    const answer = (ok, text) => scriptGames("answer", JSON.stringify({ id: c.id, ok, text }));
    if (c.do === "rate") return answer(true, "");
    if (c.do === "games") return answer(true, ${JSON.stringify(JSON.stringify(games))});
    if (c.do === "engine") return answer(false, "a tick");
    const isBad = c.code.includes("while (true)") || c.code.includes("while true") || c.code.includes("oops");
    const wrong = c.name + ", in build: " + c.name + (c.name.endsWith(".js") ? ":12:3: ReferenceError" : ":12") + ": oops is not defined";
    if (isBad) scriptGames("error", wrong + ". The script from before plays on.");
    else scriptGames("note", c.on ? c.name + " begins from the front." : c.name + " has changed, and its state is still there.");
    answer(!isBad, isBad ? wrong : "");
  } };
};`);
const server = http.createServer((q, r) => {
  const file = path.join(folder, q.url === "/" ? "index.html" : q.url);
  if (!fs.existsSync(file)) return r.writeHead(404).end();
  r.setHeader("content-type", { ".html": "text/html", ".css": "text/css", ".js": "text/javascript" }[path.extname(file)] ?? "").end(fs.readFileSync(file));
});
await new Promise(done => server.listen(0, "127.0.0.1", done));
const browser = await chromium.launch(), tab = await browser.newPage({ viewport: { width: 1200, height: 760 } }), errors = [];
tab.on("pageerror", e => errors.push(e.message));
tab.on("console", m => m.type() === "error" && !m.text().includes("404") && errors.push(m.text()));
await tab.goto(`http://127.0.0.1:${server.address().port}/`);
await tab.waitForSelector("[role=tab]");
const last = () => tab.evaluate(() => got.at(-1)), text = id => tab.textContent("#" + id);
is("a tab for each game", (await tab.$$eval("[role=tab]", all => all.map(x => x.textContent))).join(), "arena.js,board.lua");
let c = await last();
is("the first game is sent", [c.object, c.method, c.do, c.name, c.on, c.code === games["arena.js"]].join(), "Script Games,FromPage,script,arena.js,true,true");
is("Unity's files", await tab.evaluate(() => settings.codeUrl + " " + settings.symbolsUrl), "Build/g.wasm undefined");
await tab.fill("#code", games["arena.js"].replace("MONSTER_SPEED = 11", "MONSTER_SPEED = 44"));
await tab.waitForFunction(() => got.at(-1).code.includes("SPEED = 44"));
is("a change goes by itself", (await last()).on, false);
is("and the page says so", await text("message"), "arena.js has changed, and its state is still there.");
await tab.fill("#code", "oops");
await tab.waitForSelector("#message.error");
is("a line that is not there is no mark", await tab.$$eval("#numbers b", all => all.length), 0);
await tab.click("#back");
is("back", await tab.inputValue("#code") === games["arena.js"] && (await last()).code === games["arena.js"], true);
await tab.click("#loop");
is("the loop stands in build", /function build\(\) \{\n  while \(true\) \{\}/.test((await last()).code), true);
is("the wrong line is marked", await text("numbers b"), "12");
if (picture) await tab.screenshot({ path: picture });
await tab.click("text=board.lua");
await tab.click("#loop");
is("the same in Lua", /function build\(\)\n  while true do end/.test((await last()).code), true);
await tab.click("text=arena.js");
is("each tab keeps its text", (await tab.inputValue("#code")).includes("while (true)"), true);
await tab.click("#again");
is("from the front", (await last()).on, true);
await tab.click("#engine");
is("a build without the browser's engine", await tab.isChecked("#engine"), false);
await tab.focus("#code");
await tab.keyboard.press("Tab");
is("the tab key writes", await tab.evaluate(() => document.activeElement.id), "code");
await tab.keyboard.press("Escape");
await tab.keyboard.press("Tab");
is("Escape and tab leave the text", await tab.evaluate(() => document.activeElement.id) !== "code", true);
await tab.evaluate(() => scriptGames("time", "0.123"));
is("the time", await text("time"), "scripts: 0.12 ms of a frame");
await tab.selectOption("#rate", "30");
c = await last();
is("frames a second", c.do + c.x, "rate30");
await tab.selectOption("#rate", "0");
is("and those of the screen", (await last()).x, 0);
await tab.setViewportSize({ width: 390, height: 800 });
is("nothing wider than a phone", await tab.evaluate(() => document.documentElement.scrollWidth <= 390), true);
// In a frame of a page that has the editor: tools/page.
fs.writeFileSync(path.join(folder, "around.html"), `<iframe id="frame" src="index.html" style="width: 600px; height: 500px"></iframe><script>
  window.heard = []; addEventListener("message", e => e.data?.pocketwasm === "said" && heard.push(e.data));
  window.give = (language, text) => document.getElementById("frame").contentWindow.postMessage({ pocketwasm: "script", language, text }, location.origin);
</script>`);
await tab.goto(`http://127.0.0.1:${server.address().port}/around.html`);
const frame = tab.frames()[1], answers = async (language, text) => {
  const before = await tab.evaluate(() => heard.length);
  await tab.evaluate(([language, text]) => give(language, text), [language, text]);
  await tab.waitForFunction(n => heard.length > n, before);
  return JSON.stringify(await tab.evaluate(n => heard.slice(n), before));
};
// It may come while the game still loads.
is("a script that goes well", await answers("js", "function build() {}"), '[{"pocketwasm":"said","ok":true,"error":null,"line":null,"column":null}]');
c = await frame.evaluate(() => got.at(-1));
is("it is a change of the game that plays", [c.name, c.on, c.code].join(), "arena.js,false,function build() {}");
is("a mistake has its place", await answers("js", "oops"), '[{"pocketwasm":"said","ok":false,"error":"arena.js, in build: arena.js:12:3: ReferenceError: oops is not defined","line":12,"column":3}]');
is("another language is another game", await answers("lua", "x = 1") && (c = await frame.evaluate(() => got.at(-1))) && [c.name, c.on].join(), "board.lua,true");
is("a mistake in Lua has no column", await answers("lua", "oops"), '[{"pocketwasm":"said","ok":false,"error":"board.lua, in build: board.lua:12: oops is not defined","line":12,"column":null}]');
await frame.evaluate(() => scriptGames("error", "board.lua, in frame: board.lua:7: later"));
await tab.waitForFunction(() => heard.at(-1).line === 7);
is("one that comes later too", await tab.evaluate(() => heard.at(-1).ok), false);
is("the game has the frame for itself", await frame.isVisible("#code"), false);
is("and is as high as it", await frame.evaluate(() => document.querySelector("canvas").clientHeight > 380), true);
is("no error in the page", errors.join(), "");
await browser.close();
server.close();
console.log(`${bad ? "FAIL" : "PASS"}: ${good} good, ${bad} bad, the page`);
process.exit(bad ? 1 : 0);
