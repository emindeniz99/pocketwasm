#!/usr/bin/env bash
# mono.sh FOLDER [plug|js|lua|python|crowd|chaos]: run/ with Mono, the runtime of Unity's editor. FOLDER: the modules that run.sh made. Needs what ../mono.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; library=/usr/lib/mono/4.5; out="$(mktemp -d "${TMPDIR:-/tmp}/attack-guests2-mono.XXXX")"; analyzer="$(. "$core/bench/common.sh"; generator)"
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:MONO;WASM_GUESTS;WASM_SIGNATURES" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "$analyzer" "-out:$out/app.exe" "$core"/src/PocketWasm/*.cs "$core"/src/PocketWasm.Guests/*.cs "$here"/run/*.cs "$here/../AttackAround/Tests.cs" "$here/../AttackAround/Cost.cs"
modules="$(cd "$1" && pwd)"; shift; cd "$out"; mono app.exe "$modules" "$here/known.txt" "$@"
