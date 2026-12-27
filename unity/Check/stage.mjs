// What stage.mjs promises: the same package from a checkout of Windows, whose files of text have \r\n, and nothing deleted when something is missing.
//   node unity/Check/stage.mjs PACKAGE FOLDER       PACKAGE: what stage.mjs wrote here. FOLDER: for copies, not there yet
import { execFileSync, spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const project = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../.."), [wanted, folder] = process.argv.slice(2), windows = path.join(folder, "windows"), out = path.join(folder, "out");
const all = root => new Map(fs.readdirSync(root, { recursive: true, withFileTypes: true }).filter(one => one.isFile()).map(one => { const file = path.join(one.parentPath, one.name); return [path.relative(root, file), fs.readFileSync(file).toString("base64")]; }));
const same = (a, b) => a.size === b.size && [...a].every(([file, bytes]) => b.get(file) === bytes);
const stage = () => spawnSync(process.execPath, [path.join(windows, "unity/stage.mjs"), out], { encoding: "utf8" });
let bad = 0;
const check = (what, is) => { if (!is) { console.log("FAILED stage.mjs: " + what); bad = 1; } };

for (const file of execFileSync("git", ["ls-files", "--cached", "--others", "--exclude-standard", "LICENSE", "src", "unity", "plugins/wasi", "samples", "tools"], { cwd: project, encoding: "utf8" }).trim().split("\n")) {
  if (!fs.existsSync(path.join(project, file))) continue;
  const bytes = fs.readFileSync(path.join(project, file));
  fs.mkdirSync(path.dirname(path.join(windows, file)), { recursive: true });
  fs.writeFileSync(path.join(windows, file), bytes.includes(0) ? bytes : Buffer.from(bytes.toString("latin1").replace(/\r?\n/g, "\r\n"), "latin1"));
}
stage();
check("the package from a checkout of Windows is the same", same(all(wanted), all(out)));
fs.writeFileSync(path.join(out, "old.txt"), "");
const source = path.join(windows, "plugins/wasi/wasi.c"), kept = fs.readFileSync(source);
fs.rmSync(source);
const refused = stage();
check("a missing file is named", refused.status === 1 && refused.stderr.startsWith("plugins/wasi/wasi.c is not there"));
check("nothing is deleted then", fs.existsSync(path.join(out, "old.txt")));
fs.writeFileSync(source, kept);
stage();
check("an older package goes as a whole", same(all(wanted), all(out)) && fs.readdirSync(folder).length === 2);
for (const file of all(out).keys()) if (file.endsWith(".meta")) fs.rmSync(path.join(out, file));
spawnSync(process.execPath, [path.join(windows, "unity/stage.mjs"), "--meta", out]);
check("--meta gives a package its .meta files again", same(all(wanted), all(out)));
fs.appendFileSync(path.join(windows, "src/WasmCore.Guests/Generator/Files.cs"), "// changed");
check("a DLL of other sources is refused", stage().stderr.includes("unity/Analyzers/build.sh"));
process.exit(bad);
