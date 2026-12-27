#!/usr/bin/env bash
# run.sh: what the compiler of TypeScript and the language server of Lua say of the files that the generator writes: nothing of good scripts, and an error for each wrong line. The scripts of samples/one-game are checked too. Needs node.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; sample="$here/../../../samples/one-game"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"
. "$here/../../../plugins/guests/tools.sh"
bring typescript https://registry.npmjs.org/typescript/-/typescript-6.0.3.tgz 33cd0ee1beaa8c9e9d15a9da836c62ddea4c34a42d7c2d349dbc80d94165d22a
bring luals https://github.com/LuaLS/lua-language-server/releases/download/3.19.4/lua-language-server-3.19.4-linux-x64.tar.gz a43117ea088ff99c5b312e57c2d491d5fe4d31c9014550778d95aee1e356a558
out="$(mktemp -d "$cache/types.XXXX")"; mkdir "$out/kinds" "$out/game"; cp "$here"/use.* "$here"/../expected/*.d.* "$out/kinds/"; cp "$sample"/shop.js "$sample"/shop.lua "$sample"/*.d.* "$out/game/"
for one in kinds game; do
  echo '{"compilerOptions":{"strict":true,"useUnknownInCatchVariables":false,"checkJs":true,"noEmit":true,"target":"es2022","module":"es2022","lib":["es2022"],"types":[],"moduleDetection":"force"},"include":["*.ts","*.js"]}' > "$out/$one/tsconfig.json"
  node "$tools/tools/typescript/package/lib/tsc.js" -p "$out/$one" || { echo "WRONG the types for JavaScript, $one"; exit 1; }
  "$tools/tools/luals/bin/lua-language-server" --check="$out/$one" --checklevel=Hint --check_format=json --logpath="$out/$one.log" > "$out/$one.txt" || true
  node -e '
    const [, folder, log] = process.argv, fs = require("fs"), read = (f) => fs.readFileSync(f, "utf8");
    // Without the end of its work, nothing is known.
    if (!/Diagnosis complete/.test(read(folder + ".txt"))) throw new Error("the language server did not finish");
    const said = fs.existsSync(log) ? JSON.parse(read(log)) : {}, lines = new Set();
    for (const file in said) for (const one of said[file]) lines.add(file.split("/").pop() + ":" + (one.range.start.line + 1) + " " + one.message.split("\n")[0]);
    let wrong = 0;
    for (const file of fs.readdirSync(folder).filter((f) => f.endsWith(".lua"))) read(folder + "/" + file).split("\n").forEach((line, i) => {
      const found = [...lines].filter((l) => l.startsWith(file + ":" + (i + 1) + " "));
      if (found.length > 0 !== line.endsWith("-- wrong")) { wrong++; console.log("WRONG " + file + ":" + (i + 1) + " " + (found[0] ?? "nothing is said of: " + line)); }
    });
    process.exit(wrong ? 1 : 0);' "$out/$one" "$out/$one.log/check.json"
done
echo "TypeScript and Lua: every wrong line is found, and no other one"
