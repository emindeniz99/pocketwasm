#!/usr/bin/env bash
# three.sh OLD: the calls of bench/calls.sh in three ways by turns, six times: the engines of the folder OLD, those of today, and those as C#. Prints the middle one of six times and the steps. By turns, because a shared machine has fast and slow minutes, 25% apart.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; bench="$here/../../../../bench"; old="$(realpath "$1")"; work="$(mktemp -d)"; trap 'rm -r "$work"' EXIT
for _ in 1 2 3 4 5 6; do
  ENGINES="$old" "$bench/calls.sh" 2> /dev/null | sed 's/^/old /' >> "$work/all"; "$bench/calls.sh" 2> /dev/null | sed 's/^/today /' >> "$work/all"; COMPILED=99 "$bench/calls.sh" 2> /dev/null | grep ' ns ' | sed 's/^/compiled /' >> "$work/all"
done
sort -k2,3 -k1,1 -k4,4n "$work/all" | awk '{ k = $2 " " $3 " " $1; if (k != was) { if (n) print was, int((t[int((n + 1) / 2)] + t[int(n / 2) + 1]) / 2) " ns", s " steps"; was = k; n = 0 } t[++n] = $4; s = $6 } END { print was, int((t[int((n + 1) / 2)] + t[int(n / 2) + 1]) / 2) " ns", s " steps" }'
