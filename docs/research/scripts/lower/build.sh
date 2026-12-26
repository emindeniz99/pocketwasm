# build.sh: app-plain, a core with everything, and app-lowered, one without what tools/lower replaces
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; P="${P:-$here/../../../..}"; . "$P/bench/common.sh"; export OPT="${OPT:--O3}"
small="WASM_LOWERED;WASM_LOWERED_VALUES;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"
for kind in plain lowered; do
  ticks=NONE; [ $kind = plain ] || ticks="$small"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
  csc "$dll" -target:library "-define:$ticks" "-out:$dll/Languages.dll" "$P/src/WasmCore/Checks.cs" "$P"/plugins/languages/{Bridge,Calls,Dart,TeaVm,JsStrings,MoonBit,Numbers}.cs
  main="$here/Race-$kind.cs"; { [ $kind = plain ] || echo '#define WASM_LOWERED'; cat "$here/Race.cs"; } > "$main"
  ln -sfn "$(il2cpp race-$kind "$dll" "$main" Minimal)" "$here/app-$kind"
done
