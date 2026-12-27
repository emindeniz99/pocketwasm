#!/usr/bin/env bash
# arm.sh NAME=FOLDER...: the ARM64 instructions of an event in the whole program, by who runs them, and not only those of the main loop: qemu writes a line for each, and lines.c counts them by address. The start of the program and one run before are taken off. FOLDER: a checkout of this project. OPT: -O3 or -Os. EVENT: offer without it. PHONES=1: with the loop that phones have.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; modules="$("$here/../2026-12-26-is-our-fast-form-right/modules.sh")"
export ARCH=arm64 OPT="${OPT:--Os}"; [ $# -gt 0 ] || set -- "today=$project"
qemu=(setarch -R "$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu"); out="$(mktemp -d "$BENCH/counts.XXXX")"; clang -O2 -o "$out/lines" "$here/lines.c"
for one in "$@"; do name="${one%%=*}"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  (project="$(cd "${one#*=}" && pwd)"; library "$dll" "${PHONES:+WASM_SECOND_SWITCH}"; printf '%s\n' "$here/Parts.cs" "$bench/programs/Work.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs > "$dll/files.rsp")
  app="$(KEEP=1 il2cpp "arm-$name" "$dll" "@$dll/files.rsp" Minimal)"; llvm-nm -n "$app/app" > "$out/$name.names"
  for what in none open all first; do while [ "$(jobs -r | wc -l)" -ge "$(nproc)" ]; do sleep 0.1; done
    (to="$out/$name.$what"; mkfifo "$to.pipe"; "$out/lines" < "$to.pipe" > "$to" & cd "$app" && "${qemu[@]}" -one-insn-per-tb -d exec,nochain,page -D "$to.pipe" ./app "$modules" once "${EVENT:-offer}" $what > "$to.said"; wait) &
  done
done; wait
python3 "$here/arm.py" "$out" "${@%%=*}"
