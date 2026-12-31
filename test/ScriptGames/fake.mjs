// A WebGL build of the sample Script Games without Unity: its page, and in the place of the game one that only answers. page.mjs plays with it, and tools/page/test.mjs.
import fs from "node:fs";
import path from "node:path";
import { fill, sample } from "../../tools/page/template.mjs";

/** The names that Unity would put into the page. */
export const theirs = { LOADER_FILENAME: "g.loader.js", DATA_FILENAME: "g.data", FRAMEWORK_FILENAME: "g.framework.js", CODE_FILENAME: "g.wasm", SYMBOLS_FILENAME: "", COMPANY_NAME: 'Me "and" you', PRODUCT_NAME: "Games", PRODUCT_VERSION: "1", USE_WASM: true };

/** Writes the build into the folder and gives its page. games: { "arena.js": "..." }. What the game got stands in window.got. */
export function fakeBuild(folder, games) {
  const page = fill(fs.readFileSync(path.join(sample, "WebPage~/index.html"), "utf8"), theirs);
  fs.mkdirSync(path.join(folder, "Build"), { recursive: true });
  fs.writeFileSync(path.join(folder, "index.html"), page);
  fs.copyFileSync(path.join(sample, "WebPage~/style.css"), path.join(folder, "style.css"));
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
