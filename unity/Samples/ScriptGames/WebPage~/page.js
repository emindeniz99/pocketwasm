// The script of the page: what stands in the field goes to the game while somebody writes. index.html says which files Unity made.
const at = id => document.getElementById(id), code = at("code");
const texts = {}, own = {};      // of each game: the text now, and as it came
let unity, game, timer, wrongLine = 0, next = 1, turn = 0;
const asked = new Map();
// By then a module of the page has run, or did not load.
const isReady = new Promise(then => document.addEventListener("DOMContentLoaded", then));

// What this page asks of the field for the script. A module beside this page can put an editor in its place and change these: tools/page/page/games.js of the repository does.
const page = window.scriptPage = {
  read: () => code.value,
  write(text) { code.value = text; count(); },
  begin(text, name) { page.write(text); code.scrollTop = 0; },          // the text of another game
  mark(line, column, text) { wrongLine = line; count(); },               // a mistake, or 0 for none
  // A place that somebody has to see. On a phone the keyboard would come with the focus, and hide the game.
  show(line, length) {
    const from = code.value.split("\n").slice(0, line - 1).join("\n").length + 1;
    if (matchMedia("(pointer: fine)").matches) code.focus();
    code.setSelectionRange(from, from + length);
    code.scrollTop = (line - 6) * 19;
  },
  games: async built => built,                                           // the texts by their names, such as { "arena.js": "..." }. The first one begins
  make: async (text, name, isNew) => text,                               // what the engine gets. null: nothing, for it has a mistake
  // And this is for such a module.
  texts, own, open, send, say,
  changed() { texts[game] = page.read(); clearTimeout(timer); timer = setTimeout(() => send(false), 350); },
};

// A command for the game, and what to do with its answer. Commands: ScriptGames.cs, class Command.
function ask(command, then) {
  command.id = next++;
  if (then) asked.set(command.id, then);
  unity.SendMessage("Script Games", "FromPage", JSON.stringify(command));
}

function say(text, isError) {
  at("message").textContent = text;
  at("message").className = isError ? "error" : "";
  // "arena.js:12:5: ..." marks line 12.
  const [, line, column] = isError && text.match(/\.(?:js|ts|lua):(\d+)(?::(\d+))?/) || [];
  page.mark(Number(line || 0), Number(column || 0), text);
}

function count() {
  const lines = code.value.split("\n").length;
  at("numbers").innerHTML = Array.from({ length: lines }, (_, i) => i + 1 === wrongLine ? `<b>${i + 1}</b>` : i + 1).join("\n");
  at("numbers").scrollTop = code.scrollTop;
}

// The game calls it through ScriptGames.jslib.
window.scriptGames = (kind, text) => {
  if (kind === "answer") {
    const answer = JSON.parse(text);
    asked.get(answer.id)?.(answer);
    asked.delete(answer.id);
  } else if (kind === "time") at("time").textContent = `scripts: ${Number(text).toFixed(2)} ms of a frame`;
  else if (kind === "print") console.log(text);
  else if (kind !== "ready") say(text, kind === "error");
};

async function send(isNew) {
  clearTimeout(timer);
  const name = game, mine = ++turn, script = await page.make(texts[name] = page.read(), name, isNew);
  // Somebody wrote on, or went to another game.
  if (script !== null && mine === turn) ask({ do: "script", name, code: script, on: isNew });
}

function open(name) {
  game = name;
  page.begin(texts[name], name);
  for (const tab of at("tabs").children) {
    tab.setAttribute("aria-selected", tab.textContent === name);
    if (tab.textContent === name) tab.scrollIntoView({ block: "nearest", inline: "center" });
  }
  send(true);
}

code.oninput = () => { count(); page.changed(); };
code.onscroll = () => { at("numbers").scrollTop = code.scrollTop; };
code.onkeydown = e => {
  // Tab writes two blanks, and Escape before it leaves the text.
  if (e.key === "Escape") code.leaves = true;
  else if (e.key === "Tab" && !e.shiftKey && !code.leaves) { e.preventDefault(); code.setRangeText("  ", code.selectionStart, code.selectionEnd, "end"); code.oninput(); }
  else if (e.key !== "Shift") code.leaves = false;
};
// Ctrl+S sends at once.
at("paper").addEventListener("keydown", e => { if ((e.ctrlKey || e.metaKey) && e.key === "s") { e.preventDefault(); send(false); } });
at("back").onclick = () => { page.write(own[game]); send(false); };
at("again").onclick = () => send(true);
at("engine").onchange = () => ask({ do: "engine", on: at("engine").checked }, a => { if (!a.ok) { at("engine").checked = false; say("This build has no part for it: " + a.text, true); } });
at("rate").onchange = () => ask({ do: "rate", x: Number(at("rate").value) });
at("loop").onclick = () => {
  const loop = game.endsWith(".lua") ? "  while true do end  -- without an end\n" : "  while (true) {}  // without an end\n";
  const text = page.read(), begin = text.indexOf("\n", text.search(/^function build\(/m)) + 1;
  if (!text.includes(loop) && begin) {
    page.write(text.slice(0, begin) + loop + text.slice(begin));
    page.show(text.slice(0, begin).split("\n").length, loop.length - 1);
  }
  send(false);
};

// The names of the files that Unity made, and of the game.
const files = JSON.parse(at("build").textContent), loader = document.createElement("script");
loader.src = "Build/" + files.loader;
loader.onerror = () => say("The game did not load.", true);
loader.onload = () => createUnityInstance(at("unity-canvas"), {
  dataUrl: "Build/" + files.data,
  frameworkUrl: "Build/" + files.framework,
  codeUrl: files.code && "Build/" + files.code,
  symbolsUrl: files.symbols && "Build/" + files.symbols,
  streamingAssetsUrl: "StreamingAssets",
  companyName: files.company,
  productName: files.product,
  productVersion: files.version,
  // Unity opens a window for each error that the page hears of. One without a file is of somebody else's script, such as the one that Safari runs for Share.
  errorHandler: (text, file) => !file && text.startsWith("Script error"),
}, part => say(`The game loads: ${Math.round(part * 100)} %`)).then(async instance => {
  unity = instance;
  await isReady;
  ask({ do: "games" }, async answer => {
    Object.assign(own, await page.games(JSON.parse(answer.text)));
    for (const name of Object.keys(own)) {
      texts[name] ??= own[name];
      const tab = document.createElement("button");
      tab.role = "tab";
      tab.textContent = name;
      tab.onclick = () => open(name);
      at("tabs").append(tab);
    }
    open(page.first ?? Object.keys(own)[0]);
  });
}, error => say(String(error), true));
document.body.append(loader);
