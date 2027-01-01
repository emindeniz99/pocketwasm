// Writes the Unity package into a folder: the sources of the core, the source generator for [Guest], the component, the importer, the page of settings, the samples, and a .meta file for everything.
//   node unity/stage.mjs OUT [ZIP]
// OUT can be MyGame/Packages/com.emindeniz99.pocketwasm: Unity finds it there by itself. An older package there is replaced. With ZIP also as a zip with that one folder in it, for the folder Packages of a project.
// Needs Node 18 or later and nothing else, on Windows too. All is read and made before anything is deleted.
import crypto from "node:crypto";
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";

const unity = path.dirname(fileURLToPath(import.meta.url)), project = path.dirname(unity), name = "com.emindeniz99.pocketwasm";
const stop = why => { console.error(why); process.exit(1); };
const [out, zip] = process.argv.slice(2);
if (!out || out.startsWith("-")) {
  console.log(fs.readFileSync(fileURLToPath(import.meta.url), "utf8").split("\n").filter(line => line.startsWith("//")).map(line => line.slice(3)).join("\n"));
  process.exit(2);
}

// Path in the package, with "/", and what is in the file. Git on Windows writes \r\n into files of text: the package is the same from everywhere.
const files = new Map(), folders = new Set();
const isBinary = one => /\.(wasm|dll)$/.test(one);
const lines = (file, bytes) => isBinary(file) ? bytes : Buffer.from(bytes.toString("latin1").replace(/\r\n/g, "\n"), "latin1");
const read = file => {
  try { return lines(file, fs.readFileSync(path.join(project, file))); }
  catch { stop(`${file} is not there. The whole repository has to be: git clone, or git checkout -- ${file}`); }
};
const names = folder => {
  try { return fs.readdirSync(path.join(project, folder), { withFileTypes: true }).filter(one => !one.name.startsWith(".")); }
  catch { stop(`the folder ${folder} is not there. The whole repository has to be: git clone`); }
};
const put = (file, to) => files.set(to, read(file));
const sources = (folder, to) => { for (const one of names(folder)) if (one.isFile() && one.name.endsWith(".cs")) put(`${folder}/${one.name}`, `${to}/${one.name}`); };
const all = (folder, to) => { for (const one of names(folder)) one.isDirectory() ? all(`${folder}/${one.name}`, `${to}/${one.name}`) : put(`${folder}/${one.name}`, `${to}/${one.name}`); };

