#!/usr/bin/env bash
# make.sh PROJECT: writes a Unity project with the app that tries the engine on a device: the package, the programs of test/ as they are, all files that they read, and the script that builds it. PROJECT is a new folder.
# ONLY="speed ready-code": the app tries only these parts. The project has all files the same.
# WITH_PYTHON=1: with Python as an engine for scripts, which takes some minutes and 500 MB the first time.
# TINY=1: another app, with the ticks of Tiny and only test/Later in it: what a server can bring to a game that is in the shops.
# TINY=1 ONLY=known-faults: the smallest one, made in seconds: it looks for the faults of others alone. It needs Python, Node and openssl.
# It needs what test/check.sh and test/il2cpp.sh need, and runs where they do. Nothing of Unity is in the project.
set -euo pipefail
case "${1:-}" in ''|-*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../.." && pwd)"; test="$project/test"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"
faults=""; [ -z "${TINY:-}" ] || [ "${ONLY:-}" != known-faults ] || faults=1
[ -n "$faults" ] || "$test/needs.sh" clang wasm-ld ninja llvm-size llvm-strip ld.lld wasm-tools cargo
[ ! -e "$1" ] || { echo "$1 is there already" >&2; exit 1; }
mkdir -p "$1/ProjectSettings" "$1/Assets/Trial/Editor" "$1/Assets/StreamingAssets" "$1/Assets/Resources/trial" "$1/Assets/Resources/events" "$1/Packages" "$cache"; to="$(cd "$1" && pwd)"; work="$(mktemp -d "$cache/trial.XXXX")"
commit="$(git -C "$project" log -1 --format='%h of %cs' 2> /dev/null || echo unknown)"; [ -z "$(git -C "$project" status --porcelain -- "$project" 2> /dev/null)" ] || commit="$commit, with changes"

