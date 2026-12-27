#!/usr/bin/env bash
# by-hand.sh kill [TIMES] | full FOLDER | mac | price | much | script FROM PROGRAM.wasm ARGUMENT...: what run.sh leaves out.
# kill: ends a real app that saves, with SIGKILL, and looks what the next one finds. full: FOLDER is a small disk of its own, such as an image that mkfs.btrfs or mkfs.ext4 made and root mounted; something else takes each block that a program frees. mac: the same on a small APFS disk that this makes in a file, without root. phone/make.sh has it for a phone. price: how much one save writes. much: names until there is no more room, ten minutes.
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
  price) # As root: a disk of ext4 in a file, and how much the block device below it was written.
    truncate -s 600M "$out/disk.img"; mkfs.ext4 -q -E lazy_itable_init=0,lazy_journal_init=0 "$out/disk.img"; mkdir "$out/disk"; mount -o loop "$out/disk.img" "$out/disk"; trap 'umount "$out/disk"' EXIT; dev="$(basename "$(findmnt -no SOURCE "$out/disk")")"
    written() { sync -f "$out/disk"; awk '{ print $7 / 2, $5 }' "/sys/block/$dev/stat"; }
    for how in plain:0 save:0 save:1000 save:16000 log:0; do d="$out/disk/${how/:/-}"; mkdir "$d"; [ "${how#*:}" = 0 ] || "${app[@]}" names "$d" "${how#*:}"; n=600; read -r a x < <(written); "${app[@]}" price "$d" "${how%:*}" $n; read -r b y < <(written)
      echo "${how%:*}, ${how#*:} other names: $(awk -v a="$a" -v b="$b" -v n=$n 'BEGIN { printf "%.1f", (b - a) / n }') KB on the disk for each"; done ;;
  much) "${app[@]}" much "$at" ;;
  script) from="$2"; program="$3"; shift 3; "${app[@]}" services "$at" "$program" "$out/programs/wasi.wasm" "$from" "$@" ;;
  *) sed -n '2,4s/^# //p' "$0"; exit 2 ;;
esac
