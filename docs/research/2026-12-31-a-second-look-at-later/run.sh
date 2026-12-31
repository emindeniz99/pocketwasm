#!/usr/bin/env bash
# run.sh OUT: does a module hear that the app goes to the background? On .NET with the stand-in for Unity. Needs the SDK of .NET 10 and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${1:?run.sh OUT}"; mkdir -p "$out"
wasm-tools parse -o "$out/sleeps.wasm" - <<'M'
(module (global $slept (mut i32) (i32.const 0)) (global $frames (mut i32) (i32.const 0))
  (func $work (local $i i32) (loop $more (br_if $more (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 3000000)))))
  (func (export "frame") call $work (global.set $frames (i32.add (global.get $frames) (i32.const 1))))
  (func (export "long") call $work)
  (func (export "sleeps") (param i32) (global.set $slept (i32.add (global.get $slept) (i32.const 1))))
  (func (export "slept") (result i32) global.get $slept)
  (func (export "frames") (result i32) global.get $frames))
M
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" "-p:BaseIntermediateOutputPath=$out/obj/" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/bin/sleep.dll" "$out/sleeps.wasm"
