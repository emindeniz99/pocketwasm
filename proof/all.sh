#!/usr/bin/env bash
# all.sh [dotnet|il2cpp|phone]...: all 2^32 operands of each instruction that has one of 32 bits, on the core as .NET runs it, as il2cpp's program with all checks as in a game, and the same with the main loop of phones. OPT: -O3 without it, or Android's -Os. JOBS: processes.
# What is right says V8, which gives them to the processor. all/expected.txt has it, for a device without V8. NEW=1 writes it anew. What it needs: bench/README.md, and Node.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../bench/common.sh"; "$bench/unity.sh"; [ $# -gt 0 ] || set -- dotnet il2cpp phone
work="$BENCH/proof-all"; mkdir -p "$work"; jobs="${JOBS:-$(nproc)}"; symbols="$(python3 "$project/unity/parts.py" tiny)"
if [ -n "${NEW:-}" ]; then node "$here/all/module.mjs" "$work/all.wasm" run > "$here/all/expected.txt"; else node "$here/all/module.mjs" "$work/all.wasm"; fi
bad=0
for one in "$@"; do
  case "$one" in
    dotnet) dotnet build "$here/all" -c Release -v q -nologo -clp:"ErrorsOnly;NoSummary" "-p:Ticks=${symbols//;/%3B}" -o "$work/dotnet"; program=(dotnet "$work/dotnet/all.dll") ;;
    *) dlls="$work/$one-dlls"; library "$dlls" "$symbols$([ "$one" = il2cpp ] || echo ";WASM_SECOND_SWITCH")"; program=("$(OPT="${OPT:--O3}" il2cpp "proof-$one${OPT:-}" "$dlls" "$here/all/Program.cs" Experimental | tail -1)/app") ;;
  esac
  began=$SECONDS; pids=()
  for part in $(seq 0 $((jobs - 1))); do "${program[@]}" "$work/all.wasm" "$here/all/expected.txt" "$part" "$jobs" > "$work/$one.$part" & pids+=($!); done
  for p in "${pids[@]}"; do wait "$p" || bad=1; done
  sort "$work/$one".[0-9]* | sed "s/^/$one: /"; echo "$one: $((SECONDS - began)) s"
done
exit $bad
