#!/usr/bin/env bash
# run.sh: one class of C# for every guest: plugins in Rust and C with what wit-bindgen makes of the generated .wit, one in Kotlin with the generated .kt, plain and through tools/lower, a guest that lies, and scripts in JavaScript, Lua and Python (python.sh). UPDATE=1 writes the folder expected anew.
# OUT: the folder for it, a new one without it. FILL=1: only fills the folder that the program reads, and prints it. Needs cargo with the target wasm32-unknown-unknown; brings wasi-sdk, wasm-tools and wit-bindgen, each by its hash.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="${OUT:-$(mktemp -d "$cache/guests.XXXX")}"
. "$here/../../plugins/guests/tools.sh"
build() { dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; return 1; }; }
if [ -z "${FILL:-}" ]; then
  build
  # What the generator writes for who makes guests, against what stands in the repository.
  mkdir "$out/files"; dotnet "$out/program/guests.dll" files "$out/files"
  [ -z "${UPDATE:-}" ] || cp "$out"/files/* "$here/expected/"
  # Another part of the game wrote its own before, and this one is written twice.
  mkdir "$out/again"; echo "from other import *" > "$out/again/__builtins__.pyi"; for _ in 1 2; do dotnet "$out/program/guests.dll" files "$out/again"; done
  [ "$(grep -c '^from' "$out/again/__builtins__.pyi")" = 3 ] || { echo "WRONG the names that all files of Python know"; cat "$out/again/__builtins__.pyi"; exit 1; }
  # A file that somebody wrote stays, and nothing is written beside it.
  mkdir "$out/mine"; echo "declare const scene: any" > "$out/mine/scene.d.ts"
  ! dotnet "$out/program/guests.dll" files "$out/mine" > "$out/mine.txt" 2>&1 && grep -q 'scene.d.ts is a file of yours.*Give it another name' "$out/mine.txt" && [ "$(cat "$out/mine"/*)" = "declare const scene: any" ] || { echo "WRONG a file that somebody wrote"; ls "$out/mine"; grep -m 3 . "$out/mine.txt"; exit 1; }
  diff -r "$here/expected" "$out/files" || { echo "WRONG the files for guests are others than in $here/expected"; exit 1; }
  # Comments that look like C# stay texts, also in a game for players, where GUEST_FILES is not there.
  for one in "" GUEST_FILES; do dotnet build "$here/texts" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=$one" -o "$out/texts/bin$one" > "$out/build.txt" || { echo "WRONG a comment gets out of its text ${one:-in a game for players}"; grep -m 10 error "$out/build.txt" | sort -u; exit 1; }; done
  mkdir "$out/texts/files"; dotnet "$out/texts/binGUEST_FILES/texts.dll" "$out/texts/files"
  for one in d.ts d.lua pyi wit kt scripts.txt; do grep -q '#error it got out' "$out/texts/files/game.$one" && [ "$(grep -c '#endif' "$out/texts/files/game.$one")" -ge 2 ] || { echo "WRONG the comments in game.$one"; cat "$out/texts/files/game.$one"; exit 1; }; done
  python3 -c 'import ast, sys; made = ast.parse(open(sys.argv[1]).read()); said = [ast.get_docstring(one) or "" for a in made.body if isinstance(a, ast.ClassDef) for one in a.body if isinstance(one, ast.FunctionDef)]; sys.exit(0 if any("\"\"\"\"\"\nthis is no Python\n" in one and one.endswith("\"\"\"a\\") for one in said) else "WRONG the comment in game.pyi: %s" % said)' "$out/texts/files/game.pyi"
  # What it says of types and members that no guest can have.
  dotnet build "$here/wrong" -c Release -v q -nologo -clp:NoSummary -o "$out/wrong" | sed -nE 's/.*(error|warning) (GUEST[0-9]+: .*) \[.*/\2/p' | LC_ALL=C sort -u > "$out/wrong.txt" || true
  [ -z "${UPDATE:-}" ] || cp "$out/wrong.txt" "$here/wrong/expected.txt"
  diff "$here/wrong/expected.txt" "$out/wrong.txt" || { echo "WRONG the generator says something else of $here/wrong/Wrong.cs"; exit 1; }
fi
wit="$here/expected/kinds.wit"; for one in "$wit" "$here/expected/echo.wit"; do "$WASM_TOOLS" component wit "$one" > /dev/null; done
if [ -z "${FILL:-}" ]; then
  # A later game may have more functions, and no other records.
  sed 's/^    say: func.*/&\n    more: func();/' "$wit" > "$out/function.wit"; sed 's/^    record price-value {/&\n        silver: f64,/' "$wit" > "$out/field.wit"
  grown="$here/../../plugins/guests/grown.sh"; "$grown" "$wit" "$out/function.wit" || { echo "WRONG a function more is an error for grown.sh"; exit 1; }
  ! "$grown" "$wit" "$out/field.wit" 2> "$out/grown.txt" && grep -q "price-value" "$out/grown.txt" || { echo "WRONG grown.sh allows a field more in a record"; exit 1; }
