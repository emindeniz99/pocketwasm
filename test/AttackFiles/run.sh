#!/usr/bin/env bash
# run.sh [NAME]: attacks on the file system of plugins, plugins/files with the class Services, against known.txt. NAME: only the tests with this in their name, and what each known fault says. CORE: another checkout. FUZZ="KINDS SEED ROUNDS": random programs beside a dictionary, as long as you like; Model.cs has the kinds.
# BANK="SEED ROUNDS [restarts]": the same with SQLite. The programs need wasi-sdk: WASI_SDK, or the one that test/Languages/run.sh brought. ONLY=build: only builds, and prints the folder.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/attackfiles.XXXX")"; mkdir "$out/files" "$out/programs"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
files="$core/plugins/files/files.wasm"; p="$out/programs"; sdk="${WASI_SDK:-$(ls -d "$cache"/languages/tools/wasi-sdk/*/ 2> /dev/null | tail -1 || true)}"; sdk="${sdk%/}"; "$core/plugins/wasi/build.sh" "$p/wasi.wasm"
if [ -x "$sdk/bin/clang" ]; then
  WASI_SDK="$sdk" "$core/samples/sqlite/build.sh" "$p/sqlite.wasm"; source="$(ls -d "$cache"/sqlite-amalgamation-* | tail -1)"; cc=("$sdk/bin/clang" --target=wasm32-wasip1 -O2 -s -w)
  "${cc[@]}" -DSQLITE_THREADSAFE=0 -DSQLITE_OMIT_LOAD_EXTENSION -D_WASI_EMULATED_GETPID -D_WASI_EMULATED_SIGNAL -D_WASI_EMULATED_PROCESS_CLOCKS -lwasi-emulated-getpid -lwasi-emulated-signal -lwasi-emulated-process-clocks -I "$source" -o "$p/bank.wasm" "$here/programs/bank.c" "$source/sqlite3.c"
  "${cc[@]}" -o "$p/calls.wasm" "$here/programs/calls.c"; clang -O2 -w -o "$p/calls" "$here/programs/calls.c"
fi
[ "${ONLY:-}" != build ] || { echo "$out"; exit; }
[ -z "${FUZZ:-}" ] || { dotnet "$out/program/files.dll" "$files" fuzz $FUZZ; exit; }
[ -z "${BANK:-}" ] || { dotnet "$out/program/files.dll" "$files" bank "$p/bank.wasm" "$p/wasi.wasm" $BANK; exit; }
dotnet "$out/program/files.dll" "$files" tests "$out/files" "$here/known.txt" "$p" "$@"
