#!/usr/bin/env bash
# tocsharp.sh FOLDER: a program in which each module of a folder (*.wasm) runs as the C# that tools/to-csharp writes, and prints the folder of the program. CORE: another checkout. HALF=SEED: only half of the functions. HOW=il2cpp: with il2cpp instead of .NET.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/common.sh"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
modules="$(realpath "$1")"; CORE="$(cd "${CORE:-$here/../..}" && pwd)"; tool="$CORE/tools/to-csharp"; made="$(mktemp -d "$work/made.XXXX")"
(flock 9; dotnet build "$tool" -c Release -v q -nologo -clp:NoSummary > "$made/tool.txt" || { grep -m 5 error "$made/tool.txt" >&2; exit 1; }) 9> "$work/tocsharp.lock"
mkdir "$made/src"; cp "$CORE"/src/WasmCore/*.cs "$made/src/"
python3 - "$made/src/Module.cs" <<'PY'
import sys
text, mark = open(sys.argv[1]).read(), "\t\t\t\tif (check) new Validator(this, work).Check();\n#endif\n"
assert text.count(mark) == 1
open(sys.argv[1], "w").write(text.replace(mark, mark + "\t\t\t\tAttached.To(this);\n"))
PY
dotnet "$tool/bin/Release/net10.0/to-csharp.dll" -many "$modules" "$made/src/made" "${HALF:-0}" >&2
export SRC="$made/src" TICKS="WASM_COMPILED${TICKS:+;$TICKS}"; if [ "${HOW:-net}" = net ]; then "$here/build.sh"; else "$here/il2cpp.sh"; fi
