#!/usr/bin/env bash
# release.sh VERSION|try OUT: makes all files of a release in the new folder OUT, and uses them as somebody who installs them. It publishes nothing. try: the version of unity/package.json, whatever CHANGELOG.md says.
#   com.emindeniz99.pocketwasm-VERSION.zip   the Unity package, for the folder Packages of a project
#   PocketWasm.VERSION.nupkg, .snupkg        the package for .NET and its symbols
#   quickjs.wasm, quickjs-fast.wasm, lua.wasm, files.wasm   what a .NET program with scripts or files takes beside it
#   SHA256SUMS, and notes.md, the part of CHANGELOG.md
#   upm                                      the Unity package as a folder: the branch and tag that Unity and OpenUPM take
# Needs node with npm and the SDK of .NET 10. ../../.github/workflows/release.yml runs it.
set -euo pipefail
[ $# = 2 ] || { sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../.." && pwd)"; version="$1"; name=com.emindeniz99.pocketwasm
[ ! -e "$2" ] || { echo "$2 is there already"; exit 1; }
has="$(node -p 'require(process.argv[1]).version' "$project/unity/package.json")"
if [ "$version" = try ]; then version="$has"; try=1; else
  try=""; [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "a version is three numbers, such as 0.1.0"; exit 1; }
  [ "$version" = "$has" ] || { echo "unity/package.json has version $has"; exit 1; }
  grep -q "^## $version\b" "$project/CHANGELOG.md" || { echo "CHANGELOG.md has no part ## $version"; exit 1; }
  [ -z "$(git -C "$project" status --porcelain)" ] || { echo "there are changes that no commit has"; exit 1; }
fi
mkdir -p "$2"; out="$(cd "$2" && pwd)"; work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

node "$project/unity/stage.mjs" "$out/upm" "$out/$name-$version.zip"
dotnet pack "$here/nuget/PocketWasm.csproj" -c Release -v q -nologo -p:Version="$version" -o "$out"
cp "$project"/plugins/guests/engines/{quickjs,quickjs-fast,lua}.wasm "$project/plugins/files/files.wasm" "$out/"
awk -v v="${try:+Unreleased}" -v w="$version" '/^## /{on = $2 == (v ? v : w); next} on' "$project/CHANGELOG.md" > "$out/notes.md"
[ -s "$out/notes.md" ] || { echo "no notes for $version"; exit 1; }

# As somebody who installs it: from the package alone, with a class for scripts, which needs the generator in it too.
mkdir "$work/app"; cp "$here/user/Program.cs" "$work/app/"; cp "$here/user/app.csproj.txt" "$work/app/app.csproj"
printf '<configuration><packageSources><clear /><add key="here" value="%s" /></packageSources></configuration>\n' "$out" > "$work/nuget.config"
said="$(cd "$work" && NUGET_PACKAGES="$work/packages" dotnet run --project app -c Release -p:Wants="$version" -- "$out/quickjs.wasm")" || { echo "$said"; echo "WRONG: the package for .NET does not work"; exit 1; }
[ "$said" = "42 $version" ] || { echo "WRONG: the program with the package says: $said"; exit 1; }
# OpenUPM packs the folder with npm.
packed="$(cd "$out/upm" && npm pack --dry-run --json --loglevel=error 2>/dev/null | node -e 'const one = JSON.parse(require("fs").readFileSync(0, "utf8"))[0]; console.log(one.name + " " + one.version + " " + one.files.length)')"
[ "$packed" = "$name $version $(find "$out/upm" -type f | wc -l)" ] || { echo "WRONG: npm packs $packed and not all $(find "$out/upm" -type f | wc -l) files"; exit 1; }

(cd "$out" && sha256sum -- *.zip *.nupkg *.snupkg *.wasm > SHA256SUMS && cat SHA256SUMS)
echo "all files of $version are in $out"
