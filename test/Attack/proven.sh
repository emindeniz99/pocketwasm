#!/usr/bin/env bash
# proven.sh [COUNT] [SEED]: smith.sh with a referee that is proven itself: COUNT modules of WebAssembly 1.0 for each of four processes run in the interpreter of Conrad Watt's "WebAssembly" in the Archive of Formal Proofs, in V8 and in the core. proven/judge.ml says what of it is proven and what is not.
# The first time it brings Isabelle (1.4 GB) and three entries of the archive, checks their proofs, and lets Isabelle write the interpreter as OCaml: 10 minutes, 8 GB. Needs what standard.sh needs, and libzarith-ocaml-dev.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-2000}"; seed="${2:-1}"; at="$work/proven"; mkdir -p "$at/afp"
STANDARD=build "$here/standard.sh"
if [ ! -s "$at/proven.ocaml" ]; then
  date=2026-10-26
  for one in WebAssembly:f33ee23b8cfb4036601be626cb1f3c730b6d8016bbc4fc72e6f2915aa36eb35b Native_Word:e57cf94de7d73593f2b319c38acc0b52aa70925ed91936dd760ab76a7e10f4b3 Word_Lib:39e11c2136077e8187f0b29fcf1c8e4698b0108eabc77ee1389633a80024908b; do
    n="${one%%:*}"; fetch "https://www.isa-afp.org/release/afp-$n-$date.tar.gz" "afp-$n-$date.tar.gz" "${one#*:}"; tar -xzf "$work/afp-$n-$date.tar.gz" -C "$at/afp"
  done
  fetch https://isabelle.in.tum.de/website-Isabelle2026/dist/Isabelle2026_linux.tar.gz isabelle.tgz 858c995b32216b3876bf395c3be843147d1f1eee404bc6c958d7534ee335e48d
  [ -d "$at/Isabelle2026" ] || tar -xzf "$work/isabelle.tgz" -C "$at"
  dirs=(-d "$at/afp/Word_Lib" -d "$at/afp/Native_Word" -d "$at/afp/WebAssembly" -d "$here/proven")
  "$at/Isabelle2026/bin/isabelle" build -b "${dirs[@]}" Proven; "$at/Isabelle2026/bin/isabelle" export "${dirs[@]}" -x "Proven.Proven:code/**" -O "$at/out" Proven
  cp "$at/out/Proven.Proven/code/proven.ocaml" "$at/proven.ocaml"
fi
to="$work/standard/proven"; mkdir -p "$to"; cp "$here/proven/judge.ml" "$here/proven/dune" "$here/standard/common.ml" "$to/"
awk -v before="$here/proven/before.ml" -v after="$here/proven/after.ml" 'BEGIN { while ((getline l < before) > 0) print l } { print } /struct Wasm_Ast\*/ { while ((getline l < after) > 0) print l }' "$at/proven.ocaml" > "$to/proven.ml"
dune build --root "$work/standard" ./proven/judge.exe 2>&1 | { grep -v "directory" || true; }
REFEREE="$work/standard/_build/default/proven/judge.exe" "$here/standard.sh" "$count" "$seed"
