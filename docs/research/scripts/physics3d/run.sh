#!/usr/bin/env bash
# run.sh FOLDER: the race of physics in 3D as IL2CPP code, on one core, best with nothing else running. FOLDER: the modules, as get.sh puts them. BODIES: 50. OPT: -O3. TIMES: 3. KINDS: interpreted compiled. SHARE: 99. Prints lines for each, and the same in Node.
# compiled: the functions with SHARE % of the steps as C# of tools/to-csharp. 100: all of them, which takes long for Rapier and Jolt.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; export OPT="${OPT:--O3}"
from="$(cd "$1" && pwd)"; work="$(mktemp -d "$BENCH/physics.XXXX")"; tool="$project/tools/to-csharp"; dotnet build "$tool" -c Release -v q -nologo -clp:NoSummary > /dev/null
modules="box3d:box3d-plain box3d:box3d-simd rapier:rapier rapier:rapier-simd jolt:jolt"
program() { # NAME TICKS ATTACH: with the files of $work/NAME/src
  mkdir -p "$work/$1/dll" "$work/$1/src"; cp "$project"/src/PocketWasm/*.cs "$work/$1/src/"
  # shellcheck disable=SC2046
  csc "$work/$1/dll" -target:library "-define:$2" "-out:$work/$1/dll/PocketWasm.dll" $(sources "$work/$1/src")
  echo "static class Engine { public static void Attach(PocketWasm.Module m) { $3 } }" > "$work/$1/Attach.cs"
  printf '%s\n' "-define:$2" "$here/Race.cs" "$work/$1/Attach.cs" > "$work/$1/dll/files.rsp"; il2cpp "physics-$1" "$work/$1/dll" "@$work/$1/dll/files.rsp" Minimal
}
race() { for i in $(seq "${TIMES:-3}"); do taskset -c "$(($(nproc) - 1))" "$@"; done; }
for kind in ${KINDS:-interpreted compiled}; do
  if [ "$kind" = interpreted ]; then app="$(program interpreted NONE "")"
    for one in $modules; do echo "== $one, interpreted"; race "$app/app" "${one%:*}" "$from/${one#*:}.wasm" "${BODIES:-50}"; done
    for one in $modules; do echo "== $one, Node"; race node "$here/race.mjs" "${one%:*}" "$from/${one#*:}.wasm" "${BODIES:-50}"; done; continue
  fi
  app="$(program profile WASM_PROFILE "")"
  for one in $modules; do f="${one#*:}"; [[ $f != *simd ]] || continue; class="C${f//-/}"; mkdir -p "$work/$f/src"; how=()
    [ "${SHARE:-99}" = 100 ] || { "$app/app" "${one%:*}" "$from/$f.wasm" "${BODIES:-50}" > /dev/null; how=(-profile "$from/$f.wasm.profile" -share "${SHARE:-99}"); }
    dotnet "$tool/bin/Release/net10.0/to-csharp.dll" "$from/$f.wasm" "$work/$f/src/$class.cs" -class "$class" "${how[@]}"
    done_="$(program "$f" WASM_COMPILED "if (!PocketWasm.$class.Attach(m)) throw new System.Exception(\"not attached\");")"
    echo "== $one, compiled; machine code, metadata, both compressed: $(size_of "$done_") beside $(size_of "$app")"; race "$done_/app" "${one%:*}" "$from/$f.wasm" "${BODIES:-50}"; done
done