fi
CARGO_TARGET_DIR="$cache/guests-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$here/rust/Cargo.toml" >&2
cp "$cache/guests-rust/wasm32-unknown-unknown/release/guest.wasm" "$out/rust.wasm"
# The same file is a component too, for hosts that take only those.
"$WASM_TOOLS" component new "$out/rust.wasm" -o "$out/component.wasm" 2> "$out/component.txt" || { cat "$out/component.txt"; exit 1; }
"$WIT_BINDGEN" c "$wit" -w guest --out-dir "$out/c" > "$out/c.txt" 2>&1 || { cat "$out/c.txt"; exit 1; }
"$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -Wl,--export=__stack_pointer -I "$out/c" "$here/c/plugin.c" "$out/c/guest.c" "$out/c/guest_component_type.o" -o "$out/c.wasm"
if "$here/../../plugins/guests/kotlin.sh" "$out/kotlin.wasm" "$here/expected"/{guest,kinds,echo}.kt "$here"/kotlin/*.kt; then "$here/../../tools/lower/build.sh" "$out/lower" >&2; node "$out/lower/lower.mjs" "$out/kotlin.wasm" "$out/kotlin-lowered.wasm" > "$out/lower.txt" || { cat "$out/lower.txt"; exit 1; }; else [ $? = 3 ]; fi
for one in lies liar mute newer changes offers partner words gone; do "$WASM_TOOLS" parse "$here/$one.wat" -o "$out/$one.wasm"; done
sed 's/"guest" "zone"/"guest-2" "zone"/' "$here/newer.wat" | "$WASM_TOOLS" parse - -o "$out/newer-2.wasm"
# A plugin in Kotlin for a new project of Unity: docs/compiled-plugins.md.
if [ -f "$out/kotlin.wasm" ]; then
  "$here/../../plugins/languages/alone/build.sh" "$out/alone" >&2; mkdir "$out/new"; cp "$out/partner.wasm" "$out/new/"
  { node "$out/alone/alone.mjs" "$out/kotlin.wasm" "$out/new/alone.wasm" && node "$out/lower/lower.mjs" "$out/new/alone.wasm" "$out/new/kotlin-lowered.wasm"; } > "$out/lower.txt" || { cat "$out/lower.txt"; exit 1; }
fi
"$here/shapes.sh" "$out/shapes" "$WASM_TOOLS"
for one in quickjs quickjs-fast lua; do "$here/../../plugins/guests/build.sh" $one "$out/$one.wasm" >&2; done
# The committed ones are what build.sh makes of the sources of today.
for one in quickjs quickjs-fast lua; do cmp -s "$out/$one.wasm" "$here/../../plugins/guests/engines/$one.wasm" || { echo "WRONG plugins/guests/engines/$one.wasm is older than its source: cp $out/$one.wasm plugins/guests/engines/"; exit 1; }; done
"$here/python.sh" "$out"; cp "$here"/script.* "$out/"; sed -n '/^```lua/,/^```/{/^```/!p}' "$here/../../docs/lua.md" > "$out/older.lua"
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }
# Objects in a struct, which only a class of its own has.
if [ -f "$out/kotlin.wasm" ]; then
  dotnet build "$here/programs" -c Release -v q -nologo -clp:NoSummary -o "$out/given" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  mkdir "$out/object"; dotnet "$out/given/given.dll" files "$out/object"; "$here/../../plugins/guests/kotlin.sh" "$out/given.wasm" "$out/object"/{object,guest}.kt "$here/programs/given.kt"; dotnet "$out/given/given.dll" "$out/given.wasm"
  # The lines for Kotlin on the page, and its class Market.
  mkdir "$out/lines"; awk -v to="$out/lines/" '/^```/ { if (on) { close(on); on = "" } else if ($0 == "```kotlin") on = to (++k) ".kt"; else if ($0 == "```csharp") on = to "c" (++c) ".txt"; next } on { print > on }' "$here/../../docs/compiled-plugins.md"
  { printf 'using PocketWasm;\nusing OneGame;\n'; cat "$(grep -l 'GuestExports("market")' "$out/lines"/c*.txt)"; } > "$out/lines/Market.cs"
  dotnet build "$here/page" -c Release -v q -nologo -clp:NoSummary "-p:Lines=$out/lines/Market.cs" -o "$out/page" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  mkdir "$out/page-files"; dotnet "$out/page/page.dll" files "$out/page-files"
  for k in 1 2; do "$here/../../plugins/guests/kotlin.sh" "$out/page$k.wasm" "$out/page-files"/{game,market,guest}.kt "$out/lines/$k.kt"; done; dotnet "$out/page/page.dll" "$out/page1.wasm" "$out/page2.wasm" > "$out/page.txt" || { cat "$out/page.txt"; exit 1; }
fi
dotnet "$out/program/guests.dll" "$out"
# The scripts as a new project of Unity has them, without WASI, exceptions and saved states: an engine goes back in another way then.
mv "$out/program" "$out/full"; TICKS="$(python3 "$here/../../unity/parts.py" tiny)" build; for one in changes JavaScript Lua $([ ! -f "$out/python.wasm" ] || echo Python); do dotnet "$out/program/guests.dll" "$out" $one; done
[ ! -d "$out/new" ] || dotnet "$out/program/guests.dll" "$out/new" kotlin-lowered
# ComponentConverter/guests.sh takes the program with all parts from here.
mv "$out/program" "$out/tiny"; mv "$out/full" "$out/program"
