#!/usr/bin/env bash
# run.sh: the plugin for WASI with the official tests, and the file system and the C# functions below it. CUT="SEED ROUNDS": only what Device.cs does, longer. FEW=1: as the app of unity/Trial, with a twentieth of the random rounds. FILL=1: only fills a folder, and prints the arguments of the program.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"
tests="$(python3 "$here/prepare.py")"; out="$(mktemp -d "$cache/wasi.XXXX")"; mkdir "$out/files"
"$here/../../plugins/wasi/build.sh" "$out/wasi.wasm"; "$here/../../plugins/files/build.sh" "$out/files.wasm"; FLAGS="-DCUT -I$here" "$here/../../plugins/files/build.sh" "$out/files.cut"
files="$here/../../plugins/files"; cmp "$out/files.wasm" "$files/files.wasm" || { echo "WRONG plugins/files/files.wasm is not what files.c gives with this clang: plugins/files/build.sh plugins/files/files.wasm, and its SHA-256 into the README"; exit 1; }
grep -q "$(sha256sum < "$files/files.wasm" | cut -c1-64)" "$files/README.md" || { echo "WRONG plugins/files/README.md has another SHA-256"; exit 1; }
arguments=("$tests" "$out/wasi.wasm" "$out/files" "$out/files.wasm" -known "$here/known.txt")
[ -z "${FEW:-}" ] || arguments+=(-few)
[ -z "${FILL:-}" ] || { echo "${arguments[*]}"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
# With its switch RealFolder.cs has to compile too.
{ echo '#define NO_LISTS'; cat "$files/RealFolder.cs"; } > "$out/RealFolder.cs"; dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Real=$out/RealFolder.cs" -o "$out/less" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
[ -z "${CUT:-}" ] || { dotnet "$out/program/wasi.dll" "${arguments[@]:0:4}" cuts $CUT; exit; }
"$here/small.sh" "$here/../memory.sh" "$out/files" dotnet "$out/program/wasi.dll" "${arguments[@]}"
