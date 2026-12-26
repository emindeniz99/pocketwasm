#!/usr/bin/env bash
# js2.sh ENGINE FOLDER [NAME=CORE...]: five scripts in our JavaScript engine and as modules of js2 and JZ on this core, as Unity's IL2CPP builds them (programs/Race.cs).
# ENGINE: a checkout of that engine, which is not public yet. FOLDER: five scripts NAME.js, such as those of programs/jz, and, from each, NAME-js2.wasm (js2wasm NAME.js --target standalone) and NAME-jz.wasm. CORE: this core from another checkout.
# OPT: -O3 or -Os. ONLY: one script. Nothing in $BENCH may be published.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; engine="$(cd "$1" && pwd)"; folder="$(cd "$2" && pwd)"; shift 2; export OPT="${OPT:--O3}"
[ $# -gt 0 ] || set -- "now=$project"
for one in "$@"; do
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$(cd "${one#*=}" && pwd)"; library "$dll" "")
  echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$dll/Visible.cs"
  # shellcheck disable=SC2046 # one argument per file
  csc "$dll" -target:library "-out:$dll/JsEngine.dll" "$dll/Visible.cs" $(sources "$engine/src/JsEngine")
  app="$(il2cpp "race-${one%%=*}" "$dll" "$bench/programs/Race.cs" Minimal)"
  echo "| ${one%%=*}, $OPT, ms | our JavaScript engine | js2 | JZ |"; echo "|---|---:|---:|---:|"
  (cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$folder" ${ONLY:+"$ONLY"})
done
