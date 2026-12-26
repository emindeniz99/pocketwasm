#!/usr/bin/env bash
# count.sh NAME=TICKS[@FOLDER]...: how many machine instructions the main loop (Store.Run) runs for three programs of programs/plain.c, for each choice of parts. In brackets: against the first column.
# The number is the same each time, so it shows a change of 0.1%, where milliseconds on a shared machine differ by 30%. It says nothing about caches and mispredicted jumps.
# ARCH: arm64 (without it), where qemu writes a line for each instruction in that function, or x64, where valgrind counts them. A call with a small number is taken off, so that the start does not count. FOLDER: this core from another checkout. About 3 minutes, most of them for building.
set -euo pipefail
. "$(dirname "$0")/common.sh"
export ARCH="${ARCH:-arm64}" OPT="${OPT:--O3}"; "$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"; modules="$("$bench/modules.sh")"
qemu=(setarch -R "$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu")
traced() { # APP FUNCTION NUMBER: how many instructions
  local at size base log ranges; log="$(mktemp "$BENCH/trace.XXXX")"
  if [ "$ARCH" = x64 ]; then
    (cd "$1" && valgrind --tool=callgrind --callgrind-out-file="$log" ./app "$modules/plain.wasm" "$2" "$3" > /dev/null 2>&1)
    callgrind_annotate --threshold=100 "$log" | awk '/Store_Run_/ { gsub(",", "", $1); print $1; exit }'; rm "$log"; return
  fi
  read -r at size <<< "$(llvm-nm -S "$1/app" | awk '/ Store_Run_/ { print $1, $2; exit }')"
  "${qemu[@]}" -d page -D "$log" "$1/app" || true
  base="$(awk '/^[0-9a-f]+-.*r--/ { print; exit }' "$log" | cut -d- -f1)"
  # A thread of qemu makes the program start at one of two places, 0x8200000 apart.
  ranges="$(for d in -0x8200000 0 0x8200000; do printf '0x%x+0x%x,' $((0x$base + d + 0x$at)) $((0x$size)); done)"; ranges="${ranges%,}"
  mkfifo "$log.pipe"; grep -c Trace < "$log.pipe" > "$log" & local counter=$!
  (cd "$1" && "${qemu[@]}" -one-insn-per-tb -d exec,nochain -dfilter "$ranges" -D "$log.pipe" ./app "$modules/plain.wasm" "$2" "$3" > /dev/null)
  wait $counter || true; cat "$log"; rm "$log" "$log.pipe"
}
names=(); apps=()
for one in "$@"; do
  ticks="${one#*=}"; from="$project"; [[ "$ticks" != *@* ]] || { from="$(cd "${ticks#*@}" && pwd)"; ticks="${ticks%%@*}"; }
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$from"; library "$dll" "$ticks")
  names+=("${one%%=*}"); apps+=("$(il2cpp "count-${one%%=*}" "$dll" "$bench/programs/Few.cs" Minimal)")
done
echo "| instructions of the main loop | $(printf '%s | ' "${names[@]}")"; echo "|---|$(printf -- '---:|%.0s' "${names[@]}")"
counts="$(mktemp -d "$BENCH/counts.XXXX")"
for load in "loop 1000 6000" "fib 8 14" "sort 50 150"; do
  read -r function few many <<< "$load"; first=""; line="| $function |"
  for app in "${apps[@]}"; do for n in "$few" "$many"; do
    while [ "$(jobs -r | wc -l)" -ge "$(nproc)" ]; do sleep 0.1; done
    traced "$app" "$function" "$n" > "$counts/$(basename "$app")-$n" &
  done; done; wait
  for app in "${apps[@]}"; do
    n=$(($(cat "$counts/$(basename "$app")-$many") - $(cat "$counts/$(basename "$app")-$few"))); first="${first:-$n}"
    line+=" $n ($(awk "BEGIN { printf \"%.4f\", $n / $first }")) |"
  done
  echo "$line"
done
