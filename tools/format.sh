#!/usr/bin/env bash
# format.sh [-check] [FILE...]: gives all C# of src, plugins, samples, unity, test and tools one form, and that of the proofs with Z3, with CSharpier in the version of .config/dotnet-tools.json. -check: changes nothing, names the files that have another form, and ends with 1 then.
# .editorconfig has the width and the indentation, .csharpierignore the files that a script writes. Needs the SDK of .NET 10, and the network the first time.
set -euo pipefail
how=format; case "${1:-}" in -check) how=check; shift ;; -*) sed -n '2,3s/^# //p' "$0"; exit 2 ;; esac
files=(); for one in "$@"; do files+=("$(realpath "$one")"); done
cd "$(dirname "$0")/.."; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ $# -gt 0 ] || mapfile -d '' files < <(find src plugins samples unity test tools proof/all proof/dump proof/rules proof/trust -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' -not -path '*/node_modules/*' -print0)
dotnet tool restore > /dev/null || { dotnet tool restore; exit 1; }
[ $how = check ] || { dotnet csharpier format "${files[@]}"; exit; }
said="$(dotnet csharpier check "${files[@]}" 2>&1)" && { echo "${#files[@]} files have the form of tools/format.sh"; exit; }
grep -oE '[^ ]+\.cs - .*' <<< "$said" || echo "$said"
echo "run tools/format.sh"; exit 1
