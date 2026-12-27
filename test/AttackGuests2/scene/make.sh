#!/usr/bin/env bash
# make.sh: writes LifeModule.cs from life.wat, so that SceneLife.cs needs no other file in an editor.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../plugins/guests/tools.sh"; file="$(mktemp)"
"$WASM_TOOLS" parse "$here/life.wat" -o "$file"
printf '// Written from life.wat by make.sh.\nstatic class LifeModule\n{\n    public const string Base64 =\n        "%s";\n}\n' "$(base64 -w0 "$file")" > "$here/LifeModule.cs"
