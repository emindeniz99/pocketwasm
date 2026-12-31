#!/usr/bin/env bash
# run.sh: makes the modules of the templates, and tests the limits of EventHost and each template with it. UNITY=FOLDER: Editor/Data of Unity, to compile the parts for Unity too; bench/unity.sh brings one.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$here/../../.."; tools="$project/tools/scripts"; export NODE_NO_WARNINGS=1
[ -d "$tools/node_modules/jz" ] || pnpm --dir "$tools" install --frozen-lockfile >&2
cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/host.XXXX")"; all=()
for f in "$here"/{wants,blocks,chance}.ts "$here"/../templates/*.ts; do node "$tools/build.mjs" "$f" -o "$out/$(basename "$f" .ts).wasm" > /dev/null & all+=($!); done
for one in "${all[@]}"; do wait "$one"; done
cp "$here"/../templates/*.schema.json "$out/"
node -e 'import(process.argv[1] + "/rules.mjs").then(async r => (await import("node:fs")).writeFileSync(process.argv[2], JSON.stringify(r.read((await import("node:fs")).readFileSync(process.argv[1] + "/" + r.from, "utf8")))))' "$(realpath "$here/..")" "$out/rules.json"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/host.dll" "$out"
# A game that shipped with the smallest engine shows the same events.
tiny="$(python3 "$project/unity/parts.py" tiny)"; [ -n "$tiny" ]
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:DefineConstants=\"${tiny//;/%3B}\"" --artifacts-path "$out/work" -o "$out/tiny" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
echo "with Tiny:"; dotnet "$out/tiny/host.dll" "$out"
# The two files for Unity, on a stand-in.
dotnet build "$project/test/UnityEvents" -c Release -v q -nologo -clp:NoSummary -o "$out/events" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/events/events.dll" "$out"
if [ -n "${UNITY:-}" ]; then
  refs=("-r:$UNITY/NetStandard/ref/2.1.0/netstandard.dll"); while read -r dll; do refs+=("-r:$dll"); done < <(find -L "$UNITY/NetStandard/compat/2.1.0/shims" "$UNITY/Managed/UnityEngine" -name '*.dll' ! -name 'UnityEditor*')
  csc() { DOTNET_ROLL_FORWARD=LatestMajor dotnet "$UNITY/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib -target:library -langversion:9.0 -warnaserror+ -nowarn:1701,1702 "${refs[@]}" -define:UNITY_5_3_OR_NEWER "$@"; }
  awk '/^```csharp LiveEvent.cs/ { on = 1; next } /^```/ { on = 0 } on' "$tools/docs/programmer.md" > "$out/LiveEvent.cs"
  awk '/^```csharp LiveEvents.cs/ { on = 1; next } /^```/ { on = 0 } on' "$tools/docs/programmer.md" > "$out/LiveEvents.cs"; [ -s "$out/LiveEvents.cs" ]
  # What a team sends to its support is a method on its page.
  { echo 'using EventSample; sealed class Support {'; awk '/^string Given\(/ { on = 1 } /^```/ { on = 0 } on' "$tools/docs/after-release.md"; echo '}'; } > "$out/Support.cs"; [ "$(wc -l < "$out/Support.cs")" -gt 5 ]
  # The package, and beside it what idea-to-phone.md copies into a project: that sees only what is public.
  for tick in NONE WASM_SIGNATURES; do
  csc -define:$tick -out:"$out/package.dll" "$project"/src/PocketWasm/*.cs "$project/unity/Components/WasmFile.cs"
  csc -define:$tick -out:"$out/game.dll" -r:"$out/package.dll" "$project/src/PocketWasm/Checks.cs" "$tools"/csharp/{Script,JzScript,Utf8}.cs "$here"/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,UnityStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$out"/{LiveEvent,LiveEvents,Support}.cs
  done
  # A game that leaves files of the host away has to change nothing.
  for more in "" Views Blocks Outside Stage; do csc -out:"$out/part.dll" -r:"$out/package.dll" "$project/src/PocketWasm/Checks.cs" "$tools"/csharp/{Script,JzScript,Utf8}.cs "$here/EventHost.cs" ${more:+"$here/Event$more.cs"}; done
  echo "the parts for Unity compile with Unity's own compiler and assemblies"
fi
