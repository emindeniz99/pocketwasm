#!/usr/bin/env bash
# run.sh: the second attack on the bindings for guests, against known.txt. Brings its tools itself, each by its hash: test/Guests, test/AttackGuests.
# ONLY: names, files, plug, js, lua, python, crowd, chaos, two, many, update, component, scene, money, accident, week, release, joined or partners. TALK=1: names also says what the generator said of each case.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; out="$cache/attack-guests2"; mkdir -p "$out/modules" "$out/rust/src"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
# What one version of rustc built, another one refuses.
. "$core/plugins/guests/tools.sh"; export WASI WASM_TOOLS WIT_BINDGEN TSC="$tools/tools/typescript/package/lib/tsc.js" LUALS="$tools/tools/luals/bin/lua-language-server" PYRIGHT="$tools/tools/pyright/package/index.js"
rust="$out/rust/target-$({ rustc -vV; echo "$WIT_BINDGEN"; } | cksum | cut -d" " -f1)"
want() { [ -z "${ONLY:-}" ] || [ "$ONLY" = "$1" ]; }
build() { dotnet build "$here/$1" -c Release -v q -nologo -clp:NoSummary -o "$out/$1" > "$out/$1.txt" || { grep -m 5 error "$out/$1.txt" | sort -u >&2; exit 1; }; }
said="$(mktemp -d "$out/said.XXXX")"
if want names || want files; then
  build names; files="$(mktemp -d "$out/files.XXXX")"
  TALK=1 dotnet "$out/names/names.dll" "$here/names/cases.txt" "$files" "$here/known.txt" > "$out/talk.txt"; grep -v "^    " "$out/talk.txt" > "$said/names"; [ -z "${TALK:-}" ] || cat "$out/talk.txt"
  python3 "$here/names/ways.py" "$out/talk.txt" "$here/known.txt" > "$said/ways"
fi
if want files; then
  { [ -f "$TSC" ] && [ -f "$LUALS" ] && [ -f "$PYRIGHT" ]; } || "$here/../Guests/types/run.sh" >&2 || exit 1
  printf '[package]\nname = "w"\nversion = "0.1.0"\nedition = "2021"\n[lib]\n[dependencies]\nwit-bindgen = { version = "=0.64.1", default-features = false, features = ["macros", "realloc", "bitflags"] }\n' > "$out/rust/Cargo.toml"; : > "$out/rust/src/lib.rs"
  CARGO_TARGET_DIR="$rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$out/rust/Cargo.toml" 2> "$out/cargo.txt" || { cat "$out/cargo.txt" >&2; exit 1; }
  WIT_RLIB="$(find "$rust/wasm32-unknown-unknown" -name 'libwit_bindgen-*.rlib' | head -1)"; WIT_LIBS="$(find "$rust" -name '*.rlib' -o -name '*.so' | xargs -n1 dirname | sort -u | tr '\n' ' ')"; export WIT_RLIB WIT_LIBS
  python3 "$here/../AttackGuests/names/files.py" "$files" "$here/known.txt" > "$said/files" 2>&1
fi
if want plug || want js || want lua || want python || want crowd || want chaos || want two || want update || want partners || want money || want week || want release || want joined; then
  { [ -f "$out/modules/lua.wasm" ] && [ -f "$out/modules/quickjs.wasm" ] && [ -z "$(find "$core/plugins/guests" -newer "$out/modules/lua.wasm" -type f)" ]; } || { "$core/plugins/guests/build.sh" quickjs "$out/modules/quickjs.wasm" >&2 && "$core/plugins/guests/build.sh" lua "$out/modules/lua.wasm" >&2 || exit 1; }
  "$here/../Guests/python.sh" "$out/modules" || exit 1
  build run; wit="$(mktemp -d "$out/wit.XXXX")"; dotnet "$out/run/attack2.dll" files "$wit"
  "$WIT_BINDGEN" c "$wit/game.wit" -w guest --out-dir "$wit" > "$out/wit.txt" 2>&1 || { cat "$out/wit.txt" >&2; exit 1; }
  "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -Wl,--export=__stack_pointer -I "$wit" "$here/run/plugin.c" "$wit/guest.c" "$wit/guest_component_type.o" -o "$out/modules/plugin.wasm" || exit 1
  mkdir -p "$wit/rust/wit"; cp -r "$here/rust/Cargo.toml" "$here/rust/src" "$wit/rust/"; cp "$wit/game.wit" "$wit/rust/wit/"
  RUSTFLAGS="-C link-arg=--export=__stack_pointer" CARGO_TARGET_DIR="$rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$wit/rust/Cargo.toml" >&2 || exit 1; cp "$rust/wasm32-unknown-unknown/release/crowd.wasm" "$out/modules/rust.wasm"
  for part in plug js lua $([ ! -f "$out/modules/python.wasm" ] || echo python) crowd chaos; do ! want $part || dotnet "$out/run/attack2.dll" "$out/modules" "$here/known.txt" $part > "$said/$part" 2>&1 & done; wait
