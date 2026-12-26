#!/bin/bash
# trace.sh NAME LOAD ROUNDS "CPU Counters" [TAG]: records a running program for 4 s. out/long-NAME is the program with ROUNDS rounds of each load. OPTS: a file from --show-recording-options, with countingMode "delivery" for the finer mode
B=$PWD; M=$(tail -1 $B/out/modules.txt); G="${PROJECT:?this project}"/bench/programs/games.js; t="$B/tr/$1-$(tr ' ' '_' <<< "$2")${5:-}"; cd $B/out/long-$1; [ -e "$t.trace" ] && mv "$t.trace" "$t-$(date +%s).trace.old"
ROUNDS=$3 ./app $M/plain.wasm $M/quickjs-alone.wasm $G "$2" > "$t.txt" & p=$!; sleep 1; timeout -k 5 60 xcrun xctrace record --template "$4" ${OPTS:+--recording-options "$OPTS"} --no-prompt --time-limit 4s --output "$t.trace" --attach $p 2>&1 | tail -4 | cut -c1-200; kill $p 2>/dev/null; wait $p 2>/dev/null; echo "$1 done"
