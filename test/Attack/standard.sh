#!/usr/bin/env bash
# standard.sh [COUNT] [SEED]: smith.sh with another referee: the interpreter that belongs to the standard of WebAssembly, version 2.0, written after its text and slow. COUNT modules for each of four processes, two of them without the optional parts; V8 is asked too, and both have to say the same. Needs cargo, node, and of the system ocaml, dune and menhir (Debian: ocaml ocaml-dune menhir libmenhir-ocaml-dev unzip). Its source comes from the registry of opam.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-2000}"; seed="${2:-1}"; out="$(mktemp -d "$work/standard.XXXX")"
export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
sum=6dae267d47b92ac1d6cb47b34ab4108c4cf7471f35969bf75676a1620a9284cb; fetch https://opam.ocaml.org/cache/sha256/6d/$sum spec-2.0.2.zip $sum
[ -d "$work/standard/spec" ] || { mkdir -p "$work/standard"; unzip -q "$work/spec-2.0.2.zip" "*/interpreter/*" -d "$out/spec"; mv "$out"/spec/*/interpreter "$work/standard/spec"; echo "(lang dune 2.9)" > "$work/standard/dune-project"; }
mkdir -p "$work/standard/standard"; cp "$here/standard/dune" "$here/standard/standard.ml" "$work/standard/standard/"
dune build --root "$work/standard" ./standard/standard.exe 2>&1 | { grep -v "directory" || true; }
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
one() {
  "$CARGO_TARGET_DIR/release/smith" $((seed * 10 + $1)) "$count" $2 > "$out/$1.txt"; "$work/standard/_build/default/standard/standard.exe" "$out/$1.txt" > "$out/$1.standard"
  node --experimental-wasm-exnref --stack-size=3900 "$here/smith.mjs" "$out/$1.txt" > "$out/$1.v8"
  (cd "$(dirname "${core[-1]}")" && "${core[@]}" smith "$out/$1.standard") > "$out/$1.log"
  python3 - "$out/$1.standard" "$out/$1.v8" >> "$out/$1.log" <<'P'
import sys
v8 = {l.split("\t")[0]: l for l in open(sys.argv[2])}
both = [(l, v8[l.split("\t")[0]]) for l in open(sys.argv[1])]
other = [(a, b) for a, b in both if a != b and "stack" not in b]
print("the standard and V8: %d modules, %d not the same" % (len(both), len(other)))
for a, b in other[:3]:
    print(a.split("\t")[3][:300], "V8:", b.split("\t")[3][:300], a.split("\t")[0][:200])
sys.exit(bool(other))
P
}
ulimit -s 1000000 2>/dev/null || ulimit -s 65536 || true
pids=(); for i in 0 1 2 3; do one $i "$([ $((i % 2)) = 1 ] || echo plain)" & pids+=($!); done
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cut -c1-700 "$out"/*.log; echo "$out"; exit $code
