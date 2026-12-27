#!/usr/bin/env bash
# by-hand.sh kill [TIMES] | full FOLDER | mac | much | script FROM PROGRAM.wasm ARGUMENT...: what run.sh leaves out.
# kill: ends a real app that saves, with SIGKILL, and looks what the next one finds. full: FOLDER is a small disk of its own, such as an image that mkfs.btrfs or mkfs.ext4 made and root mounted; something else takes each block that a program frees. mac: the same on a small APFS disk that this makes in a file, without root. phone/make.sh has it for a phone. much: names until there is no more room, ten minutes.
# script: a ready program with a copy of the folder FROM: a folder with programs/save.js, qjs-wasi.wasm qjs --std /save.js; a folder with programs/saves.py and lib of Python, python.wasm python /saves.py.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; files="$(cd "$here/../.." && pwd)/plugins/files/files.wasm"; out="$(ONLY=build "$here/run.sh")"; app=(dotnet "$out/program/files.dll" "$files"); at="$out/files"
full() { for start in 1 2 3 4; do code=0; "${app[@]}" full "$1" $start || code=$?; [ $code = 3 ] || return $code; done; }
case "${1:-}" in
  kill) wrong=0; for ((i = 0; i < ${2:-40}; i++)); do
      "${app[@]}" saver "$at" > "$out/said" & sleep "0.$((RANDOM % 60 + 25))"; kill -9 $!; wait $! 2> /dev/null || true
      # The last line can be half there.
      said="$(head -n -1 "$out/said" | tail -1)"; has="$("${app[@]}" saver "$at" check)"; [ "${said:-0}" -le "${has%% *}" ] 2> /dev/null || { echo "said ${said:-0}, there is $has"; wrong=$((wrong + 1)); }
    done; echo "killed ${2:-40} times, $wrong wrong, the save has the number $has" ;;
  full) full "$2" ;;
  mac) hdiutil create -size 200m -fs APFS -volname wasmfull "$out/disk.dmg" > /dev/null; mkdir "$out/disk"; hdiutil attach -nobrowse -mountpoint "$out/disk" "$out/disk.dmg" > /dev/null; trap 'hdiutil detach "$out/disk" > /dev/null' EXIT; full "$out/disk" ;;
  much) "${app[@]}" much "$at" ;;
  script) from="$2"; program="$3"; shift 3; "${app[@]}" services "$at" "$program" "$out/programs/wasi.wasm" "$from" "$@" ;;
  *) sed -n '2,4s/^# //p' "$0"; exit 2 ;;
esac