if [ -n "${TINY:-}" ]; then
  package="$to/Packages/com.emindeniz99.pocketwasm"; "$project/unity/stage.sh" "$package" > /dev/null; "$here/certificate.sh" "$work"
  if [ -n "$faults" ]; then python3 "$here/files.py" faults "$work" "$commit" "$to"; else server="$(FILL=1 "$test/Later/run.sh" | tail -1)"; python3 "$here/files.py" later "$server" "$work" "$commit" "$to"; fi
  mkdir "$to/Assets/Trial/Game"; cp "$test"/Later/*.cs "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs "$project/src/PocketWasm/Checks.cs" "$to/Assets/Trial/Game/"; cp "$here"/{Trial,Later,Faults}.cs "$to/Assets/Trial/"; cp "$here/Editor/TrialBuild.cs" "$to/Assets/Trial/Editor/"
  echo "WASM_TRIAL;$(python3 "$project/unity/parts.py" tiny)" > "$to/Assets/Trial/defines.txt"; python3 "$here/sources.py" only "$to/Assets/Trial"
  echo '{"dependencies": {"com.unity.modules.androidjni": "1.0.0", "com.unity.modules.imgui": "1.0.0", "com.unity.modules.unitywebrequest": "1.0.0"}}' > "$to/Packages/manifest.json"
  echo "$to: $(du -m "$to/Assets/StreamingAssets/trial.pack" | cut -f1) MB of files, engine $commit, with Tiny"; exit
fi
# The package gives a new project the ticks of Tiny, which the app above has too: Unity builds nothing when the fields of a class differ between the editor and the app. With this file it leaves them to defines.txt.
echo "The ticks are those of Assets/Trial/defines.txt." > "$to/ProjectSettings/WebAssembly.txt"

# The files, side by side.
filled() { FILL=1 "$test/$1/run.sh" 2> "$work/$1.log" | tail -1 > "$work/$1" || { echo "test/$1/run.sh:" >&2; tail -5 "$work/$1.log" >&2; return 1; }; }
all=(); for one in Wasi ComponentPrograms Sockets WasiHttp WasiMore Use ComponentConverter; do filled $one & all+=($!); done
python3 "$test/Spec/prepare.py" > /dev/null & all+=($!); python3 "$test/Components/prepare.py" > "$work/Components" & all+=($!)
tools="$project/tools/scripts"; export NODE_NO_WARNINGS=1; [ -d "$tools/node_modules/jz" ] || pnpm --dir "$tools" install --frozen-lockfile >&2
for event in offer daily wheel questions hunt; do node "$tools/build.mjs" "$project/samples/scripts/templates/$event.ts" -o "$to/Assets/Resources/trial/$event.wasm" > /dev/null & all+=($!); done
dotnet build "$project/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary > "$work/tool.log" & all+=($!)
for one in "${all[@]}"; do wait "$one"; done
modules="$("$project/bench/modules.sh")"; wasm-tools parse "$here/stack.wat" -o "$work/stack.wasm"; wasm-tools parse "$here/late.wat" -o "$work/late.wasm"
for one in quickjs lua; do "$project/plugins/guests/build.sh" $one "$work/guests-$one.wasm" >&2; done; mkdir "$work/python"; "$test/Guests/python.sh" "$work/python"
"$here/certificate.sh" "$work"
python3 "$here/files.py" "$work" "$cache" "$modules" "$project" "$commit" "$to"

# The package, with the modules of the official tests as C#, which a game would get from tools/to-csharp. One line in the constructor of Module looks for them, as in tools/to-csharp/test/run.sh.
package="$to/Packages/com.emindeniz99.pocketwasm"; "$project/unity/stage.sh" "$package" > /dev/null
line=$'if (check) new Validator(this, work).Check();\n#endif'
python3 "$project/tools/find_code.py" "$package/Runtime/Module.cs" "$line" "$line"$'\n#if WASM_TRIAL\nAttached.To(this);\n#endif'
# The part ready-code measures what translating takes, and puts code from a file in its place.
cp "$project/bench/programs/ReadyCode.cs" "$package/Runtime/"; python3 "$project/tools/find_code.py" "$package/Runtime/Interpreter.cs" "c.Compile(f);" $'\n#if WASM_TRIAL\nReadyCode.Compile(c, f);\n#else\nc.Compile(f);\n#endif'
dotnet "$project/tools/to-csharp/bin/Release/net10.0/to-csharp.dll" -many "$work/compile" "$work/made" > "$work/made.log"
python3 "$here/sources.py" made "$work/made" "$package/Runtime/Made"
# Unity writes the .meta files of what is new in the package, because it lies in the project.

# The programs of test/, each in a namespace: NAMESPACE FILES...
wrap() { local name="$1"; shift; python3 "$here/sources.py" wrap "$to/Assets/Trial/$name" "$name" "$@"; }
for one in SpecTests SliceTests CompiledTests; do wrap $one "$test/Spec/Program.cs" "$test/Slices.cs" "$test/Safety/Build.cs"; done
wrap ComponentTests "$test"/Components/*.cs; wrap ProgramTests "$test"/ComponentPrograms/*.cs "$test/Wasi/Raw.cs"; wrap MoreTests "$test"/WasiMore/*.cs; wrap ConvertTests "$test"/ComponentConverter/{Program,Values,Known,Programs,Hurt}.cs; wrap SpeedTests "$project/bench/programs/Loads.cs" "$project/bench/programs/Ours.cs"
wrap StartTests "$project"/bench/programs/{Work,Starts}.cs
for one in Wasi:WasiTests Use:UseTests WasiHttp:HttpTests Sockets:SocketTests; do wrap "${one#*:}" "$test/${one%:*}"/*.cs "$test/Safety/Build.cs"; done
mkdir "$to/Assets/Trial/Game"; cp "$project"/plugins/components/host/*.cs "$project/plugins/files/RealFolder.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs "$project"/samples/scripts/host/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$project/src/PocketWasm/Checks.cs" "$to/Assets/Trial/Game/"
cp "$here"/{Trial,Parts,Network,Streams,Events,Engines,Faults}.cs "$to/Assets/Trial/"; cp "$here/Editor/TrialBuild.cs" "$to/Assets/Trial/Editor/"
cp "$project"/samples/scripts/pictures/*.png "$to/Assets/Resources/events/"
echo "WASM_TRIAL;WASM_COMPONENTS;WASM_SOCKETS;WASM_SIGNATURES;WASM_PROPOSALS;WASM_COMPILED;WASM_GUESTS" > "$to/Assets/Trial/defines.txt"
# Without these symbols, as in the editor, nothing of this is there.
python3 "$here/sources.py" only "$to/Assets/Trial"
echo '<linker><assembly fullname="Assembly-CSharp" preserve="all"/></linker>' > "$to/Assets/Trial/link.xml"
python3 - > "$to/Packages/manifest.json" <<'PY'
import json
parts = "androidjni audio imageconversion imgui jsonserialize screencapture unitywebrequest unitywebrequestaudio unitywebrequesttexture".split()
print(json.dumps({"dependencies": {"com.unity.modules." + p: "1.0.0" for p in parts}}, indent=2))
PY
echo "$to: $(du -m "$to/Assets/StreamingAssets/trial.pack" | cut -f1) MB of files, $(find "$to" -name '*.cs' | wc -l | tr -d ' ') sources, engine $commit"
