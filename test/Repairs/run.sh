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
for one in later wrong one; do wasm-tools parse "$here/$one.wat" -o "$out/modules/$one.wasm"; done
"$core/test/Guests/python.sh" "$out/modules"; cp "$here"/repair.* "$out/modules/"
[ -z "${FILL:-}" ] || { echo "$out/modules"; exit; }
code=0; dotnet "$out/program/repairs.dll" "$out/modules" || code=1
tiny="$(python3 "$core/unity/parts.py" tiny)"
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
# The plugin in Rust of the page, for this game: repairs.wit has only the line of what it repairs, as the page says. And the Prepare that belongs to it.
mkdir "$out/lines"; dotnet "$out/fixes/fixes.dll" files "$out/lines"; mkdir -p "$out/plugin/src" "$out/plugin/wit"; cp "$here"/rust/Cargo.* "$out/plugin/"; cp "$out"/lines/{old,repairs}.wit "$out/plugin/wit/"
{ awk '/wit_bindgen::generate/ { on = 1 } on; /^}\);/ { exit }' "$here/rust/src/lib.rs"; echo 'use exports::guest::repairs::repairs::Guest; use guest::old::old; struct Plugin;'; sed -n '/^```rust$/,/^```$/{/^```/!p}' "$core/docs/repairs.md"; echo 'export!(Plugin);'; } > "$out/plugin/src/lib.rs"
RUSTFLAGS="-C link-arg=--export=__stack_pointer" CARGO_TARGET_DIR="$cache/repairs-rust-page" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$out/plugin/Cargo.toml" >&2
cp -r "$out/kit/live3" "$out/live5"; live() { node "$core/samples/live-game/publish.mjs" "$out/live5" "$@" > /dev/null; }; live fixes --on; live fixes 9 "$cache/repairs-rust-page/wasm32-unknown-unknown/release/repair.wasm" --percent 100; mv "$out/live5" "$out/kit/live5"
mkdir "$out/page2"; cp "$page/Shop.cs" "$out/page2/"
python3 - "$page/Fixes.cs" "$core/docs/repairs.md" > "$out/page2/Fixes.cs" <<'P'
import re, sys
fixes, page = (open(f, encoding="utf-8").read() for f in sys.argv[1:])
new = re.search(r"```csharp\n(void Prepare.*?\n\}\n)```", page, re.S)[1]
print(re.sub(r"\tvoid Prepare\(.*?\n\t\}\n", lambda m: new, fixes, flags=re.S))
P
dotnet build "$here/live" "-p:Page=$out/page2" "-p:More=PLUGIN" -c Release -v q -nologo -clp:NoSummary -o "$out/fixes2" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
mkdir -p "$out/phone2/persistent"; (cd "$out/phone2" && dotnet "$out/fixes2/fixes.dll" "$out/kit") || code=1
mkdir -p "$out/phone/persistent"; (cd "$out/phone" && dotnet "$out/fixes/fixes.dll" "$out/kit") || code=1
# What the compiler says of marks that cannot be.
dotnet build "$here/wrong" -c Release -v q -nologo -clp:NoSummary -o "$out/wrong" | sed -nE 's/.*(error|warning) (GUEST[0-9]+: .*) \[.*/\2/p' | LC_ALL=C sort -u > "$out/wrong.txt" || true
diff "$here/wrong/expected.txt" "$out/wrong.txt" || { echo "WRONG the generator says something else of $here/wrong/Wrong.cs"; code=1; }
exit $code