for (const one of ["package.json", "README.md", "first-plugin.md", "first-script.md", "script-games.md", "windows.md", "server.md", "settings.md", "THIRD-PARTY-NOTICES.md"]) put(`unity/${one}`, one);
put("LICENSE", "LICENSE");
sources("src/PocketWasm", "Runtime"); put("unity/PocketWasm.asmdef", "Runtime/PocketWasm.asmdef");
// Nothing of these files is in a game without the symbol WASM_COMPONENTS.
sources("src/PocketWasm.Components", "Runtime/Components");
// The same with WASM_GUESTS. Unity runs the generator for this assembly and each one that refers to it.
sources("src/PocketWasm.Guests", "Runtime/Guests");
const made = Object.fromEntries(read("unity/Analyzers/made.txt").toString().trim().split("\n").map(line => line.split(" ")));
const generator = names("src/PocketWasm.Guests/Generator").filter(one => /\.(cs|csproj)$/.test(one.name)).map(one => one.name).sort();
const sum = crypto.createHash("sha256");
for (const one of generator) sum.update(one + "\n").update(read(`src/PocketWasm.Guests/Generator/${one}`));
if (made.sources !== sum.digest("hex")) stop("the source generator has changed since its DLL was made: unity/Analyzers/build.sh makes it anew");
put("unity/Analyzers/PocketWasm.Guests.Generator.dll", "Runtime/Analyzers/PocketWasm.Guests.Generator.dll");
// Unity gives it to a game for a browser, and that takes of it only what C# calls: nothing without the symbol WASM_BROWSER.
put("unity/Browser/WasmBrowser.jslib", "Runtime/Browser/WasmBrowser.jslib");
all("unity/Components", "Components"); all("unity/Editor", "Editor");
// Each assembly asks il2cpp for the checks of arrays by itself, so Checks.cs is in each.
put("src/PocketWasm/Checks.cs", "Components/Checks.cs"); put("tools/sign.mjs", "Tools~/sign.mjs");
// What takes the types out of a .ts file while Unity imports it. No game has it.
put("tools/typescript/TypeScript.cs", "Editor/TypeScript.cs"); put("tools/typescript/typescript.wasm", "Tools~/typescript.wasm"); put("tools/typescript/LICENSES.txt", "Tools~/typescript-LICENSES.txt");
// Types for apps of different ages, as tools/apps has them.
put("src/PocketWasm.Guests/Generator/ScriptTypes.cs", "Editor/ScriptTypes.cs"); for (const one of ["ScriptAges", "ScriptLook", "Apps"]) put(`tools/apps/${one}.cs`, `Editor/${one}.cs`);
all("unity/Samples", "Samples~"); files.delete("Samples~/build.sh");
// The event of the scripts' own sample, with the C# that goes with it. The names end in .txt so that no package for TypeScript takes them.
for (const one of ["tools/scripts/csharp/Script.cs", "tools/scripts/csharp/JzScript.cs", "src/PocketWasm/Checks.cs"]) put(one, "Samples~/Event/Script/" + path.basename(one));
for (const one of ["offer.ts", "game.d.ts"]) put(`samples/scripts/${one}`, `Samples~/Event/${one}.txt`);
// A game for WebGL has no checks of arrays without it, and here a script chooses the numbers.
for (const one of ["ScriptGames", "Windows", "EventDemo"]) put("src/PocketWasm/Checks.cs", `Samples~/${one}/Checks.cs`);
// How a number gets from one value to another in some time: both samples move things.
put("unity/Samples/ScriptGames/Tween.cs", "Samples~/Windows/Tween.cs");
// The large door is the small one and a file more. A project that imports both samples has two of each class, and the compiler says so.
for (const one of ["OpenDoor.cs", "door.js.txt", "door.lua.txt", "door.rs.txt"]) put(`unity/Samples/OpenDoor/${one}`, `Samples~/OpenDoorLarge/${one}`);
put("plugins/wasi/wasi.c", "Samples~/Wasi/wasi.c.txt");
// The file system of the class Services: a game whose programs have files takes this one along, or loads it from a server.
put("plugins/files/files.wasm", "Files/files.wasm");
// The engines for scripts. A game has one only when a scene or a script of it refers to it.
for (const one of ["quickjs.wasm", "quickjs-fast.wasm", "lua.wasm", "LICENSES.md"]) put(`plugins/guests/engines/${one}`, `Engines/${one}`);

// Unity 6000.6 warns of each DEVELOPMENT_BUILD, 20 yellow lines when the package comes in. Its new names for it are unknown to older versions. The compiler hears of it beside the assembly, for a #pragma does not reach this warning.
for (const one of [...files.keys()].filter(one => one.endsWith(".asmdef"))) files.set(path.posix.join(path.posix.dirname(one), "csc.rsp"), Buffer.from("-nowarn:UAC0009\n"));

