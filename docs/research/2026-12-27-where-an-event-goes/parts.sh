#!/usr/bin/env bash
# parts.sh OUT [NAME=FOLDER...]: where the time of an event goes, as IL2CPP builds it for x64. OUT/NAME.times: the parts by the clock. OUT/NAME.EVENT: what callgrind counts in a run of three days with a new instance, by function; share.py reads it. NAME=FOLDER: checkouts of this project, today=this one without it. OPT: -O3 or -Os. EVENTS: "offer hunt" without it. Needs valgrind and what bench/README.md says.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"; modules="$("$here/../2026-12-26-is-our-fast-form-right/modules.sh")"
mkdir -p "$1"; out="$(cd "$1" && pwd)"; shift; [ $# -gt 0 ] || set -- "today=$project"; export OPT="${OPT:--O3}"
for one in "$@"; do name="${one%%=*}"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  (project="$(cd "${one#*=}" && pwd)"; library "$dll" ""; printf '%s\n' "$here/Parts.cs" "$bench/programs/Work.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs > "$dll/files.rsp"; ! grep -q "bool Prepare" "$project/tools/scripts/csharp/Script.cs" || echo -define:PREPARE >> "$dll/files.rsp")
  app="$(il2cpp "parts-$name" "$dll" "@$dll/files.rsp" Minimal)"; echo "$app" > "$out/$name.app"
  (cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$modules" time "${ROUNDS:-60}") | tee "$out/$name.times"
  for event in ${EVENTS:-offer hunt}; do (cd "$app" && valgrind --tool=callgrind --toggle-collect='Parts_Mark*' --callgrind-out-file="$out/$name.$event" ./app "$modules" once "$event" all) > "$out/$name.$event.log" 2>&1 || { tail -5 "$out/$name.$event.log" >&2; exit 1; }; done
done
