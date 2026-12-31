// The page around a WebGL build of the sample Script Games, in Chromium with a game that only answers: the script goes to the game while somebody writes, a mistake marks its line, and an endless loop is written into it.
//   node page.mjs FOLDER [PICTURE.png]     FOLDER: for the files of the page. Needs Playwright
import fs from "node:fs";
import http from "node:http";
import path from "node:path";
import { createRequire, stripTypeScriptTypes } from "node:module";
import { names, sample } from "../../tools/page/template.mjs";
import { fakeBuild, theirs } from "./fake.mjs";

const [folder, picture] = process.argv.slice(2);
const { chromium } = createRequire(path.join(process.env.NODE_PATH || "/usr/lib/node_modules", "x"))("playwright");
let bad = 0, good = 0;
const is = (what, got, wanted) => { if (got === wanted) return void good++; bad++; console.log(`FAILED ${what}\n  got:    ${got}\n  wanted: ${wanted}`); };

const games = Object.fromEntries(["arena.js", "board.lua"].map(name => [name, fs.readFileSync(path.join(sample, "Resources", name + ".txt"), "utf8")]));
const built = fakeBuild(folder, games);
is("the names of a build can be read from its page", JSON.stringify(names(built)), JSON.stringify(theirs));
const server = http.createServer((q, r) => {
  const file = path.join(folder, q.url === "/" ? "index.html" : q.url);
  if (!fs.existsSync(file)) return r.writeHead(404).end();
  r.setHeader("content-type", { ".html": "text/html", ".css": "text/css", ".js": "text/javascript" }[path.extname(file)] ?? "");
  setTimeout(() => r.end(fs.readFileSync(file)), q.url === "/slow.js" ? 700 : 0);
});
await new Promise(done => server.listen(0, "127.0.0.1", done));
const browser = await chromium.launch(), tab = await browser.newPage({ viewport: { width: 1200, height: 760 } }), errors = [];
tab.on("pageerror", e => errors.push(e.message));
tab.on("console", m => m.type() === "error" && errors.push(m.text()));
const site = `http://127.0.0.1:${server.address().port}/`;
await tab.goto(site);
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
is("the loop is chosen, to take it away with one key", await tab.evaluate(() => code.value.slice(code.selectionStart, code.selectionEnd)), "  while (true) {}  // without an end");
if (picture) await tab.screenshot({ path: picture });
await tab.click("text=board.lua");
await tab.click("#loop");
is("the same in Lua", /function build\(\)\n  while true do end/.test((await last()).code), true);
await tab.click("text=arena.js");
is("each tab keeps its text", (await tab.inputValue("#code")).includes("while (true)"), true);
await tab.evaluate(() => { code.value = "// mine\n" + code.value; code.oninput(); at("tabs").children[1].click(); at("tabs").children[0].click(); });
is("so does a tab that somebody leaves before the text went to the game", (await tab.inputValue("#code")).startsWith("// mine\n"), true);
await tab.press("#code", "Control+s");
is("Ctrl+S sends at once", (await last()).code.startsWith("// mine\n") && !(await last()).on, true);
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
is("the script is a field on a phone, and not a page of 200 lines", await tab.evaluate(() => document.documentElement.scrollHeight < 1600), true);
is("a finger on the game does not pull the page", await tab.evaluate(() => getComputedStyle(document.querySelector("canvas")).touchAction), "none");
is("Safari does not zoom in on the script", await tab.evaluate(() => parseFloat(getComputedStyle(document.getElementById("code")).fontSize) >= 16), true);

{ // A finger: the keyboard of a phone would come with the focus, and hide the game that shall play on.
  const phone = await (await browser.newContext({ viewport: { width: 360, height: 800 }, hasTouch: true, isMobile: true })).newPage();
  await phone.goto(site); await phone.waitForSelector("[role=tab]"); await phone.tap("#loop");
  is("a loop brings no keyboard", await phone.evaluate(() => document.activeElement.id) !== "code" && await phone.evaluate(() => code.value.includes("while (true)")), true);
  is("the names of many games slide, and the page does not", await phone.evaluate(() => { for (const n of "abcd") at("tabs").append(Object.assign(document.createElement("button"), { textContent: "another." + n })); return [document.documentElement.scrollWidth, at("tabs").scrollWidth > 400, at("tabs").offsetHeight < 50].join(); }), "360,true,true");
  await phone.evaluate(() => { at("tabs").lastChild.textContent = texts["last.js"] = "last.js"; open("last.js"); });
  is("the name of the game that plays is in sight", await phone.evaluate(() => at("tabs").lastChild.getBoundingClientRect().right <= 360), true);
  for (const height of [640, 800]) {
    await phone.setViewportSize({ width: 360, height });
    is(`${height} high: the game is upright, and a finger finds a place beside it`, await phone.evaluate(() => { const { width, height } = document.querySelector("canvas").getBoundingClientRect(); return height > width * 1.25 && height < innerHeight * 0.73; }), true);
    is(`${height} high: the script begins one swipe below`, await phone.evaluate(() => { scrollTo(0, 0); return at("paper").getBoundingClientRect().top < innerHeight * 1.25; }), true);
  }
  await phone.close();
}

// A module beside the page changes what the field does. tools/page puts its editor there in this way, and its test.mjs tries that. It comes long after the game here.
fs.writeFileSync(path.join(folder, "with.html"), built.replace("</head>", `<script type="module" src="slow.js"></script>\n</head>`));
fs.writeFileSync(path.join(folder, "slow.js"), `
  window.marked = [];
  Object.assign(scriptPage, {
    first: "own.ts", games: async built => ({ ...built, "own.ts": "let a: number", "board.lua": "-- other" }),
    make: async (text, name, isNew) => text.includes("bad") ? null : text.replace(": number", ""), mark(...a) { marked = a },
  });`);
await tab.goto(site + "with.html"); await tab.waitForSelector("[role=tab]"); await tab.waitForFunction(() => got.at(-1).do === "script");
is("it brings games, and texts for those of the build", (await tab.$$eval("[role=tab]", all => all.map(x => x.textContent))).join() + (await tab.evaluate(() => scriptPage.own["board.lua"])), "arena.js,board.lua,own.ts-- other");
c = await last();
is("the engine gets what it makes of the text", [c.name, c.code, c.on].join(), "own.ts,let a,true");
await tab.fill("#code", "let bad: number"); await tab.waitForTimeout(500);
is("and nothing when it makes none", (await last()).id, c.id);
await tab.fill("#code", "oops"); await tab.waitForSelector("#message.error");
is("it hears of a mistake with line and column", (await tab.evaluate(() => marked)).slice(0, 2).join(), "12,3");
is("no error in the page", errors.join(), "");

// Two texts of one game would go different ways.
const short = text => text.replace(/\/\/.*/g, "").replace(/\s+/g, "");
is("arena.ts of tools/page without its types is arena.js", short(stripTypeScriptTypes(fs.readFileSync(path.join(sample, "../../../tools/page/games/arena.ts.txt"), "utf8"))), short(games["arena.js"]));
await browser.close();
server.close();
console.log(`${bad ? "FAIL" : "PASS"}: ${good} good, ${bad} bad, the page`);
process.exit(bad ? 1 : 0);
