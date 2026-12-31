#!/usr/bin/env bash
# players.sh OUT [NAME=FOLDER...]: one Unity project, OUT/copies, whose app has this core several times: as it is (one), and with the copies that twice.py makes of the next step (full, sixteen, few, front). It runs the programs of bench/programs/Loads.cs, as ../scripts/in-real-players does, whose files it uses. NAME=FOLDER: instead of these five the cores of other checkouts of this project, such as before=/tmp/old after=. for two commits; NAME in small letters, and then what stands behind -engine.
# With Unity 6000.0 or later:
#   Unity -batchmode -quit -projectPath OUT/copies -executeMethod Builds.Prepare
#   Unity -batchmode -quit -projectPath OUT/copies -buildTarget Android -executeMethod Builds.Android   (iOS: Builds.Ios)
# Start the app by turns with -engine one, full, sixteen, few or front, three times each:
#   adb shell am start -n org.wasmtest.bench/com.unity3d.player.UnityPlayerGameActivity -e unity "'-engine full'"
# Without -engine each start takes the next one. The log has a line BENCH for each program; one file with these lines for each start, then
#   python3 ../scripts/in-real-players/table.py one=A,B,C full=A,B,C ...
# It says so itself when two of them give different results. Needs git, node, .NET 10 and what bench/modules.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; players="$here/../scripts/in-real-players"; project="$(cd "$here/../../.." && pwd)"; mkdir -p "$1"; g="$(cd "$1" && pwd)/copies"; modules="$("$project/bench/modules.sh")"
eight="Op.AddConst,0x28,0x6A,Op.Copy,0x73,Op.BrIfNot,Op.Const,0x2D"; more="Op.Br,Op.AndConst,0x36,Op.BrIf,Op.CopyTwo,Op.ShlConst,Op.ConstHigh,Op.AddShifted"
[ ! -e "$g" ] || { echo "$g is there already" >&2; exit 1; }
mkdir -p "$g/Assets/Bench/Resources" "$g/Assets/Editor" "$g/Packages" "$g/ProjectSettings"
cp "$players/Builds.cs" "$g/Assets/Editor/"; cp "$modules/plain.wasm" "$g/Assets/Bench/Resources/plain.bytes"; cp "$modules/quickjs-alone.wasm" "$g/Assets/Bench/Resources/quickjs.bytes"; cp "$project/bench/programs/games.js" "$g/Assets/Bench/Resources/games.txt"
echo '{"dependencies": {"com.unity.modules.jsonserialize": "1.0.0"}}' > "$g/Packages/manifest.json"; echo BENCH_COPIES > "$g/defines.txt"
shift; declare -A from; names=(); for one in "$@"; do names+=("${one%%=*}"); from[${one%%=*}]="$(cd "${one#*=}" && pwd)"; done; [ $# -gt 0 ] || names=(one full sixteen few front)
for name in "${names[@]}"; do
  work="$(mktemp -d)"; mkdir -p "$work/src" "$g/Assets/Cores/$name"; cp -r "${from[$name]:-$project}/src/PocketWasm" "$work/src/"
  [ -n "${from[$name]:-}" ] || case $name in one) ;; sixteen) python3 "$here/twice.py" "$work" full "$eight,$more" ;; *) python3 "$here/twice.py" "$work" "$name" "$eight" ;; esac
  python3 -I "$players/engine.py" "$project/bench/programs" Ours.cs "$name" "$g/Assets/Bench/$name.cs"
  # Each has a namespace and an assembly of its own, so that all of them fit into one app.
  python3 -I - "$name" "$work/src/PocketWasm" "$g" <<'P'
import re, sys
from pathlib import Path
name, source, g = sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3])
for f in source.glob("*.cs"):
    (g / "Assets/Cores" / name / f.name).write_text(re.sub(r"\bPocketWasm\b", "Core_" + name, f.read_text(encoding="utf-8")), encoding="utf-8")
(g / "Assets/Cores" / name / ("Core_%s.asmdef" % name)).write_text('{"name": "Core_%s"}\n' % name)
f = g / "Assets/Bench" / (name + ".cs")
f.write_text(re.sub(r"\bPocketWasm\b", "Core_" + name, f.read_text()).replace("#if BENCH_COMPILED", "#if BENCH_COPIES"))
P
done
python3 -I - "$players/Bench.cs" "$g/Assets/Bench/Bench.cs" "${names[@]}" <<'P'
import re, sys
text, names = open(sys.argv[1]).read(), sys.argv[3:]
i = text.index("    {\n", text.index("static readonly string[] Engines")); j = text.index("    };\n", i)
text = text[:i] + "    {\n" + "".join('        "%s",\n' % n for n in names) + text[j:]
i = text.index("#if BENCH_COMPILED\n    public static"); j = text.index("#endif\n", i) + 7
text = text[:i] + text[j:].lstrip("\n")
i = text.index("        try\n        {\n") + len("        try\n        {\n"); j = text.index("        }\n        catch", i)
text = text[:i] + "#if BENCH_COPIES\n" + "".join('            if (engine == "%s")\n                Engine_%s.Engine.Main(files);\n' % (n, n) for n in names) + "#endif\n" + text[j:]
open(sys.argv[2], "w").write(text)
P
echo "$g: ${names[*]}"
