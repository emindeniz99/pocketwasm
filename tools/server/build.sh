#!/usr/bin/env bash
# build.sh OUT: engine.wasm, PocketWasm in one file for a server that is not .NET, and OUT/net, the same as a program of .NET to compare with. It says whether engine.sum has the sum of the file.
# CHECK=1: ends with 1 when it has another one. WRITE=1: writes the new one there. README.md says when.
# GAME=FILE.cs: with your class Game, [Guest("game")], in place of the one of the demo page. Your scripts then find on the server what they find in your game.
# Needs the SDK of .NET 10 on Linux x64. The first time it brings wasi-sdk 29 by its hash, 120 MB, or takes the one in WASI_SDK_PATH, and .NET brings the compiler, 250 MB.
set -euo pipefail
[ $# = 1 ] || { sed -n '2,5s/^# //p' "$0"; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"; work="$(mktemp -d "${TMPDIR:-/tmp}/server.XXXX")"; trap 'rm -r "$work"' EXIT
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
if [ -z "${WASI_SDK_PATH:-}" ]; then
  # The version that the compiler asks for. With another one it does not link.
  cache="${TESTS:-$HOME/.cache/pocketwasm-tests}/server"; name=wasi-sdk-29.0-x86_64-linux; export WASI_SDK_PATH="$cache/$name"
  if [ ! -d "$WASI_SDK_PATH" ]; then
    curl -sSfL --retry 4 -o "$work/sdk.tar.gz" "https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-29/$name.tar.gz"
    echo "87d1d1a2879d139cdc624b968efad3d4a97b8078cdff95e63ac88ecafd1a0171  $work/sdk.tar.gz" | sha256sum -c --quiet
    mkdir -p "$cache"; tar -xzf "$work/sdk.tar.gz" -C "$work"; mv "$work/$name" "$WASI_SDK_PATH"
  fi
fi
publish=(dotnet publish "$here/engine.csproj" -c Release -v q -nologo -clp:NoSummary); [ -z "${GAME:-}" ] || publish+=("-p:Game=$(realpath "$GAME")")
WASM_OBJ="$work/net" "${publish[@]}" -o "$out/net"
# What the library of C wants of WASI is in nothing.c, so the file wants nothing from outside.
"$WASI_SDK_PATH/bin/clang" --target=wasm32-wasip1 -O2 -c "$here/nothing.c" -o "$work/nothing.o"
WASM_OBJ="$work/wasm" "${publish[@]}" -p:For=wasi "-p:Nothing=$work/nothing.o" -o "$work/out"
mv "$work/out/engine.wasm" "$out/engine.wasm"
(cd "$out" && sha256sum engine.wasm > engine.sum); echo "$out/engine.wasm: $(wc -c < "$out/engine.wasm") bytes, sha256 $(cut -d' ' -f1 "$out/engine.sum")"
[ -z "${GAME:-}" ] || exit 0
[ -z "${WRITE:-}" ] || cp "$out/engine.sum" "$here/engine.sum"
cmp -s "$out/engine.sum" "$here/engine.sum" || { echo "engine.sum has another one: the sources or the tools changed since"; [ -z "${CHECK:-}" ] || exit 1; }