// A link from one page of the package to another stays, one into the repository is only its text.
const pages = [...files.keys()].filter(one => /^[^/]*\.md$/.test(one));
for (const page of pages)
  files.set(page, Buffer.from(files.get(page).toString().replace(/\[([^\]]*)\]\((?!https?:|#)([^)#]*)[^)]*\)/g, (link, text, to) => pages.includes(to) ? link : text)));

// The .meta files, as Unity would write them. The GUID of a file is made from the name of the package and the path in it, so it is the same each time and in every copy: Unity finds a script on a component by it.
// Moving or renaming a file that games refer to breaks them.
const guid = (kind, file) => crypto.createHash("sha1").update(`${kind}:${name}:${file}`).digest("hex").slice(0, 32);
const end = "  userData:\n  assetBundleName:\n  assetBundleVariant:\n", outside = "  externalObjects: {}\n";
const plugin = "PluginImporter:\n" + outside + "  serializedVersion: 2\n  iconMap: {}\n  executionOrder: {}\n  defineConstraints: []\n  isPreloaded: 0\n  isOverridable: 0\n  isExplicitlyReferenced: 0\n  validateReferences: 1\n  platformData:\n";
const forNone = "  - first:\n      Any:\n    second:\n      enabled: 0\n      settings: {}\n  - first:\n      Editor: Editor\n    second:\n      enabled: 0\n      settings:\n        DefaultValueInitialized: true\n";
const importers = {
  ".cs": "MonoImporter:\n" + outside + "  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n" + end,
  ".asmdef": "AssemblyDefinitionImporter:\n" + outside + end,
  // For no platform, with the label RoslynAnalyzer: Unity gives it to the compiler only, for PocketWasm and each assembly that refers to it.
  ".dll": "labels:\n- RoslynAnalyzer\n" + plugin + "  - first:\n      : Any\n    second:\n      enabled: 0\n      settings:\n" + ["Editor", "Linux64", "OSXUniversal", "Win", "Win64"].map(one => `        Exclude ${one}: 1\n`).join("") + forNone + end,
  ".wasm": "ScriptedImporter:\n  internalIDToNameTable: []\n" + outside + "  serializedVersion: 2\n" + end + `  script: {fileID: 11500000, guid: ${guid("file", "Editor/WasmImporter.cs")}, type: 3}\n`,
  ".shader": "ShaderImporter:\n" + outside + "  defaultTextures: []\n  nonModifiableTextures: []\n  preprocessorOverride: 0\n" + end,
  ".jslib": plugin + forNone + "  - first:\n      WebGL: WebGL\n    second:\n      enabled: 1\n      settings: {}\n" + end,
  ".txt": "TextScriptImporter:\n" + outside + end,
};
const meta = (file, kind, text) => files.set(file + ".meta", Buffer.from(`fileFormatVersion: 2\nguid: ${guid(kind, file)}\n${text}`));
for (const file of [...files.keys()]) {
  meta(file, "file", importers[path.extname(file)] ?? "DefaultImporter:\n" + outside + end);
  for (let folder = path.posix.dirname(file); folder !== "."; folder = path.posix.dirname(folder)) folders.add(folder);
}
for (const folder of folders)
  if (!folder.endsWith("~")) meta(folder, "dir", "folderAsset: yes\nDefaultImporter:\n" + outside + end); // Unity does not import such a folder, and warns about a .meta file of it

const there = path.join(out, "package.json");
if (fs.existsSync(out) && !(fs.existsSync(there) && fs.readFileSync(there, "utf8").includes(`"${name}"`))) stop(`${out} is there and is not this package`);
// The new one stands whole beside the old one before that goes.
const fresh = path.resolve(out) + ".new~", old = path.resolve(out) + ".old~";
for (const left of [fresh, old]) fs.rmSync(left, { recursive: true, force: true });
for (const [file, bytes] of files) {
  fs.mkdirSync(path.join(fresh, path.dirname(file)), { recursive: true });
  fs.writeFileSync(path.join(fresh, file), bytes);
}
try { if (fs.existsSync(out)) fs.renameSync(out, old); }
catch (e) { fs.rmSync(fresh, { recursive: true, force: true }); stop(`${out} cannot be replaced (${e.code}): close Unity, and any program that has a file of it open`); }
fs.renameSync(fresh, out);
fs.rmSync(old, { recursive: true, force: true });

if (zip) {
  const table = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xEDB88320 ^ n >>> 1 : n >>> 1; return n >>> 0; });
  const crc = bytes => { let c = -1; for (const b of bytes) c = table[(c ^ b) & 255] ^ c >>> 8; return ~c >>> 0; };
  const parts = [], list = [];
  let at = 0;
  // The same files give the same zip: all are of 2026-01-01.
  for (const file of [...files.keys()].sort()) {
    const bytes = files.get(file), small = zlib.deflateRawSync(bytes), title = Buffer.from(`${name}/${file}`);
    const head = Buffer.alloc(26);
    for (const [place, value] of [[0, 20], [4, 8], [8, 46 << 9 | 1 << 5 | 1], [22, title.length]]) head.writeUInt16LE(value, place);
    for (const [place, value] of [[10, crc(bytes)], [14, small.length], [18, bytes.length]]) head.writeUInt32LE(value, place);
    const tail = Buffer.alloc(14);
    tail.writeUInt32LE((0o644 << 16) >>> 0, 6); tail.writeUInt32LE(at, 10);
    parts.push(Buffer.from("PK\x03\x04", "latin1"), head, title, small);
    list.push(Buffer.from("PK\x01\x02\x14\x03", "latin1"), head, tail, title);
    at += 30 + title.length + small.length;
  }
  const directory = Buffer.concat(list), last = Buffer.alloc(18);
  for (const place of [4, 6]) last.writeUInt16LE(files.size, place);
  last.writeUInt32LE(directory.length, 8); last.writeUInt32LE(at, 12);
  const bytes = Buffer.concat([...parts, directory, Buffer.from("PK\x05\x06", "latin1"), last]);
  fs.writeFileSync(zip, bytes);
  console.log(`${zip} ${bytes.length} bytes`);
}
console.log(`${out}: ${[...files.keys()].filter(one => one.endsWith(".cs")).length} source files`);
