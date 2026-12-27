#!/usr/bin/env bash
# files.sh: how long a program's work with files takes as IL2CPP code for this computer, by bench/programs/Files.cs.
set -euo pipefail
. "$(dirname "$0")/common.sh"
export ARCH="${ARCH:-x64}" OPT="${OPT:--O3}"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" NONE; "$project/plugins/files/build.sh" "$dll/files.wasm"
printf '%s\n' "$bench/programs/Files.cs" "$project/test/Safety/Build.cs" > "$dll/files.rsp"; app="$(il2cpp files "$dll" "@$dll/files.rsp" Minimal)"
mkdir "$dll/files"; (cd "$app" && ./app "$dll/files" "$dll/files.wasm")
