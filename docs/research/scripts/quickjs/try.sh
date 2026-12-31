#!/usr/bin/env bash
# try.sh deep | micro | games | profile GAME [FILE.wasm]: the QuickJS of plugins/guests/engines, or another file, as IL2CPP code for x64.
#   deep     91 ways to go deep. Prints those that do not end well. DEPTH: how many calls the core allows, 8192. Five minutes
#   micro    the steps of single things of the language
#   games    the nine games, the best of TIMES runs, 3, on one core
#   profile  which C functions the steps of one game run in, such as "profile parse", on .NET. The file needs its names: --strip-debug in place of --strip-all in build.sh, and no wasm-opt
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; engines="$here/../engines"; what="${1:?}"; game=""; [ "$what" != profile ] || { game="$2"; shift; }
file="$(realpath "${2:-$project/plugins/guests/engines/quickjs.wasm}")"; work="$(mktemp -d "$BENCH/quickjs.XXXX")"
{ echo -n "const GAMES = "; cat "$bench/programs/games.js" "$engines/driver.js"; } > "$work/games.js"
if [ "$what" = profile ]; then
  mkdir "$work/app"; cp "$project"/src/PocketWasm/*.cs "$engines/Engines.cs" "$work/app/"; cp "$file" "$work/engine.wasm"
  echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><DefineConstants>$(DefineConstants);WASM_PROFILE</DefineConstants></PropertyGroup></Project>' > "$work/app/profile.csproj"
  dotnet build "$work/app" -c Release -v q -nologo -clp:NoSummary -o "$work/app/out" > "$work/log" || { grep -m 5 error "$work/log"; exit 1; }
  { echo -n "const GAMES = "; cat "$bench/programs/games.js"; echo "const one = GAMES['game_$game']; console.log('go'); console.log('$game ' + Math.round((one(one.steps) || 0) * 1000))"; } > "$work/game.js"
  dotnet "$work/app/out/profile.dll" guests-quickjs "$work/engine.wasm" "$work/game.js" > /dev/null; python3 "$here/names.py" "$work/engine.wasm"; exit
fi
"$bench/unity.sh"; library "$work" ""; app="$(OPT=-O3 il2cpp engines "$work" "$engines/Engines.cs" Minimal)"; play() { taskset -c "$(($(nproc) - 1))" "$app/app" guests-quickjs "$file" "$1" 2>&1; }
case "$what" in
  games) for _ in $(seq "${TIMES:-3}"); do play "$work/games.js"; done ;;
  micro) play "$here/micro.js" | sed -n 's/.*steps, thousands: //p' | sed 's/  /\n/g' ;;
  deep) mkdir "$work/deep"; node "$here/deep.mjs" "$work/deep"
    for one in "$work"/deep/*.js; do name="$(basename "$one" .js)"; end="$(timeout 60 "$app/app" guests-quickjs "$file" "$one" 2>&1 | grep -E "Trap|^  $name |ScriptError|rror:" | tail -1 || true)"; [[ "$end" == *"$name "*" 123" ]] || echo "$name: ${end:-longer than a minute}"; done ;;
  *) sed -n '2,6s/^# \?//p' "$0"; exit 2 ;;
esac
