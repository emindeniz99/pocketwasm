#!/usr/bin/env bash
# formats.sh [time | size | check]: ten ways to pass values between C# and a plugin, as IL2CPP code: programs/Formats.cs with the guests programs/formats.c and programs/formats.
#   time: nanoseconds and bytes of garbage for each kind of call, best of 40 rounds of 500 calls and of three processes. The guest reads every field. Leave the machine alone meanwhile.
#   size: what the C# side of each format adds to a game for ARM64 with -Os, zipped, at both stripping levels, and what its guest is, zipped. The class with [Guest] is not in it: ../unity/Size and docs/sizes.md have that.
#   check: one short run on .NET, whether both sides see the same values.
set -euo pipefail
. "$(dirname "$0")/common.sh"
source="$bench/programs"; out="$BENCH/build/formats"; mkdir -p "$out/guests"; what="${1:-time}"
n=0; for name in wit bytes handles externref; do clang --target=wasm32 -O2 -nostdlib -mbulk-memory -mreference-types -DFORMAT=$n -Wl,--no-entry -Wl,--strip-all "$source/formats.c" -o "$out/guests/$name.wasm"; n=$((n + 1)); done
for name in flatbuffers unchecked protobuf messagepack cbor json; do
  CARGO_TARGET_DIR="$out/target" cargo build -q --locked --manifest-path "$source/formats/Cargo.toml" --release --target wasm32-unknown-unknown --features $name
  cp "$out/target/wasm32-unknown-unknown/release/formats.wasm" "$out/guests/$name.wasm"
done
all="BYTES HANDLES FLATBUFFERS PROTOBUF MESSAGEPACK CBOR JSON"
files=(); for name in wit bytes handles externref flatbuffers unchecked protobuf messagepack cbor json; do files+=("$out/guests/$name.wasm"); done
made() { # DEFINES, level: the folder of the program
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_GUESTS"
  { generator; echo "-define:NONE;$1"; echo "$source/Formats.cs"; } > "$dll/main.rsp"; il2cpp formats "$dll" "@$dll/main.rsp" "$2"
}
case "$what" in
  check) dotnet build "$source/Formats.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out/net" >&2; dotnet "$out/net/Formats.dll" "${files[@]}" ;;
  time)
    "$bench/unity.sh" >&2; app="$(made "$(printf 'WITH_%s;' $all)" Experimental)"
    for _ in 1 2 3; do (cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "${files[@]}"); done | awk '{ if (!($1 in best)) order[++n] = $1; if (!($1 in best) || $2 < best[$1]) best[$1] = $2; bytes[$1] = $3 } END { for (i = 1; i <= n; i++) printf "%-30s %8d ns %6d bytes\n", order[i], best[order[i]], bytes[order[i]] }' ;;
  size)
    "$bench/unity.sh" >&2; export ARCH=arm64 OPT=-Os; "$bench/arm64.sh" >&2
    for level in Experimental Minimal; do
      read -r _ _ zipped0 metadata0 <<< "$(size_of "$(made "" $level)")"
      for one in $all; do read -r _ _ zipped metadata <<< "$(size_of "$(made "WITH_$one" $level)")"; echo "$level $one $((zipped + metadata - zipped0 - metadata0))"; done
    done
    for file in "${files[@]}"; do echo "guest $(basename "$file" .wasm) $(gzip -9c "$file" | wc -c)"; done ;;
esac
