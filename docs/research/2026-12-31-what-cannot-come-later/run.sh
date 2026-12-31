#!/usr/bin/env bash
# run.sh OUT: what an app of today lacks, on .NET. With ARM=FOLDER, a .NET runtime for ARM64, and QEMU=PROGRAM with its ROOT the last part again in that emulator. Needs the SDK of .NET 10 and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${1:?run.sh OUT}"; mkdir -p "$out/files"; cp "$here"/../../../plugins/guests/engines/{lua,quickjs}.wasm "$out/files"
make() { wasm-tools parse -o "$out/files/$1.wasm" -; }
make chance <<< '(module (import "app" "random" (func $r (param i32 i32))) (import "app" "time" (func $t (param i32) (result i64))) (memory 1)
  (func (export "random") (result i32) i32.const 0 i32.const 4 call $r i32.const 0 i32.load) (func (export "time") (result i64) i32.const 1 call $t))'
make zone <<< '(module (import "guest" "zone" (func $z (param i64) (result i32))) (func (export "zone") (result i32) i64.const 0 call $z))'
make large <<< '(module (memory 96))'
make nan <<< '(module (func $n (param f64) (result f64) local.get 0 local.get 0 f64.div) (func (export "bits") (param f64) (result i64) local.get 0 call $n i64.reinterpret_f64)
  (func (export "clean") (param f64) (result i64) (local $x f64) local.get 0 call $n local.tee $x f64.const nan local.get $x local.get $x f64.eq select i64.reinterpret_f64))'
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" "-p:BaseIntermediateOutputPath=$out/obj/" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
TZ=America/New_York dotnet "$out/bin/gaps.dll" "$out/files"
[ -z "${ARM:-}" ] || env DOTNET_EnableWriteXorExecute=0 DOTNET_TieredCompilation=0 DOTNET_GCHeapHardLimit=0x20000000 "$QEMU" -L "$ROOT/aarch64-linux-gnu" -E "LD_LIBRARY_PATH=$ROOT/aarch64-linux-gnu/lib" "$ARM/dotnet" "$out/bin/gaps.dll" "$out/files" nan
