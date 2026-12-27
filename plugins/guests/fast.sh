#!/usr/bin/env bash
# fast.sh [quickjs|lua]: the C# behind the ticks "Fast JavaScript" and "Fast Lua": src/WasmCore.Guests/FastQuickJs.cs and FastLua.cs, of the engine in engines/ and its profile. Run it when build.sh has made another engine, and commit all of it. A new engine gets a new profile first (profile.sh).
# fast.sh -check: writes nothing, and ends with 1 when that C# is not what comes out today.
# SHARE: the functions with so many percent of the steps. bench/shares.sh measures what each share brings and weighs. Needs the SDK of .NET 10.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../.." && pwd)"; tool="$project/tools/to-csharp"; share="${SHARE:-99}"; bad=0
case "${1:-}" in -check) check=1; shift ;; -*) sed -n '2,4s/^# //p' "$0"; exit 2 ;; *) check="" ;; esac
[ $# -gt 0 ] || set -- quickjs lua
work="$(mktemp -d "${TMPDIR:-/tmp}/fast.XXXX")"; trap 'rm -r "$work"' EXIT
dotnet build "$tool" -c Release -v q -nologo -clp:NoSummary -o "$work/tool" > "$work/log" || { grep -m 5 error "$work/log" >&2; exit 1; }
write() { # ENGINE CLASS SYMBOL
  dotnet "$work/tool/to-csharp.dll" "$here/engines/$1.wasm" "$work/$2.cs" -class "$2" -when "$3 && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS" -profile "$here/engines/$1.profile" -share "$share" > "$work/said" 2> "$work/log"
}
for engine in "$@"; do
  case $engine in quickjs) class=FastQuickJs symbol=WASM_FAST_JAVASCRIPT ;; lua) class=FastLua symbol=WASM_FAST_LUA ;; *) echo "no engine $engine" >&2; exit 2 ;; esac
  to="$project/src/WasmCore.Guests/$class.cs"
  if [ -n "$check" ]; then
    write $engine $class $symbol && cmp -s "$work/$class.cs" "$to" || { cat "$work/log"; echo "WRONG src/WasmCore.Guests/$class.cs is not of the engine, the profile and the tools/to-csharp of today: plugins/guests/fast.sh"; bad=1; }
  else
    write $engine $class $symbol || { "$here/profile.sh" "$here/engines/$engine.wasm" "$here/engines/$engine.profile"; write $engine $class $symbol; }
    cp "$work/$class.cs" "$to"; echo "$class.cs: $(head -1 "$work/said")"
  fi
done
exit $bad
