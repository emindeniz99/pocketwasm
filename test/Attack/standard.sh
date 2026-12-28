#!/usr/bin/env bash
# standard.sh [COUNT] [SEED]: smith.sh with another referee: the interpreter that belongs to the standard of WebAssembly, version 2.0, written after its text and slow. COUNT modules for each of four processes, two of them without the optional parts; V8 is asked too, and both have to say the same. Needs cargo, node, and of the system ocaml, dune and menhir (Debian: ocaml ocaml-dune menhir libmenhir-ocaml-dev unzip). Its source comes from the registry of opam.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-2000}"; seed="${2:-1}"; out="$(mktemp -d "$work/standard.XXXX")"
export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
sum=6dae267d47b92ac1d6cb47b34ab4108c4cf7471f35969bf75676a1620a9284cb; fetch https://opam.ocaml.org/cache/sha256/6d/$sum spec-2.0.2.zip $sum
[ -d "$work/standard/spec" ] || { mkdir -p "$work/standard"; unzip -q "$work/spec-2.0.2.zip" "*/interpreter/*" -d "$out/spec"; mv "$out"/spec/*/interpreter "$work/standard/spec"; echo "(lang dune 2.9)" > "$work/standard/dune-project"; }
mkdir -p "$work/standard/standard"; cp "$here"/standard/* "$work/standard/standard/"
dune build --root "$work/standard" ./standard/standard.exe 2>&1 | { grep -v "directory" || true; }
# proven.sh has another one, which stands on what this one builds.
[ "${STANDARD:-}" != build ] || exit 0
kind=plain; [ -z "${REFEREE:-}" ] || kind=first; referee="${REFEREE:-$work/standard/_build/default/standard/standard.exe}"
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
one() {
  "$CARGO_TARGET_DIR/release/smith" $((seed * 10 + $1)) "$count" $2 > "$out/$1.txt"; "$referee" "$out/$1.txt" > "$out/$1.said"
  node --experimental-wasm-exnref --stack-size=3900 "$here/smith.mjs" "$out/$1.txt" > "$out/$1.v8"
  # What the referee says without a reason gets that of V8, when that is one too: then the core has to have the same.
  python3 - "$out/$1.said" "$out/$1.v8" "$out/$1.standard" > "$out/$1.log" <<'P'
import sys
v8 = {l.split("\t")[0]: l for l in open(sys.argv[2])}
traps = {"unreachable", "zero", "overflow", "memory", "table", "call"}
modules = bad = 0
with open(sys.argv[3], "w") as out:
    for a in open(sys.argv[1]):
        b = v8[a.split("\t")[0]]
        if "stack" in b:
            continue
        *head, said = a.rstrip("\n").split("\t")
        x, y = said.split("|"), b.rstrip("\n").split("\t")[3].split("|")
        x = [q if p == "trap" and q in traps else p for p, q in zip(x, y)] + x[len(y):]
        out.write("\t".join(head + ["|".join(x)]) + "\n")
        modules += 1
        if x != y:
            bad += 1
            if bad < 4:
                print("the referee", "|".join(x)[:300], "V8", "|".join(y)[:300], head[0][:200])
print("the referee and V8: %d modules, %d not the same" % (modules, bad))
sys.exit(bad > 0)
P
  (cd "$(dirname "${core[-1]}")" && "${core[@]}" smith "$out/$1.standard") >> "$out/$1.log"
}
ulimit -s 1000000 2>/dev/null || ulimit -s 65536 || true
pids=(); for i in 0 1 2 3; do one $i "$([ $((i % 2)) = 1 ] && [ $kind = plain ] || echo $kind)" & pids+=($!); done
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cut -c1-700 "$out"/*.log; echo "$out"; exit $code
