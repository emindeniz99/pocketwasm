#!/bin/bash
# run.sh OUT STARTS NAME...: the programs by turns, on the large cores and, with taskpolicy -b, on the small ones
B=$PWD; O=$B/$1; s=$2; shift 2; mkdir -p $O; M=$(tail -1 $B/out/modules.txt); G="${PROJECT:?this project}"/bench/programs/games.js
for core in ${CORES:-large small}; do for r in $(seq $s); do for n in "$@"; do cd $B/out/$n; p=; [ $core = small ] && p="taskpolicy -b"; $p timeout 900 ./app $M/plain.wasm $M/quickjs-alone.wasm $G > $O/$core-$n-$r.txt || echo "$core $n $r: exit $?"; done; echo "$core $r $(date +%T) $(uptime | sed 's/.*averages: //')"; done; done
