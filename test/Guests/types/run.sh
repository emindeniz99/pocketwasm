#!/usr/bin/env bash
# run.sh: what the compiler of TypeScript, the language server of Lua and pyright for Python say of the files that the generator writes: nothing of good scripts, and an error for each wrong line. The scripts of samples/one-game are checked too. Needs node.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; sample="$here/../../../samples/one-game"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"
. "$here/../../../plugins/guests/tools.sh"
bring typescript https://registry.npmjs.org/typescript/-/typescript-6.0.3.tgz 33cd0ee1beaa8c9e9d15a9da836c62ddea4c34a42d7c2d349dbc80d94165d22a
bring luals https://github.com/LuaLS/lua-language-server/releases/download/3.19.4/lua-language-server-3.19.4-linux-x64.tar.gz a43117ea088ff99c5b312e57c2d491d5fe4d31c9014550778d95aee1e356a558
bring pyright https://registry.npmjs.org/pyright/-/pyright-1.1.414.tgz bf5f473f6167c0d14175492c3263d783b4489a6956e1c06c18e15228e3a3fa42
out="$(mktemp -d "$cache/types.XXXX")"; mkdir "$out/kinds" "$out/game"; cp "$here"/use.* "$here"/../expected/*.d.* "$here"/../expected/*.pyi "$out/kinds/"; cp "$sample"/shop.js "$sample"/shop.lua "$sample"/shop.py "$sample"/*.d.* "$sample"/*.pyi "$out/game/"
for one in kinds game; do
  echo '{"compilerOptions":{"strict":true,"useUnknownInCatchVariables":false,"checkJs":true,"noEmit":true,"target":"es2022","module":"es2022","lib":["es2022"],"types":[],"moduleDetection":"force"},"include":["*.ts","*.js"]}' > "$out/$one/tsconfig.json"
  node "$tools/tools/typescript/package/lib/tsc.js" -p "$out/$one" || { echo "WRONG the types for JavaScript, $one"; exit 1; }
  "$tools/tools/luals/bin/lua-language-server" --check="$out/$one" --checklevel=Hint --check_format=json --logpath="$out/$one.log" > "$out/$one.txt" || true
  node "$tools/tools/pyright/package/index.js" -p "$out/$one" --outputjson > "$out/$one.py.json" || true
  node -e '
    const [, folder, log, python] = process.argv, fs = require("fs"), read = (f) => fs.readFileSync(f, "utf8");
    // Without the end of its work, nothing is known.
    if (!/Diagnosis complete/.test(read(folder + ".txt"))) throw new Error("the language server did not finish");
    const said = fs.existsSync(log) ? JSON.parse(read(log)) : {}, lines = new Set();
    for (const file in said) for (const one of said[file]) lines.add(file.split("/").pop() + ":" + (one.range.start.line + 1) + " " + one.message.split("\n")[0]);
    const typed = JSON.parse(read(python));
    if (!typed.summary.filesAnalyzed) throw new Error("pyright looked at nothing");
    for (const one of typed.generalDiagnostics) lines.add(one.file.split("/").pop() + ":" + (one.range.start.line + 1) + " " + one.message.split("\n")[0]);
    let wrong = 0;
    for (const line of lines) if (/^[^:]*\.pyi:/.test(line)) { wrong++; console.log("WRONG " + line); }
    for (const file of fs.readdirSync(folder).filter((f) => /\.(lua|py)$/.test(f))) read(folder + "/" + file).split("\n").forEach((line, i) => {
      const found = [...lines].filter((l) => l.startsWith(file + ":" + (i + 1) + " "));
      if (found.length > 0 !== /(--|#) wrong$/.test(line)) { wrong++; console.log("WRONG " + file + ":" + (i + 1) + " " + (found[0] ?? "nothing is said of: " + line)); }
    });
    process.exit(wrong ? 1 : 0);' "$out/$one" "$out/$one.log/check.json" "$out/$one.py.json"
done
echo "TypeScript, Lua and Python: every wrong line is found, and no other one"
