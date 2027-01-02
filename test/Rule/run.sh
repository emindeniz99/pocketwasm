#!/usr/bin/env bash
# run.sh: the rule on the front page of the website, site/src/rule, in each language that the page shows, and in the others of docs/languages.md. All of them run in the sample Event demo on the stand-in for Unity, with the parts of the smallest app. Each window has to show the same words, and a press on its button to cost and to give the same, for other numbers in the form and other players too.
# TypeScript is also checked with its compiler, and the types that the game writes. site/src/rule/sizes.json has how large the plugins are, for the page: the test fails when one is 5 % larger or smaller now, and UPDATE=1 writes it.
# Python needs the engine that WITH_PYTHON=1 builds once, and C# 370 MB of packages of .NET the first time: WITH_CSHARP=1 allows them. What is not there is LEFT OUT, in the last line too.
# Needs the SDK of .NET 10, node, and cargo with the target wasm32-unknown-unknown. Go and Kotlin are played where there is go and java.
set -euo pipefail
[ $# = 0 ] || { sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; texts="$core/site/src/rule"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/rule.XXXX")"; trap 'rm -rf "$out"' EXIT; out_of=()
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$(python3 "$core/unity/parts.py" tiny)\"" -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
mkdir -p "$out/wit/deps" "$out/types"; dotnet "$out/bin/rule.dll" files "$out/types"; cp "$here/plugin.wit" "$out/wit/"; cp "$out/types"/{garden,windows,event}.wit "$out/wit/deps/"

# The form on the page writes two numbers into the text. A file for each pair that Rule.cs asks for.
each() { for pair in 1000-60 1000-110 100-60 100-30; do "$@" "${pair%-*}" "${pair#*-}"; done; }
filled() { local to="$out/event.$2-$3.$1"; sed "s/1000/$2/; s/\b60\b/$3/" "$texts/event.$1" > "$to"; }
for one in ts lua py; do each filled "$one"; done
node --input-type=module - "$core/tools/typescript" "$out"/event.*.ts << 'JS'
import fs from 'node:fs'
const [, , folder, ...files] = process.argv, { stripper } = await import(folder + '/typescript.mjs'), strip = stripper(fs.readFileSync(folder + '/typescript.wasm'))
for (const f of files) { const from = fs.readFileSync(f, 'utf8'), to = strip(from, 'event.ts'); if (Buffer.byteLength(from) !== Buffer.byteLength(to)) throw new Error('the page says how many bytes a server sends, and without its types the script has others'); fs.writeFileSync(f.replace(/ts$/, 'js'), to) }
JS
tsc="$core/tools/scripts/node_modules/typescript/bin/tsc"; [ -f "$tsc" ] || tsc="$core/tools/scripts/node_modules/typescript/lib/tsc.js"
if [ -f "$tsc" ]; then node "$tsc" --noEmit --strict --target es2022 --lib es2022 "$out/types/garden.d.ts" "$out/types/windows.d.ts" "$texts/event.ts"; else out_of+=("the types: pnpm --dir tools/scripts install"); fi

play=(TypeScript "$core/plugins/guests/engines/quickjs.wasm" "$out/event.UNDER.js" Lua "$core/plugins/guests/engines/lua.wasm" "$out/event.UNDER.lua")
"$core/test/Guests/python.sh" "$out" 2> /dev/null; if [ -f "$out/python.wasm" ]; then play+=(Python "$out/python.wasm" "$out/event.UNDER.py"); else out_of+=("Python: WITH_PYTHON=1"); fi

rust() {
  rm -rf "$out/rust"; cp -r "$here/rust" "$out/rust"; cp -r "$out/wit" "$out/rust/wit"; sed "s/1000/$1/; s/\b60\b/$2/" "$texts/event.rs" > "$out/rust/event.rs"
  CARGO_TARGET_DIR="$cache/guests-rust" cargo build --quiet --release --locked --target wasm32-unknown-unknown --manifest-path "$out/rust/Cargo.toml"; cp "$cache/guests-rust/wasm32-unknown-unknown/release/event.wasm" "$out/rust.$1-$2.wasm"
}
each rust; play+=(Rust - "$out/rust.UNDER.wasm")

csharp() {
  sed "s/1000/$1/; s/\b60\b/$2/" "$texts/event.cs" > "$out/csharp/Event.cs"
  WASI_SDK_PATH="$tools/tools/wasi-sdk-29/wasi-sdk-29.0-x86_64-linux" dotnet publish "$out/csharp" -c Release -v q -nologo -clp:NoSummary -o "$out/csharp/out" > "$out/csharp.txt" || { grep -m 10 error "$out/csharp.txt" | sort -u >&2; return 1; }
  "$WASM_TOOLS" strip --all "$out/csharp/out/plugin.wasm" -o "$out/component.wasm"; node "$core/plugins/components/join/join.mjs" --known "$core/plugins/components/made/join.wasm" "$out/component.wasm" "$core/plugins/components/made/wasi2.wasm" "$out/cs.$1-$2.wasm"
}
. "$core/plugins/guests/tools.sh"
# C, C++, Go and Kotlin with the functions that are written out of the class of the game. The smallest app runs them behind the two tools that docs/compiled-plugins.md names.
"$core/plugins/languages/alone/build.sh" "$out/alone" > /dev/null; "$core/tools/lower/build.sh" "$out/lower" > /dev/null
small() { node "$out/alone/alone.mjs" "$1" "$out/alone.wasm" > /dev/null; node "$out/lower/lower.mjs" "$out/alone.wasm" "$2" > /dev/null; }
for one in c cpp go; do "$WIT_BINDGEN" "$one" "$out/wit" -w plugin --out-dir "$out/$one" > "$out/$one.txt" 2>&1 || { cat "$out/$one.txt"; exit 1; }; done
c() { sed "s/1000/$1/; s/\b60\b/$2/" "$texts/event.c" > "$out/c/event.c"; cp "$here/around.h" "$out/c/"; "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -I "$out/c" "$out/c"/{event,plugin}.c "$out/c/plugin_component_type.o" -o "$out/one.wasm"; small "$out/one.wasm" "$out/c.$1-$2.wasm"; }
cpp() { sed "s/1000/$1/; s/\b60\b/$2/" "$texts/event.cpp" > "$out/cpp/event.cpp"; "$WASI/bin/clang++" --target=wasm32-wasip1 -mexec-model=reactor -std=c++23 -Os -s -fno-exceptions -I "$out/cpp" "$out/cpp"/{event,plugin}.cpp "$out/cpp/plugin_component_type.o" -o "$out/one.wasm"; small "$out/one.wasm" "$out/cpp.$1-$2.wasm"; }
each c; each cpp; play+=(C - "$out/c.UNDER.wasm" C++ - "$out/cpp.UNDER.wasm")
go_() {
  mkdir -p "$out/go/export_guest_event_event"; sed "s/1000/$1/; s/\b60\b/$2/" "$texts/event.go" > "$out/go/export_guest_event_event/event.go"
  GOFLAGS=-mod=mod GOOS=wasip1 GOARCH=wasm go -C "$out/go" build -buildmode=c-shared "-ldflags=-s -checklinkname=0" -o "$out/one.wasm" . 2> "$out/go.txt" || { cat "$out/go.txt"; return 1; }; small "$out/one.wasm" "$out/go.$1-$2.wasm"
}
if command -v go > /dev/null; then each go_; play+=(Go - "$out/go.UNDER.wasm"); else out_of+=("Go: no go"); fi
kotlin() { mkdir -p "$out/kotlin"; sed "s/1000/$1/; s/\b60\b/$2/" "$texts/event.kt" > "$out/kotlin/event.kt"; "$core/plugins/guests/kotlin.sh" "$out/one.wasm" "$out/types"/{garden,windows,event,guest}.kt "$out/kotlin/event.kt"; small "$out/one.wasm" "$out/kt.$1-$2.wasm"; }
if command -v java > /dev/null; then each kotlin; play+=(Kotlin - "$out/kt.UNDER.wasm"); else out_of+=("Kotlin: no java"); fi
packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
if [ -n "${WITH_CSHARP:-}" ] || [ -d "$packages/runtime.wasi-wasm.microsoft.dotnet.ilcompiler.llvm/10.0.0-rc.1.26357.1" ]; then
  # The LLVM of .NET wants this older one.
  bring wasi-sdk-29 https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-29/wasi-sdk-29.0-x86_64-linux.tar.gz 87d1d1a2879d139cdc624b968efad3d4a97b8078cdff95e63ac88ecafd1a0171
  cp -r "$here/csharp" "$out/"; cp "$here/../Languages/programs/nuget.xml" "$out/csharp/nuget.config"; "$WIT_BINDGEN" csharp "$out/wit" -w plugin -r native-aot --out-dir "$out/csharp" > "$out/csharp.txt" 2>&1 || { cat "$out/csharp.txt"; exit 1; }
  each csharp; play+=("C#" - "$out/cs.UNDER.wasm")
else out_of+=("C#: WITH_CSHARP=1"); fi

dotnet "$out/bin/rule.dll" "${play[@]}"
node --input-type=module - "$texts/sizes.json" "$out" "${UPDATE:-}" << 'JS'
import fs from 'node:fs'
import { gzipSync } from 'node:zlib'
const [, , list, out, update] = process.argv, said = fs.existsSync(list) ? JSON.parse(fs.readFileSync(list)) : {}, now = { ...said }
for (const [kind, name] of [['rs', 'rust'], ['cs', 'cs'], ['c', 'c'], ['cpp', 'cpp'], ['go', 'go'], ['kt', 'kt']]) if (fs.existsSync(`${out}/${name}.1000-60.wasm`)) { const all = fs.readFileSync(`${out}/${name}.1000-60.wasm`); now[kind] = { bytes: all.length, zipped: gzipSync(all, { level: 9 }).length } }
if (update) fs.writeFileSync(list, JSON.stringify(now, null, 1) + '\n')
else for (const [kind, sizes] of Object.entries(now)) for (const [what, n] of Object.entries(sizes)) if (!(Math.abs(n / said[kind]?.[what] - 1) <= .05)) { console.error(`WRONG the plugin in ${kind} has ${n} ${what}, and the page says ${said[kind]?.[what]}: UPDATE=1 test/Rule/run.sh`); process.exitCode = 1 }
JS
(IFS=";"; echo "the rule is the same in $((${#play[@]} / 3)) languages${out_of[*]:+. LEFT OUT: ${out_of[*]}}")
