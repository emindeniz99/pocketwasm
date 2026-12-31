#!/usr/bin/env bash
# run.sh [NAME]: attacks on the file system of plugins, plugins/files with the class Services, against known.txt. NAME: only the tests with this in their name, and what each known fault says. CORE: another checkout. FUZZ="KINDS SEED ROUNDS": random programs beside a dictionary, as long as you like; Model.cs has the kinds. OTHER: a second files.wasm, and each start takes one of the two.
# BANK="SEED ROUNDS [restarts]": the same with SQLite. The programs need wasi-sdk: WASI_SDK, or the one that test/Languages/run.sh brought. ONLY=build: only builds, and prints the folder.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/attackfiles.XXXX")"; mkdir "$out/files" "$out/programs"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
files="$core/plugins/files/files.wasm"; p="$out/programs"; sdk="${WASI_SDK:-$(ls -d "$cache"/languages/tools/wasi-sdk/*/ 2> /dev/null | tail -1 || true)}"; sdk="${sdk%/}"; sdk="${sdk:-none}"; "$core/plugins/wasi/build.sh" "$p/wasi.wasm"
if [ -x "$sdk/bin/clang" ]; then
  WASI_SDK="$sdk" "$core/samples/sqlite/build.sh" "$p/sqlite.wasm" & first=$!; ls -d "$cache"/sqlite-amalgamation-* > /dev/null 2>&1 || wait $first; source="$(ls -d "$cache"/sqlite-amalgamation-* | tail -1)"; cc=("$sdk/bin/clang" --target=wasm32-wasip1 -O2 -s -w)
  "${cc[@]}" -DSQLITE_THREADSAFE=0 -DSQLITE_OMIT_LOAD_EXTENSION -D_WASI_EMULATED_GETPID -D_WASI_EMULATED_SIGNAL -D_WASI_EMULATED_PROCESS_CLOCKS -lwasi-emulated-getpid -lwasi-emulated-signal -lwasi-emulated-process-clocks -I "$source" -o "$p/bank.wasm" "$here/programs/bank.c" "$source/sqlite3.c" & second=$!
  "${cc[@]}" -o "$p/calls.wasm" "$here/programs/calls.c"; clang -O2 -w -o "$p/calls" "$here/programs/calls.c"; wait $first; wait $second
fi
[ "${ONLY:-}" != build ] || { echo "$out"; exit; }
[ -z "${FUZZ:-}" ] || { dotnet "$out/program/files.dll" "$files" fuzz $FUZZ ${OTHER:+"$OTHER"}; exit; }
[ -z "${BANK:-}" ] || { dotnet "$out/program/files.dll" "$files" bank "$p/bank.wasm" "$p/wasi.wasm" $BANK; exit; }
# What the device does meets a real disk, and the others one in memory.
part() { mkdir "$out/files/$1"; [ "$1" != device ] || export DISK=1; "$here/../memory.sh" "$out/files/$1" dotnet "$out/program/files.dll" "$files" tests "$out/files/$1" "$here/known.txt" "$p" "$2" > "$out/$1.txt" 2>&1 || true; }
if [ $# -gt 0 ]; then part one "$1"; cat "$out/one.txt"; ! grep -q '^WRONG' "$out/one.txt" && tail -1 "$out/one.txt" | grep -q ' 0 wrong,'; exit; fi
# Four parts at a time, a minute in all.
export -f part; export out files here p; parts=(random mixed lists many repaired device states game stranger program names much programs)
printf '%s\n' "${parts[@]}" | xargs -P 4 -I{} bash -c 'part {} {}/'
said=(); for one in "${parts[@]}"; do tail -1 "$out/$one.txt" | grep -qE '^[0-9]+ tests, ' || echo "WRONG the part $one has no end: $(tail -1 "$out/$one.txt")"; done | tee "$out/lost.txt"
for one in "${parts[@]}"; do said+=("$out/$one.txt"); done; grep -hE '^(WRONG|NOT TRIED|     )' "${said[@]}" || true
# A test may not be in two parts or in none, and each line of known.txt has its test.
awk -v lost="$(grep -c . "$out/lost.txt" || true)" -v names="$(grep -c '^[^#]' "$here/known.txt")" -v tried="$([ -x "$sdk/bin/clang" ] && echo 1 || echo 0)" '/^[0-9]+ tests, / { t += $1; w += $3; k += $5 } END { w += lost; if (tried && !w && k != names) { print "WRONG known.txt names " names " faults, and " k " tests failed as it says"; w++ } printf "%d tests, %d wrong, %d known faults\n", t, w, k; exit w > 0 }' "${said[@]}"
