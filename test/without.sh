#!/usr/bin/env bash
# without.sh: each part of the core that is on or off alone compiles, 72 builds with the compiler of the SDK, which stays in memory between them.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; src="$here/../src"; out="$(mktemp -d "${TMPDIR:-/tmp}/without.XXXX")"
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"; standard="${NUGET_PACKAGES:-$HOME/.nuget/packages}/netstandard.library.ref/2.1.0/ref/netstandard2.1/netstandard.dll"
# The first build of the project brings it.
[ -f "$standard" ] || dotnet restore "$src/PocketWasm" -v q
rules="$(python3 "$here/../unity/parts.py" rules)"
none="$(sed -n 's/^none="\(.*\)"$/\1/p' "$here/check.sh")"
{
  for one in WASM_PROPOSALS WASM_ATOMICS WASM_SWITCHING WASM_BROWSER WASM_SECOND_SWITCH UNITY_ANDROID UNITY_IOS WASM_NO_SAVED_START WASM_PROFILE WASM_COMPILED WASM_NO_VALIDATOR $none; do echo "PocketWasm $one"; done
  # And each alone, with what it needs.
  for one in WASM_NO_VALIDATOR $none; do more=" $none WASM_NO_VALIDATOR "; more="${more/ $one / }"; while read -r part need; do [ "$part" != "$one" ] || more="${more/ $need / }"; done <<< "$rules"; echo "PocketWasm $more"; done
  echo "PocketWasm WASM_ATOMICS WASM_COMPILED WASM_PROFILE WASM_NO_VALIDATOR $none"
  # The main loop of phones with the least and with what adds a case.
  for one in "$none WASM_NO_VALIDATOR" "WASM_ATOMICS WASM_COMPILED WASM_PROFILE WASM_PROPOSALS WASM_SWITCHING"; do echo "PocketWasm WASM_SECOND_SWITCH $one"; done
  # What only a browser has, with all and with the least.
  for one in "" "WASM_COMPILED WASM_ATOMICS WASM_PROPOSALS" "$none"; do echo "PocketWasm WASM_BROWSER UNITY_WEBGL $one"; done
  # The Component Model beside each part. It needs pausing.
  for one in WASM_PROPOSALS WASM_PROFILE WASM_COMPILED WASM_NO_VALIDATOR ${none/WASM_NO_PAUSE /}; do echo "PocketWasm.Components WASM_COMPONENTS $one"; done
  # Classes with [Guest] beside each part. Nothing of them needs one.
  for one in WASM_NO_VALIDATOR WASM_NO_SNAPSHOTS WASM_NO_PAUSE "$none WASM_NO_VALIDATOR"; do echo "PocketWasm.Guests WASM_GUESTS $one"; done
} > "$out/all"
one() { # NUMBER FOLDER TICK...: no part of vectors or of objects stands without the part that it is made of
  local n="$1" folder="$2" more=""; shift 2; case " $* " in *" WASM_NO_SIMD "*) more=";WASM_NO_RELAXED_SIMD" ;; esac; case " $* " in *" WASM_NO_FUNCTION_REFERENCES "*) more+=";WASM_NO_GC" ;; esac
  local files=("$src"/PocketWasm/*.cs); [ "$folder" = PocketWasm ] || files+=("$src/$folder"/*.cs)
  dotnet "$csc" -shared -nologo -noconfig -nostdlib -target:library -langversion:9.0 -warn:4 -warnaserror -nowarn:1701,1702 "-define:NETSTANDARD;NETSTANDARD2_1;$(IFS=';'; echo "$*")$more" "-r:$standard" "-out:$out/$n.dll" "${files[@]}" || { echo "WRONG $folder with $*"; return 1; }
}
export -f one; export src out csc standard
sed "s/ *$//" "$out/all" | nl -ba | xargs -P "$(getconf _NPROCESSORS_ONLN)" -L 1 bash -c 'one "$@"' _ || exit 1
echo "$(wc -l < "$out/all") builds, each part taken out alone and left in alone"
