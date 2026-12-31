#!/usr/bin/env bash
# copies.sh NAME=FOLDER...: ten copies of a prefab and the second start of an event, with the component of the package as IL2CPP builds it and unity/Check/UnityStub.cs for Unity. First by the clock on x64 with -O3, then the instructions of the whole program on ARM64 with -Os, counted as in ../2026-12-27-where-an-event-goes. FOLDER: a checkout of this project. The small prefab is the sample Orbit, 711 bytes, and the large one the event "offer", 95 KB.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; modules="$("$here/../2026-12-26-is-our-fast-form-right/modules.sh")"
orbit="$project/unity/Samples/Orbit/Resources/orbit.wasm"; out="$(mktemp -d "$BENCH/counts.XXXX")"; clang -O2 -o "$out/lines" "$here/../2026-12-27-where-an-event-goes/lines.c"
qemu=(setarch -R "$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu")
make() { # NAME FOLDER
  local from dll; from="$(cd "$2" && pwd)"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$from"; library "$dll" "")
  # shellcheck disable=SC2046 # one argument per file
  csc "$dll" -target:library "-out:$dll/UnityEngine.CoreModule.dll" "$from/unity/Check/UnityStub.cs"
  echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$out/friend.cs"
  csc "$dll" -target:library "-out:$dll/PocketWasm.Unity.dll" "$out/friend.cs" $(sources "$from/unity/Components")
  { ! grep -q "public Module Module" "$from/unity/Components/WasmFile.cs" || echo -define:SHARED; printf '%s\n' "$here/Copies.cs" "$bench/programs/Work.cs" "$from"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs; } > "$dll/files.rsp"
  il2cpp "copies-$1" "$dll" "@$dll/files.rsp" Minimal
}
for one in "$@"; do app="$(OPT=-O3 make "${one%%=*}" "${one#*=}")"; echo "${one%%=*}"; (cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$modules" "$orbit" time "${ROUNDS:-200}"); done
export ARCH=arm64 OPT=-Os
for one in "$@"; do name="${one%%=*}"; app="$(make "$name" "${one#*=}")"
  for what in none small large again; do while [ "$(jobs -r | wc -l)" -ge "$(nproc)" ]; do sleep 0.1; done
    (to="$out/$name.$what"; mkfifo "$to.pipe"; "$out/lines" < "$to.pipe" | awk '!/^map/ { n += $2 } END { printf "%d\n", n }' > "$to" & cd "$app" && "${qemu[@]}" -one-insn-per-tb -d exec,nochain -D "$to.pipe" ./app "$modules" "$orbit" once "$what" > "$to.said"; wait) &
  done
done; wait
echo "| ARM64 instructions, thousands | ten small | ten large | event, again |"; echo "|---|---:|---:|---:|"
for one in "$@"; do name="${one%%=*}"; line="| $name |"; for what in small large again; do line+=" $((($(cat "$out/$name.$what") - $(cat "$out/$name.none")) / 1000)) |"; done; echo "$line"; done
