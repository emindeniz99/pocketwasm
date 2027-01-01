#!/usr/bin/env bash
# run.sh: attacks on the bindings for guests, against known.txt. Two minutes. Only the first time it brings its tools: wasi-sdk, wasm-tools, wit-bindgen, TypeScript and LuaLS, each by its hash (test/Guests). Prints the folder with the modules, for il2cpp.sh and mono.sh.
# ONLY: names, files, plug, js, lua, python or checked. TALK=1: names also says what the generator said of each case.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; out="$cache/attack-guests"; mkdir -p "$out/modules" "$out/rust/src"; code=0; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
# What one version of rustc built, another one refuses.
. "$core/plugins/guests/tools.sh"; export WASI WASM_TOOLS WIT_BINDGEN TSC="$tools/tools/typescript/package/lib/tsc.js" LUALS="$tools/tools/luals/bin/lua-language-server" PYRIGHT="$tools/tools/pyright/package/index.js"
rust="$out/rust/target-$({ rustc -vV; echo "$WIT_BINDGEN"; } | cksum | cut -d" " -f1)"
{ [ -f "$TSC" ] && [ -f "$LUALS" ] && [ -f "$PYRIGHT" ]; } || "$here/../Guests/types/run.sh" >&2 || exit 1
want() { [ -z "${ONLY:-}" ] || [ "$ONLY" = "$1" ]; }
build() { dotnet build "$here/$1" -c Release -v q -nologo -clp:NoSummary "${@:3}" -o "$out/$2" > "$out/$2.txt" || { grep -m 5 error "$out/$2.txt" | sort -u >&2; exit 1; }; }
if want names || want files; then
  build names names; files="$(mktemp -d "$out/files.XXXX")"
  dotnet "$out/names/names.dll" "$here/names/cases.txt" "$files" "$here/known.txt" > "$out/said.txt" || code=1; ! want names || { echo "== names"; cut -c1-400 "$out/said.txt"; }
fi
if want files; then
  printf '[package]\nname = "w"\nversion = "0.1.0"\nedition = "2021"\n[lib]\n[dependencies]\nwit-bindgen = { version = "=0.64.1", default-features = false, features = ["macros", "realloc", "bitflags"] }\n' > "$out/rust/Cargo.toml"; : > "$out/rust/src/lib.rs"
  CARGO_TARGET_DIR="$rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$out/rust/Cargo.toml" 2> "$out/cargo.txt" || { cat "$out/cargo.txt" >&2; exit 1; }
  WIT_RLIB="$(find "$rust/wasm32-unknown-unknown" -name 'libwit_bindgen-*.rlib' | head -1)"; WIT_LIBS="$(find "$rust" -name '*.rlib' -o -name '*.so' | xargs -n1 dirname | sort -u | tr '\n' ' ')"; export WIT_RLIB WIT_LIBS
  echo "== files"; python3 "$here/names/files.py" "$files" "$here/known.txt" || code=1
fi
if want plug || want js || want lua || want python || want checked; then
  [ -f "$out/modules/lua.wasm" ] && [ -z "$(find "$core/plugins/guests" -newer "$out/modules/lua.wasm" -type f)" ] || { "$core/plugins/guests/build.sh" quickjs "$out/modules/quickjs.wasm" >&2 && "$core/plugins/guests/build.sh" lua "$out/modules/lua.wasm" >&2 || exit 1; }
  "$here/../Guests/python.sh" "$out/modules" || exit 1
  "$WASM_TOOLS" parse "$here/run/plug.wat" -o "$out/modules/plug.wasm" || exit 1
  build run run; for part in plug js lua $([ ! -f "$out/modules/python.wasm" ] || echo python); do ! want $part || { echo "== $part"; dotnet "$out/run/attack.dll" "$out/modules" "$here/known.txt" $part | cut -c1-400 || code=1; }; done
  ! want checked || { build run checked -p:Checked=true; echo "== checked"; dotnet "$out/checked/attack.dll" "$out/modules" "$here/known.txt" checked | cut -c1-400 || code=1; }
fi
echo "$out/modules"
exit $code