fi
if want two; then
  files="$(mktemp -d "$out/two.XXXX")"; dotnet build "$here/two/game" -c Release -v q -nologo -clp:NoSummary --no-incremental -o "$out/two" > "$files/build.txt" || { grep -m 5 " error " "$files/build.txt" >&2; exit 1; }
  : > "$files/tools.txt"; dotnet "$out/two/two.dll" "$out/modules" "$here/known.txt" "$files" > /dev/null
  "$WASM_TOOLS" component wit "$files/game.wit" 2>&1 > /dev/null | head -1 > "$files/tools.txt"
  dotnet "$out/two/two.dll" "$out/modules" "$here/known.txt" "$files" > "$said/two" 2>&1
fi
if want update; then
  for v in 1 2; do dotnet build "$here/update" -c Release -v q -nologo -clp:NoSummary -p:App=$v -o "$out/app$v" > "$out/app$v.txt" || { grep -m 5 " error " "$out/app$v.txt" >&2; exit 1; }; done
  files="$(mktemp -d "$out/update.XXXX")"; dotnet "$out/app1/update.dll" files "$files"; "$WIT_BINDGEN" c "$files/game.wit" -w guest --out-dir "$files" > /dev/null 2>&1 || exit 1
  for v in 1 2 3; do "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -DVERSION=$v -Wl,--export=__stack_pointer -I "$files" "$here/update/plugin.c" "$files/guest.c" "$files/guest_component_type.o" -o "$out/modules/plugin$v.wasm" || exit 1; done
  dotnet "$out/app1/update.dll" "$out/modules" "$here/known.txt" > "$said/update" 2>&1
  # The next version of the app goes on from what this one saved.
  dotnet "$out/app1/update.dll" app "$out/modules" "$files/state"; KNOWN="$here/known.txt" dotnet "$out/app2/update.dll" app "$out/modules" "$files/state" > "$said/app" 2>&1
  # Plugins and scripts made for each version of the app, in each.
  cp "$out/modules/lua.wasm" "$out/modules/quickjs.wasm" "$files/"
  for v in 1 2; do
    mkdir "$files/$v"; dotnet "$out/app$v/update.dll" files "$files/$v"; "$WIT_BINDGEN" c "$files/$v/game.wit" -w guest --out-dir "$files/$v" > /dev/null 2>&1 || exit 1
    for p in 1 2 3 4 5 6; do [ $v$p = 14 ] || "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -DMADE=$v -DPART=$p -Wl,--export=__stack_pointer -I "$files/$v" "$here/update/made.c" "$files/$v/guest.c" "$files/$v/guest_component_type.o" -o "$files/made$v$p.wasm" || exit 1; done
  done
  for v in 1 2; do dotnet "$out/app$v/update.dll" made "$files" "$here/known.txt" > "$said/made-$v" 2>&1; done
fi
if want component; then
  build component; files="$(mktemp -d "$out/component.XXXX")"
  for v in 1 3; do printf '(module (func (export "start") %s) (func (export "version") (result i32) i32.const %d))' "$([ $v = 1 ] || echo unreachable)" $v > "$files/$v.wat"; "$WASM_TOOLS" parse "$files/$v.wat" -o "$files/$v.plain"; done
  about() { node "$core/tools/sign.mjs" about event "$1" "$files/$2.plain" "$files/$1.wasm" > /dev/null; }; about 1 1; about 3 3; about 4 1
  # For two versions of the app: the second module calls a function that only the second app has.
  sed 's/(module /(module (import "game" "gift" (func)) /; s/i32.const 1/i32.const 2/' "$files/1.wat" > "$files/gift.wat"; "$WASM_TOOLS" parse "$files/gift.wat" -o "$files/gift.plain"
  named() { node "$core/tools/sign.mjs" about "$1" "$2" "$files/$3.plain" "$files/$1.$2.wasm" > /dev/null; }; named event-1 1 1; named event-2 1 gift; named event 2 gift; named event 3 gift
  (cd "$files" && dotnet "$out/component/component.dll" "$here/known.txt" 1.wasm 1.wasm 3.wasm 4.wasm) > "$said/component" 2>&1
fi
if want scene; then
  build scene; files="$(mktemp -d "$out/scene.XXXX")"; (cd "$files" && dotnet "$out/scene/scene.dll" "$here/known.txt") > "$said/scene" 2>&1
fi
if want money; then
  build money; files="$(mktemp -d "$out/money.XXXX")"; "$here/money/build.sh" "$files" "$out/modules" || exit 1
  for how in numbers phone clock files; do mkdir "$files/$how"; (cd "$files/$how" && dotnet "$out/money/money.dll" "$files" "$here/known.txt" $how) > "$said/money-$how" 2>&1 & done; wait
