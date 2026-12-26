#!/usr/bin/env bash
# run.sh [net mono x64 arm64 net-arm64]: do all devices give the same bits? Runs Program.cs on .NET, on Mono, and as IL2CPP code for x64 and for ARM64 in an emulator, and compares. Without a name: net mono, and x64 arm64 where bench/unity.sh has been. net-arm64: .NET for ARM64 in the emulator.
# Ends with 1 when something other than the bits of a NaN differs, or with STRICT=1 also then. Known today: a NaN has other bits, docs/research/2026-12-26-same-bits.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; C="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$C"; out="$(mktemp -d "$C/same.XXXX")"
files=(); for one in rust c cpp ocaml kotlin zig; do [ ! -f "$C/languages/out/$one.wasm" ] || files+=("$C/languages/out/$one.wasm"); done
[ $# -gt 0 ] || { set -- net; command -v mono > /dev/null && set -- "$@" mono; [ ! -f "${BENCH:-$HOME/.cache/csharp-wasm-core-bench}/unity/complete" ] || set -- "$@" x64 arm64; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/net" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
unity() { # x64 or arm64
  export ARCH=$1 OPT="${OPT:--O3}"; . "$here/../../bench/common.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh" >&2
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "${TICKS:-WASM_SIGNATURES}"; { echo "-define:WASM_SIGNATURES"; sources "$here"; echo "$here/../Safety/Build.cs"; } > "$dll/same.rsp"
  run "$(il2cpp test-same "$dll" "@$dll/same.rsp" Experimental)" "${files[@]}"
}
one() {
  case $1 in
    net) dotnet "$out/net/same.dll" "${files[@]}" ;;
    mono) library=/usr/lib/mono/4.5; csc="$(find "$(dirname "$(realpath "$(command -v dotnet)")")/sdk" -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
      dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:WASM_SIGNATURES;${TICKS:-}" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "-out:$out/app.exe" "$here"/../../src/WasmCore/*.cs "$here"/*.cs "$here/../Safety/Build.cs" >&2; mono "$out/app.exe" "${files[@]}" ;;
    x64 | arm64) unity "$1" ;;
    net-arm64) . "$here/../../bench/common.sh"; "$bench/arm64.sh" >&2; version=10.0.16; from="$C/dotnet-arm64-$version"; root="$BENCH/arm64/usr"
      [ -x "$from/dotnet" ] || { mkdir -p "$from"; curl -sSf "https://builds.dotnet.microsoft.com/dotnet/Runtime/$version/dotnet-runtime-$version-linux-arm64.tar.gz" | tar xz -C "$from"; }
      # The emulator dies when .NET compiles a second time or makes its code read-only.
      env DOTNET_EnableWriteXorExecute=0 DOTNET_TieredCompilation=0 DOTNET_GCHeapHardLimit=0x20000000 "$root/bin/qemu-aarch64" -L "$root/aarch64-linux-gnu" -E "LD_LIBRARY_PATH=$root/aarch64-linux-gnu/lib" "$from/dotnet" "$out/net/same.dll" "${files[@]}" ;;
  esac
}
for name in "$@"; do one "$name" > "$out/$name.txt" & done; wait
python3 -I - "${STRICT:-}" "$out" "$@" <<'PY'
import sys
strict, folder, names = sys.argv[1], sys.argv[2], sys.argv[3:]
said = {n: {l.split()[0]: l.split()[1:] for l in open(f"{folder}/{n}.txt")} for n in names}
first, bad = said[names[0]], len(said[names[0]]) < 100
print(f"{names[0]}: {len(first)} instructions and programs")
for n in names[1:]:
    nan = [k for k in first if said[n].get(k, [0, 0])[0] != first[k][0]]
    more = [k for k in first if said[n].get(k, [0, 0])[1] != first[k][1]]
    bad = bad or bool(more) or bool(strict and nan)
    print(f"{n}: {len(nan)} have other bits in a NaN{', ' if nan else ''}{' '.join(nan[:12])}{' ...' if len(nan) > 12 else ''}; anything else: {' '.join(more) or 'nothing'}")
sys.exit(bad)
PY
