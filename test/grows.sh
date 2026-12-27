#!/usr/bin/env bash
# grows.sh [write]: compiles the core alone, Tiny and everything, and fails when one is more than 1,024 bytes larger than its line in grows.txt, so that nobody makes the smallest build larger without knowing it.
# These are the bytes of the DLL, which takes seconds. bench/size.sh measures what a phone downloads; it is about a third of that for the core alone. write: puts today's numbers into the file. Say in the commit why they grew.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; list="$here/grows.txt"; out="$(mktemp -d "${TMPDIR:-/tmp}/grows.XXXX")"; code=0; said=""
none="$(sed -n 's/^none="\(.*\)"$/\1/p' "$here/../bench/size.sh")"; tiny="$none"
for part in VALIDATOR SERVICES PAUSE STACKS LOADER PIECES; do tiny="$(sed "s/WASM_NO_$part\(;\|\$\)//" <<< "$tiny")"; done; tiny+=";WASM_NO_FILES"
while read -r name was; do
  case $name in core) ticks="$none" ;; tiny) ticks="$tiny" ;; full) ticks="" ;; *) echo "WRONG line of grows.txt: $name"; exit 1 ;; esac
  dotnet build "$here/../src/WasmCore" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${ticks%;}\"" -p:DebugType=none -o "$out/$name" > "$out/log" || { grep -m 3 error "$out/log"; exit 1; }
  now="$(stat -c %s "$out/$name/WasmCore.dll")"; said+="$name $now"$'\n'
  if [ "${1:-}" != write ] && [ "$now" -gt $((was + 1024)) ]; then echo "WRONG: $name has $now bytes and had $was. Can it be smaller? If it has to grow: test/grows.sh write, and say why"; code=1; fi
  [ "$now" -ge $((was - 1024)) ] || [ "${1:-}" = write ] || echo "$name shrank from $was to $now bytes: test/grows.sh write keeps it so"
done < "$list"
[ "${1:-}" != write ] || printf %s "$said" > "$list"
printf %s "$said" | paste -sd, -; exit $code
