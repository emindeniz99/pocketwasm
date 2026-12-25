#!/usr/bin/env bash
# build.sh: makes the add-on for Node and prints its path. CORE: the sources of another copy of the core. Needs the SDK of .NET 10 and clang.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(realpath "${CORE:-$here/../../../src/WasmCore}")"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/scripts"
hash="$(cat "$core"/*.cs "$here"/Addon.cs "$here"/addon.csproj | sha256sum | cut -c1-12)"; out="$cache/addon-$hash"
if [ ! -f "$out/addon.node" ]; then
  mkdir -p "$out"
  dotnet publish "$here/addon.csproj" -c Release -r linux-x64 -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out" > "$out/build.txt" || { grep -m 5 error "$out/build.txt" >&2; exit 1; }
  mv "$out/addon.so" "$out/addon.node"
fi
echo "$out/addon.node"
