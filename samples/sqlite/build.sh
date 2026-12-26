#!/usr/bin/env bash
# build.sh OUT.wasm: SQLite 3.55.0 from the source of sqlite.org, for a database in a file (Sqlite.OpenFile), 0.8 MB. The file that sqlite.org publishes as WebAssembly keeps databases in memory only.
# WASI_SDK: the folder of wasi-sdk (https://github.com/WebAssembly/wasi-sdk/releases). Without it the one that test/Languages/run.sh brought.
set -euo pipefail
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; sdk="${WASI_SDK:-$(ls -d "$cache"/languages/tools/wasi-sdk/*/ 2> /dev/null | tail -1 || true)}"
[ -x "${sdk%/}/bin/clang" ] || { echo "build.sh needs wasi-sdk: WASI_SDK names its folder" >&2; exit 3; }
version=3550000; source="$cache/sqlite-amalgamation-$version"
if [ ! -d "$source" ]; then
  new="$(mktemp -d "$cache/sqlite.XXXX")"; curl -sSfL --retry 4 -o "$new/source.zip" "https://sqlite.org/2026/sqlite-amalgamation-$version.zip"
  echo "c3408626159420e3096ff78825648787eb92e3e1250ecbae1ea096cfeb1fd782  $new/source.zip" | sha256sum -c --quiet; python3 -I -m zipfile -e "$new/source.zip" "$new"; mv "$new/sqlite-amalgamation-$version" "$source"
fi
# What Sqlite.cs calls. The linker leaves out what none of it needs.
functions="malloc free open_v2 close_v2 errmsg prepare_v2 step reset finalize last_insert_rowid changes get_autocommit serialize deserialize bind_parameter_count bind_null bind_int64 bind_double bind_text bind_blob bind_zeroblob
  column_count column_name column_type column_int64 column_double column_text column_blob column_bytes"
"${sdk%/}/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -DSQLITE_THREADSAFE=0 -DSQLITE_OMIT_LOAD_EXTENSION -DSQLITE_OMIT_WAL -DSQLITE_DEFAULT_MEMSTATUS=0 -DSQLITE_DQS=0 -DSQLITE_OMIT_DEPRECATED \
  -D_WASI_EMULATED_GETPID -D_WASI_EMULATED_SIGNAL -D_WASI_EMULATED_PROCESS_CLOCKS -lwasi-emulated-getpid -lwasi-emulated-signal -lwasi-emulated-process-clocks \
  $(for one in $functions; do echo "-Wl,--export=sqlite3_$one"; done) -o "$1" "$source/sqlite3.c"
