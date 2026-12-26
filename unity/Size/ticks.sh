#!/usr/bin/env bash
# ticks.sh [SYMBOL..]: what the package adds to a game, and what each tick of Project Settings > WebAssembly adds or saves, for ARM64 with Android's -Os at the stripping levels Minimal and High: bytes of machine code and
# metadata, each zipped, of Program.cs. Writes them into ../Editor/WasmSizes.cs, where the page has them from, and into the table of README.md beside it. With symbols (FULL, TINY, WASM_NO_SIMD ..): only those, and the other numbers stay.
# C# of UnityEngine is in it, Unity's own C++ is not. What it needs and where it writes: ../../bench/README.md. About 40 minutes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; export OPT=-Os ARCH=arm64
player="$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed"; list="$here/../Editor/WasmSizes.cs"; page="$here/README.md"
work="$(mktemp -d "$BENCH/build/ticks.XXXX")"; "$here/../stage.sh" "$work/package" > /dev/null
mapfile -t parts < <(python3 "$here/../parts.py" all)
tiny="$(python3 "$here/../parts.py" tiny)"
needs() { python3 "$here/../parts.py" needs "$1"; } # the parts that go with this one, as on the page
bytes() { # NONE, NO_WEB (the game without a use of the network), FULL, TINY or a symbol, and the level: the download
  local dll="$work/$1" ticks="$1"; case "$1" in FULL) ticks=NONE;; TINY) ticks="$tiny";; WASM_NO_ASYNC) ticks="WASM_COMPONENTS;$1";; WASM_LOWERED) ticks="$tiny;$1";; WASM_LOWERED_VALUES) ticks="$tiny;WASM_LOWERED;$1";; WASM_NO_*) ticks="$1$(needs "$1")";; esac
  if [ ! -d "$dll" ]; then
    mkdir -p "$dll/engine"; cp "$player"/UnityEngine*.dll "$dll/engine/"
    if [[ "$1" != NO* ]]; then TICKS="$ticks" KINDS=player "$here/../unity-csc.sh" "$UNITY" "$work/package" "$work/csc-$1" > /dev/null; cp "$work/csc-$1"/player/WasmCore*.dll "$dll/"; fi
    { if [[ "$1" = NO* ]]; then echo "-define:$1"; else echo "-define:WASM;$ticks"; fi; echo "$here/Program.cs"; } > "$work/$1.rsp"
  fi
  size_of "$(il2cpp "ticks-$1" "$dll" "@$work/$1.rsp" "$2")" | awk '{ print $3 + $4 }'
}
[ $# -gt 0 ] || { set -- FULL TINY "${parts[@]}" WEB; sed -i '/case "/d' "$list"; }
declare -A none full; for level in Experimental Minimal; do none[$level]="$(bytes NONE $level)"; full[$level]="$(bytes FULL $level)"; done
for one in "$@"; do
  n=(); for level in Experimental Minimal; do
    [ "$one" != WEB ] || { n+=($((${none[$level]} - $(bytes NO_WEB $level)))); continue; }
    with=$(bytes "$one" $level); case "$one" in FULL | TINY) n+=($((with - ${none[$level]})));; WASM_NO_ASYNC) n+=($(($(bytes WASM_COMPONENTS $level) - with)));; WASM_LOWERED) n+=($((with - $(bytes TINY $level))));; WASM_LOWERED_VALUES) n+=($((with - $(bytes WASM_LOWERED $level))));; *) n+=($((with > ${full[$level]} ? with - ${full[$level]} : ${full[$level]} - with)));; esac
  done
  echo "$one: High ${n[0]}, Minimal ${n[1]}"
  line="                case \"$one\": return isHigh ? ${n[0]} : ${n[1]};"
  if grep -q "case \"$one\"" "$list"; then sed -i "s|.*case \"$one\".*|$line|" "$list"; else sed -i "s|^                default: return -1;|$line\n&|" "$list"; fi
done
python3 -I - "$list" "$here/../Editor/WasmSettings.cs" "$page" <<'P'
import re, sys
sizes = {m[0]: m[1:] for m in re.findall(r'case "(\w+)": return isHigh \? (-?\d+) : (-?\d+)', open(sys.argv[1], encoding="utf-8").read())}
names = [("**Full**, which a new project has", "FULL"), ("**Tiny**", "TINY")] + re.findall(r'Name = "([^"]+)",\s*Symbol = "(\w+)"', open(sys.argv[2], encoding="utf-8").read()) + [("`UnityWebRequest`, for a game that does not use it yet", "WEB")]
rows = "".join("| %s | %.1f | %.1f |\n" % (name, int(sizes[s][1]) / 1000, int(sizes[s][0]) / 1000) for name, s in names if s in sizes)
text = open(sys.argv[3], encoding="utf-8").read()
head = "| Part | Minimal | High |\n|---|---:|---:|\n"
start = text.index(head) + len(head)
end = re.compile(r"(\|.*\n)*").match(text, start).end()
open(sys.argv[3], "w", encoding="utf-8", newline="\n").write(text[:start] + rows + text[end:])
P
