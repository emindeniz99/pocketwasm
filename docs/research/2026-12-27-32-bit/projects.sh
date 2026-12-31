#!/usr/bin/env bash
# projects.sh OUT: two Unity projects, OUT/copies with the 20 programs and OUT/events with the five events and Lua. Each app has this core twice: both, as it is, and once, without the second switch of the main loop (WASM_NO_SECOND_SWITCH).
# For each project, with Unity 6000.0 or later, first -executeMethod Builds.Prepare, then an app for each kind of processor:
#   BENCH_ARCH=ARM64 BENCH_ID=org.wasmtest.bench64 Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod Builds.Android
#   BENCH_ARCH=ARMv7 BENCH_ID=org.wasmtest.bench32 Unity ... the same
# Each build writes PROJECT/bench.apk: move it away before the next. Start the four states by turns with -e unity "'-engine both'" or once. Android 14 shows a notice at the first start of the app for ARMv7, and the game waits until somebody taps OK.
# The lines BENCH of each start go into a file such as three-32-once-1.txt or events-64-both-3.txt, then: python3 table.py FOLDER three events
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; research="$(dirname "$here")"; project="$(cd "$here/../../.." && pwd)"; mkdir -p "${1:?projects.sh OUT}"; out="$(cd "$1" && pwd)"
mkdir -p "$out/once/src"; cp -r "$project/src/PocketWasm" "$out/once/src/"
python3 -I - "$out/once/src/PocketWasm" <<'P'
import sys
from pathlib import Path
for f in Path(sys.argv[1]).glob("*.cs"):
    f.write_text("#define WASM_NO_SECOND_SWITCH\n" + f.read_text(encoding="utf-8"), encoding="utf-8")
P
"$research/2026-12-27-a-second-switch-from-csharp/players.sh" "$out" both="$project" once="$out/once"
python3 -I - "$out/copies/Assets/Editor/Builds.cs" <<'P'
import sys
from pathlib import Path
f = Path(sys.argv[1])
text, begin = f.read_text(), "    public static void Android()\n    {\n"
assert text.count(begin) == 1
f.write_text(text.replace(begin, begin + """        PlayerSettings.Android.targetArchitectures = (AndroidArchitecture)Enum.Parse(typeof(AndroidArchitecture), Environment.GetEnvironmentVariable("BENCH_ARCH"));
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, Environment.GetEnvironmentVariable("BENCH_ID"));
        Debug.Log("BUILD for " + PlayerSettings.Android.targetArchitectures);
"""))
P
modules="$("$research/2026-12-26-is-our-fast-form-right/modules.sh" | tail -1)"; cp -r "$out/copies" "$out/events"
python3 -I "$research/2026-12-27-the-last-round/events.py" "$out/events" "$modules" "$project" both once
echo "$out/copies $out/events"
