#!/usr/bin/env bash
# run.sh [SEED] [COUNT]: all parts side by side, about two minutes. CORE: the project that is attacked, such as another checkout. COUNT: damaged states for each of four processes. PARTS: only these, such as "loader scripts".
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; bin="$("$here/build.sh")" || exit 1; seed=${1:-1}; count=${2:-25000}; code=0; pids=(); names=(); parts="${PARTS:-loader states scripts files unity host drafts panel examples comp}"
out="$(mktemp -d "$bin/run.XXXX")"; around=(dotnet "$bin/around/bin/around.dll")
start() { names+=("$1"); shift; "$@" > "$out/${names[-1]}.txt" 2>&1 & pids+=($!); }
for part in $parts; do case $part in
  loader) mkdir "$out/kept"; trace=(); if command -v strace > /dev/null; then strace -f -o "$out/trace" -e trace=openat,fsync,fdatasync,unlink "${around[@]}" keep "$out/kept"; trace=("$out/trace"); else echo "NOT TRIED: what reaches the disk, for strace is not here"; fi
    start loader timeout 100 "${around[@]}" loader "$here/known.txt" "$bin/modules" "${trace[@]}" ;;
  states) for i in 1 2 3 4; do start "states$i" timeout 300 "${around[@]}" states "$here/known.txt" "$bin/modules" $((seed * 10 + i)) "$count"; done ;;
  scripts) start nest timeout 100 "${around[@]}" nest "$bin/modules" 512; start scripts timeout 300 "${around[@]}" scripts "$here/known.txt" "$bin/modules" ;;
  files) if [ -f "$bin/modules/files.wasm" ]; then mkdir "$out/files"; trace=(); if command -v strace > /dev/null; then strace -f -o "$out/filestrace" -e trace=openat,pwrite64,fsync,fdatasync "${around[@]}" keepfile "$bin/modules" "$out/files"; trace=("$out/filestrace"); fi
    start files timeout 200 "${around[@]}" files "$here/known.txt" "$bin/modules" "${trace[@]}"; else echo "NOT TRIED: files, for this core has no plugins/wasi"; fi ;;
  host) [ ! -f "$bin/host/bin/host.dll" ] || { mkdir "$out/host"; start host timeout 100 dotnet "$bin/host/bin/host.dll" "$here/known.txt" "$bin/host" "$out/host"; } ;;
  drafts) [ ! -d "$core/tools/scripts/mcp" ] || start drafts env NODE_NO_WARNINGS=1 timeout 300 node "$here/scripts/drafts.mjs" "$here/known.txt" "$core" ;;
  examples) mkdir "$out/examples"; start examples env NODE_NO_WARNINGS=1 timeout 200 node "$here/scripts/examples.mjs" "$here/known.txt" "$core" "$out/examples" ;;
  comp) [ ! -f "$bin/comp/bin/comp.dll" ] || start comp timeout 300 dotnet "$bin/comp/bin/comp.dll" "$here/known.txt" "$bin/components" ;;
  panel) if [ -f "$core/tools/scripts/panel/build.mjs" ]; then
      made="$bin/panel-$(find "$core/src" "$core/samples/scripts" "$core/tools/scripts" -type f -not -path '*/node_modules/*' -not -path '*/bin/*' -not -path '*/obj/*' -print0 | sort -z | xargs -0 sha256sum | sha256sum | cut -c1-10)"
      [ -d "$core/tools/scripts/panel/node_modules" ] || npm ci --prefix "$core/tools/scripts/panel" --ignore-scripts --no-audit --no-fund >&2
      # Made elsewhere and then moved, so a run that is killed leaves no half panel for the next one.
      [ -f "$made/tools.js" ] || { half="$(mktemp -d "$bin/half.XXXX")"; NODE_NO_WARNINGS=1 node "$core/tools/scripts/panel/build.mjs" -o "$half/panel" > /dev/null && mv -T "$half/panel" "$made"; rm -r "$half"; }
      [ -f "$made/tools.js" ] || { echo "FAILED panel: it was not built, the reason stands above"; code=1; continue; }
      start panel timeout 200 node "$here/scripts/panel.mjs" "$here/known.txt" "$made"; fi ;;
  unity) [ ! -f "$bin/unity/bin/unity.dll" ] || { mkdir "$out/unity"; start unity env -C "$out/unity" timeout 100 dotnet "$bin/unity/bin/unity.dll" "$here/known.txt" "$bin/package" "$bin/unity-modules" "$bin/modules"; } ;;
esac; done
for i in "${!pids[@]}"; do wait "${pids[$i]}" || { code=1; echo "FAILED ${names[$i]}"; }; echo "== ${names[$i]}"; cut -c1-400 "$out/${names[$i]}.txt"; done
exit $code
