#!/usr/bin/env bash
# run.sh [time]: SQL for plugins and scripts, docs/sql.md: unity/Samples/JavaScript/Sql.cs with the two wrappers of the page, over SQLite 3.19.3, the one of this computer, and ours as a plugin. IL2CPP=1: as a program of Unity's il2cpp. time: what a search takes, without the tests.
# UPDATE=1 writes the folder files anew: what the generator makes for who writes guests. Needs a C compiler, cargo with the target wasm32-unknown-unknown, and brings the sources of SQLite 3.19.3 from sqlite.org, 2 MB, once.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/sql.XXXX")"
sqlite="$(python3 "$core/samples/ready/get.py" sqlite)"; engines="$core/plugins/guests/engines"
# The oldest one that the page speaks of: Android 8 and iOS 11 have it.
old="$cache/sqlite-3.19.3"
if [ ! -f "$old/libsqlite3.so" ]; then
  mkdir -p "$old"; curl -sSf -m 300 -o "$out/old.zip" https://www.sqlite.org/2017/sqlite-amalgamation-3190300.zip
  echo "130185efe772a7392c5cecb4613156aba12f37b335ef91e171c345e197eabdc1  $out/old.zip" | sha256sum -c --quiet
  python3 -m zipfile -e "$out/old.zip" "$out/old"; cc -O2 -w -shared -fPIC -o "$out/libsqlite3.so" "$out/old/sqlite-amalgamation-3190300/sqlite3.c" -ldl -lpthread; mv "$out/libsqlite3.so" "$old/libsqlite3.so"
fi
mkdir "$out/page"; for one in GameSqlite OwnSqlite; do awk -v from="\`\`\`csharp $one.cs" '$0 == from { on = 1; next } /^```/ { on = 0 } on' "$core/docs/sql.md" > "$out/page/$one.cs"; done
build() { dotnet build "$here" "-p:Page=$out/page" "-p:Ticks=\"${TICKS:-}\"" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }; }
build; mkdir "$out/files"; dotnet "$out/bin/sql.dll" files "$out/files"; [ -z "${UPDATE:-}" ] || cp "$out"/files/db.* "$here/files/"
for one in db.wit db.d.ts db.d.lua db.pyi; do diff "$here/files/$one" "$out/files/$one" || { echo "WRONG $one is older than Sql.cs: UPDATE=1 $0"; exit 1; }; done
CARGO_TARGET_DIR="$cache/sql-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$here/rust/Cargo.toml" >&2
if [ -n "${IL2CPP:-}" ]; then
  . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"; ticks="${TICKS-WASM_GUESTS}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; { generator; echo "-define:$ticks"; printf '%s\n' "$here"/*.cs "$out"/page/*.cs "$core/unity/Samples/JavaScript/Sql.cs" "$core/samples/sqlite/Sqlite.cs" "$core/samples/ready/Emscripten.cs"; } > "$dll/main.rsp"
  app=("$(il2cpp sql "$dll" "@$dll/main.rsp" Experimental)/app"); cd "$(dirname "${app[0]}")"
else
  app=(dotnet "$out/bin/sql.dll")
fi
mkdir "$out/python"; "$here/../Guests/python.sh" "$out/python"
code=0; for folder in "$old" ""; do PYTHON="$out/python" LD_LIBRARY_PATH="$folder" "${app[@]}" "$engines" "$sqlite" "$cache/sql-rust/wasm32-unknown-unknown/release/guest.wasm" "$@" || code=1; done; exit $code
