#!/usr/bin/env bash
# run.sh: methods with [CanRepair], samples/repairs/Repairs.cs, repaired by scripts in JavaScript, Lua and Python and by a plugin in Rust, with each kind of value and each way to fail; with all parts and with Tiny. FILL=1: only fills the folder that the program reads, and prints it. Needs what test/Guests needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/repairs.XXXX")"; mkdir "$out/modules" "$out/files"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
build() { # TICKS TO [PROJECT]
  dotnet build "${3:-$here}" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${1//;/%3B}\"" --artifacts-path "$out/work$(cksum <<< "$1" | cut -d' ' -f1)" -o "$2" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; return 1; }; }
build "" "$out/program"; dotnet "$out/program/repairs.dll" files "$out/files"
for one in old repairs; do wasm-tools component wit "$out/files/$one.wit" > /dev/null; done
cp -r "$here/rust" "$out/rust"; mkdir "$out/rust/wit"; cp "$out"/files/{old,repairs}.wit "$out/rust/wit/"
RUSTFLAGS="-C link-arg=--export=__stack_pointer" CARGO_TARGET_DIR="$cache/repairs-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$out/rust/Cargo.toml" >&2
cp "$cache/repairs-rust/wasm32-unknown-unknown/release/repair.wasm" "$core"/plugins/guests/engines/{quickjs,lua}.wasm "$out/modules/"
for one in later wrong; do wasm-tools parse "$here/$one.wat" -o "$out/modules/$one.wasm"; done
"$core/test/Guests/python.sh" "$out/modules"; cp "$here"/repair.* "$out/modules/"
[ -z "${FILL:-}" ] || { echo "$out/modules"; exit; }
code=0; dotnet "$out/program/repairs.dll" "$out/modules" || code=1
# Lua needs exceptions and QuickJS needs WASI, which Tiny leaves out. With them it is the smallest app that has scripts.
tiny="$(python3 "$core/unity/parts.py" tiny | tr ';' '\n' | grep -v -e EXCEPTIONS -e WASM_NO_WASI | paste -sd';')"
build "$tiny" "$out/tiny"; echo "with Tiny:"; dotnet "$out/tiny/repairs.dll" "$out/modules" || code=1
for half in WASM_NO_GUEST_SCRIPTS WASM_NO_GUEST_PLUGINS; do build "$half" "$out/$half"; echo "with $half:"; dotnet "$out/$half/repairs.dll" "$out/modules" || code=1; done
# The lines of the page, with the kit that brings a repair to players.
page="$out/page"; mkdir "$page"; for one in Shop Fixes; do awk -v head="\`\`\`csharp $one.cs" '$0 == head { on = 1; next } /^```/ { on = 0 } on' "$core/docs/repairs.md" > "$page/$one.cs"; done
live() { node "$core/samples/live-game/publish.mjs" "$out/live" "$@" > /dev/null; }; keep() { cp -r "$out/live" "$out/kit/live$1"; }; pack() { node "$core/samples/repairs/pack.mjs" "$out/$1" "$out/$1.wasm"; }
mkdir -p "$out/kit"; cp "$out/modules/quickjs.wasm" "$out/kit/"
sed -n '/^```js$/,/^```$/{/^```/!p}' "$core/docs/repairs.md" > "$out/one.js"; [ -s "$out/one.js" ]; pack one.js; live fixes 1 "$out/one.js.wasm" --percent 100; keep 1
echo 'repair("Shop.Price", (item, level) => item.worht.x)' > "$out/two.js"; pack two.js; live fixes 2 "$out/two.js.wasm" --percent 100; keep 2; live fixes --off; keep 3; live fixes --on; live fixes --back
wasm-tools parse -o "$out/else.wasm" - <<< '(module (memory (export "memory") 1))'; live fixes 3 "$out/else.wasm" --percent 100; keep 4
dotnet build "$here/live" "-p:Page=$page" -c Release -v q -nologo -clp:NoSummary -o "$out/fixes" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
mkdir -p "$out/phone/persistent"; (cd "$out/phone" && dotnet "$out/fixes/fixes.dll" "$out/kit") || code=1
# What the compiler says of marks that cannot be.
dotnet build "$here/wrong" -c Release -v q -nologo -clp:NoSummary -o "$out/wrong" | sed -nE 's/.*(error|warning) (GUEST[0-9]+: .*) \[.*/\2/p' | LC_ALL=C sort -u > "$out/wrong.txt" || true
diff "$here/wrong/expected.txt" "$out/wrong.txt" || { echo "WRONG the generator says something else of $here/wrong/Wrong.cs"; code=1; }
exit $code