fi
if want week; then
  build week; build money; files="$(mktemp -d "$out/week.XXXX")"; mkdir "$files/a" "$files/b" "$files/names"; "$here/money/build.sh" "$files" "$out/modules" || exit 1
  # Games and editors do not speak English: a comma for the decimal point, and a minus that no compiler knows.
  (cd "$files/a" && dotnet "$out/week/week.dll" "$out/modules" "$here/known.txt" tr-TR) > "$said/week-component" 2>&1 &
  (cd "$files/b" && dotnet "$out/money/money.dll" "$files" "$here/known.txt" week sv-SE) > "$said/week-events" 2>&1 &
  "$here/week/generator.sh" "$out/money/PocketWasm.Guests.Generator.dll" "$files/names" > "$said/week-generator" 2>&1 & wait
fi
if want release; then
  build money; files="$(mktemp -d "$out/release.XXXX")"; mkdir "$files/phone" "$files/team"; "$here/money/build.sh" "$files" "$out/modules" || exit 1
  (cd "$files/phone" && dotnet "$out/money/money.dll" "$files" "$here/known.txt" release tr-TR) > "$said/release-phone" 2>&1
  NODE_NO_WARNINGS=1 node "$here/release/team.mjs" "$core" "$files/team" > "$said/release-team" 2>&1
fi
if want joined; then
  for v in 1 2; do dotnet build "$here/joined" -c Release -v q -nologo -clp:NoSummary -p:App=$v -o "$out/joined$v" > "$out/joined$v.txt" || { grep -m 5 " error " "$out/joined$v.txt" >&2; exit 1; }; done
  files="$(mktemp -d "$out/joined.XXXX")"; "$here/joined/build.sh" "$out/joined1" "$out/joined2" "$out/modules" "$files" > /dev/null || exit 1; mkdir "$files/phone"
  # One phone: app 1, its update, and back.
  (cd "$files/phone"; n=0; for step in "1 app 1" "2 app 2" "1 app 1 again"; do n=$((n + 1)); dotnet "$out/joined${step%% *}/joined.dll" phone "${step#* }" "$files" "$here/known.txt" > "$said/joined-$n" 2>&1; done)
  for how in objects constants; do dotnet "$out/joined1/joined.dll" $how "$files" "$here/known.txt" > "$said/joined-$how" 2>&1 & done; wait
fi
if want accident; then
  build accident; files="$(mktemp -d "$out/accident.XXXX")"; engines="$core/plugins/guests/engines"; guest() { dotnet "$out/accident/accident.dll" "$engines" "$here/known.txt" "$@"; }
  "$WASM_TOOLS" parse "$here/accident/holds.wat" -o "$files/holds.wasm"
  (dotnet "$out/accident/accident.dll" files "$files" && "$core/plugins/guests/kotlin.sh" "$files/kotlin.wasm" "$files"/{game,market,guest}.kt "$here/accident/plugin.kt" >&2; [ $? = 3 ] || guest kotlin "$files/kotlin.wasm" > "$said/accident-kotlin" 2>&1) &
  ("$here/accident/versions.sh" "$files/versions" "$engines" "$out/accident" "$out/accident/PocketWasm.Guests.Generator.dll" >&2; guest versions "$files/versions/said" > "$said/accident-versions" 2>&1) &
  guest numbers > "$said/accident-numbers" 2>&1 & guest dead > "$said/accident-dead" 2>&1 & guest holds "$files/holds.wasm" > "$said/accident-holds" 2>&1 & wait
fi
if want partners; then
  dotnet build "$here/many-plugins" -c Release -v q -nologo -clp:NoSummary -o "$out/partners" > "$out/partners.txt" || { grep -m 5 " error " "$out/partners.txt" >&2; exit 1; }
  "$here/many-plugins/build.sh" "$out/partners/partners.dll" "$out/modules" "$(mktemp -d "$out/partners.XXXX")" >&2 || exit 1
  for how in five one; do dotnet "$out/partners/partners.dll" "$out/modules" "$here/known.txt" $how > "$said/partners-$how" 2>&1 & done; wait
fi
if want many; then build many; dotnet "$out/many/many.dll" "$here/known.txt" > "$said/many" 2>&1; fi
# Each part ends in a line "N tests, W wrong, K known faults"; the last line has their sum. A part that did not come to its end is wrong.
for part in names ways files plug js lua python crowd chaos two many update app made-1 made-2 component scene money-numbers money-phone money-clock money-files accident-numbers accident-dead accident-holds accident-kotlin accident-versions week-component week-events week-generator release-phone release-team joined-1 joined-2 joined-3 joined-objects joined-constants partners-five partners-one; do [ -f "$said/$part" ] || continue; echo "== $part"; cut -c1-500 "$said/$part"; grep -qE '^[0-9]+ tests, ' "$said/$part" || echo "1 tests, 1 wrong, 0 known faults" | tee -a "$said/$part"; done
echo "== all"; echo "$out/modules"
cat "$said"/* | awk '/^[0-9]+ tests, / { n += $1; w += $3; k += $5 } END { print n " tests, " w " wrong, " k " known faults"; exit w > 0 || n == 0 }'
