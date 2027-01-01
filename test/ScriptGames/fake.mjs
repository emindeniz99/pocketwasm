// A WebGL build of the sample Script Games without Unity: its page, and in the place of the game one that only answers. page.mjs plays with it, and tools/page/test.mjs.
import fs from "node:fs";
import path from "node:path";
import { sample } from "../../tools/page/template.mjs";

/** What a template gets from Unity. */
const theirs = { LOADER_FILENAME: "g.loader.js", DATA_FILENAME: "g.data", FRAMEWORK_FILENAME: "g.framework.js", CODE_FILENAME: "g.wasm", SYMBOLS_FILENAME: "", COMPANY_NAME: 'Me "and" you', PRODUCT_NAME: "Games", PRODUCT_VERSION: "1", USE_WASM: true };

/** What Unity does with a template, as far as this one needs it. */
function fill(template, names) {
  const on = [true]
  return template.split("\n").filter(line => {
    const how = line.match(/^#(if|endif)\s*(\w*)/)
    if (how?.[1] === "if") on.push(on.at(-1) && !!names[how[2]])
    if (how?.[1] === "endif") on.pop()
    return !how && on.at(-1)
  }).join("\n").replace(/\{\{\{ (.*?) \}\}\}/g, (_, code) => new Function(...Object.keys(names), `return ${code}`)(...Object.values(names)))
}

/** The same as the page of the website has it. */
export const files = { loader: "g.loader.js", data: "g.data", framework: "g.framework.js", code: "g.wasm", company: 'Me "and" you', product: "Games", version: "1" };

/** Writes the build into the folder and gives its page. games: { "arena.js": "..." }. What the game got stands in window.got. */
export function fakeBuild(folder, games) {
  const page = fill(fs.readFileSync(path.join(sample, "WebPage~/index.html"), "utf8"), theirs);
  fs.mkdirSync(path.join(folder, "Build"), { recursive: true });
  fs.writeFileSync(path.join(folder, "index.html"), page);
  for (const one of ["style.css", "page.js"]) fs.copyFileSync(path.join(sample, "WebPage~", one), path.join(folder, one));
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
    const wrong = c.name + ", in build: " + c.name + (c.name.endsWith(".lua") ? ":12" : ":12:3: ReferenceError") + ": oops is not defined";
    if (isBad) scriptGames("error", wrong + ". The script from before plays on.");
    else scriptGames("note", c.on ? c.name + " begins from the front." : c.name + " has changed, and its state is still there.");
    answer(!isBad, isBad ? wrong : "");
  } };
};`);
  return page;
}
