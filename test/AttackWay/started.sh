#!/usr/bin/env bash
# started.sh CORE OUT KNOWN: what lies in the file that tools/started makes of a library with a secret in it, a line for each test as Tests.cs prints them.
set -euo pipefail
core="$1" out="$2" known="$3"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"
# Again when the tool is newer: an engine of today may ask for a function that the old one does not give.
[ -f "$cache/started/scripts.mjs" ] && [ -z "$(find "$core/tools/started" -maxdepth 2 -newer "$cache/started/scripts.mjs" -type f)" ] || "$core/tools/started/build.sh" "$cache/started" >&2
mkdir -p "$out/home-of-somebody/secret-project"; cat > "$out/home-of-somebody/secret-project/library.js" <<'J'
// the password of the test server is comment-7431
const unused = "string-7432"
{ const config = { key: "deleted-7433" }; globalThis.length = config.key.length }
globalThis.hello = function hello() { /* inside-7434 */ return "hello" }
J
# What ScriptHost.Beginning gives for a game without a class.
printf '\0\0\0\0' > "$out/game.start"
(cd "$out" && SECRET_7435=environment-7435 node "$cache/started/start.mjs" "$core/plugins/guests/engines/quickjs.wasm" -o "$out/started.wasm" --with "$cache/started/scripts.mjs" -- "$out/game.start" "$out/home-of-somebody/secret-project/library.js" > "$out/started.txt" 2>&1) || { cat "$out/started.txt"; exit 1; }
node - "$out/started.wasm" "$known" <<'J'
const fs = require('fs'), file = fs.readFileSync(process.argv[2]).toString('latin1'), known = new Map(fs.readFileSync(process.argv[3], 'utf8').split('\n').filter(l => l.startsWith('started ')).map(l => [l.split(' | ')[0].slice(8), l]))
let wrong = 0, expected = 0, count = 0
// The page says that the file has all of the memory. This is what that means.
for (const [name, text] of [['a comment of the library', 'comment-7431'], ['a text that nobody uses', 'string-7432'], ['a text that the library forgot', 'deleted-7433'], ['a comment inside of a function', 'inside-7434']]) if (file.includes(text)) console.log(`  in the file for the players, as the page says of all memory: ${name}`)
for (const [name, text] of [['the environment of the computer', 'environment-7435'], ['the folders of the computer', 'home-of-somebody'], ['the name of the user', require('os').homedir() + '/']]) {
  const there = file.includes(text), k = known.delete(name); count++
  if (there && k) { expected++; console.log(`known ${name}: ${text} stands in the file for the players`) } else if (there) { wrong++; console.log(`WRONG ${name}: ${text} stands in the file for the players`) } else if (k) { wrong++; console.log(`REPAIRED ${name}: take it out of known.txt`) }
}
for (const name of known.keys()) { wrong++; console.log(`NOT TRIED ${name}`) }
console.log(`${count} tests, ${wrong} wrong, ${expected} known faults`)
process.exit(wrong ? 1 : 0)
J
