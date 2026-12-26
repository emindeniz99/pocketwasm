#!/usr/bin/env bash
# published.sh: does the core take the .wasm files that people publish? The 83 npm packages of published.txt have 213 of them, 1.6 GB on disk the first time. Prints how many it takes, and for each that it refuses what the file needs beyond WebAssembly 3.0.
# TRANSLATE=1: those with the older exceptions go through Binaryen first. Ends with 1 when it refuses a file that needs nothing more.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; C="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/languages"; N="$C/published"; mkdir -p "$N"
"$here/run.sh" rust > /dev/null; "$here/run.sh" cpp > /dev/null; [ -d "$C/tools/wasm-tools" ] || "$here/run.sh" csharp > /dev/null
export N TOOLS="$C/tools/wasm-tools/wasm-tools-1.264.0-x86_64-linux/wasm-tools" OPT="$C/tools/binaryen/binaryen-version_134.a/bin/wasm-opt"
fetch() {
  local name="${1%@*}" version="${1##*@}" to; to="$N/${1//\//_}"; [ ! -d "$to" ] || return 0
  mkdir -p "$to.part"; curl -sSf --retry 4 "https://registry.npmjs.org/$name/-/${name##*/}-$version.tgz" | tar xz -C "$to.part" --wildcards '*.wasm'; mv "$to.part" "$to"
}
what() { # FILE: what it needs
  takes() { "$TOOLS" validate --features="$1" "$2" > /dev/null 2>&1; }
  if takes wasm3,-threads "$1"; then echo "nothing more	$1"; elif takes wasm3,threads "$1"; then echo "threads	$1"; elif takes wasm3,-threads,legacy-exceptions "$1"; then echo "old exceptions	$1"; elif takes wasm3,threads,legacy-exceptions "$1"; then echo "threads, old exceptions	$1"; else echo "something else	$1"; fi
}
export -f fetch what
xargs -P 8 -I{} bash -c 'fetch {}' < "$here/published.txt"
find "$N" -name '*.wasm' -size +0 | sort | xargs -P 4 -I{} bash -c 'what {}' | sort -t$'\t' -k2 > "$C/published-needs.txt"
cut -f2 "$C/published-needs.txt" | xargs -P 4 -n 40 dotnet "$C/bin/languages.dll" read | sort > "$C/published-read.txt" || true
join -t$'\t' <(awk -F'\t' '{ print $2 "\t" $1 }' "$C/published-needs.txt" | sort) "$C/published-read.txt" > "$C/published.txt"
echo "needs / the core:"; awk -F'\t' '{ print $2 " / " ($3 == "ok" ? "ok" : "refused") }' "$C/published.txt" | sort | uniq -c
if [ -n "${TRANSLATE:-}" ]; then
  mkdir -p "$C/translated"; translate() { timeout 100 "$OPT" -all --disable-compact-imports --translate-to-exnref "$1" -o "$2/$(echo "${1#"$N/"}" | tr / _)"; }; export -f translate
  awk -F'\t' '$2 == "old exceptions" { print $1 }' "$C/published.txt" | xargs -P 4 -I{} bash -c 'translate {} "$0"' "$C/translated"
  dotnet "$C/bin/languages.dll" read "$C/translated"/*.wasm
fi
awk -F'\t' '$2 == "nothing more" && $3 != "ok" { print "FAILED " $1 ": " $3; bad = 1 } END { exit bad }' "$C/published.txt"
