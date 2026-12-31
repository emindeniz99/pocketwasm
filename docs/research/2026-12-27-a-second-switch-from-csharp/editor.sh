#!/usr/bin/env bash
# editor.sh NAME=FOLDER...: the programs of bench/programs/Loads.cs on .NET 10 and on Mono, which stands for Unity's editor. The best of ROUNDS (3) by turns, on one core, and the geometric mean of all against the first one. Needs what test/mono.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; modules="$("$bench/modules.sh")"; out="$(mktemp -d "$BENCH/build/editor.XXXX")"; library=/usr/lib/mono/4.5
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"; net="$(find "$sdk/packs/Microsoft.NETCore.App.Ref" -type d -path '*/ref/net10.0' | sort -V | tail -1)"; names=()
for one in "$@"; do
  name="${one%%=*}"; names+=("$name"); mkdir "$out/$name"; files=("${one#*=}"/src/PocketWasm/*.cs "$bench/programs/Loads.cs" "$bench/programs/Ours.cs")
  dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "-out:$out/$name/mono.exe" "${files[@]}"
  dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 $(printf -- '-r:%s ' "$net"/*.dll) "-out:$out/$name/net.dll" "${files[@]}"
  echo '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true}}}' > "$out/$name/net.runtimeconfig.json"
done
for round in $(seq "${ROUNDS:-3}"); do for name in $(shuf -e "${names[@]}"); do for by in net mono; do
  run=(dotnet "$out/$name/net.dll"); [ $by = net ] || run=(mono "$out/$name/mono.exe")
  taskset -c "${CPU:-$(($(nproc) - 1))}" "${run[@]}" "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$bench/programs/games.js" > "$out/$name/$by.$round"
done; done; done
python3 - "$out" "${names[@]}" <<'P'
import glob, math, sys
out, names = sys.argv[1], sys.argv[2:]
for by, title in ("net", ".NET 10"), ("mono", "Mono"):
    best = {}
    for name in names:
        for file in glob.glob("%s/%s/%s.*[0-9]" % (out, name, by)):
            for line in open(file):
                p = line.split("\t")
                if len(p) > 1:
                    best.setdefault(p[0], {}).setdefault(name, []).append(float(p[1]))
    print("| %s, ms | %s |\n|---|%s" % (title, " | ".join(names), "---:|" * len(names)))
    all_ = {n: 0 for n in names}
    for what, times in best.items():
        first = min(times[names[0]])
        for n in names:
            all_[n] += math.log(min(times[n]) / first) / len(best)
        print("| %s | %s |" % (what, " | ".join("%.4g (%.2f)" % (min(times[n]), min(times[n]) / first) for n in names)))
    print("| **mean** | %s |\n" % " | ".join("**%.3f**" % math.exp(all_[n]) for n in names))
P
