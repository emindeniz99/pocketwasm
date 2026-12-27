#!/usr/bin/env bash
# guests.sh [PROCESSES]: what a call from a guest to a class with [Guest] takes, as IL2CPP code: a line for each kind of call with nanoseconds and bytes of garbage. A plugin in C, QuickJS, Lua and Python, and QuickJS with JSON, with handles, and with the typed functions of the .wit file (typed: programs/bridge.c).
# The best of 20 rounds of 500 calls, and of so many processes, 3 without a number. ONLY: a part of the names, such as quickjs. NET=1: on .NET. About a minute after the build. Leave the machine alone meanwhile. ARCH, OPT: as in size.sh; qemu says nothing about time.
set -euo pipefail
. "$(dirname "$0")/common.sh"; . "$project/plugins/guests/tools.sh"; "$bench/unity.sh" >&2
out="$BENCH/build/guests"; mkdir -p "$out"
clang --target=wasm32 -O2 -nostdlib -Wl,--no-entry -Wl,--strip-all "$bench/programs/guests.c" -o "$out/plugin.wasm"
published="$("$bench/modules.sh")/quickjs.wasm"; "$project/plugins/guests/build.sh" quickjs "$published" "$out/quickjs.wasm" >&2; "$project/plugins/guests/build.sh" lua "$out/lua.wasm" >&2; "$project/plugins/guests/build.sh" quickjs "$published" "$out/typed.wasm" "$bench/programs/bridge.c" >&2; "$project/test/Guests/python.sh" "$out"
if [ -n "${NET:-}" ]; then
  dotnet build "$bench/programs/Guests.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out/net" >&2; app=(dotnet "$out/net/Guests.dll")
else
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_GUESTS"; { generator; echo "$bench/programs/Guests.cs"; } > "$dll/main.rsp"
  app=("$(il2cpp guests "$dll" "@$dll/main.rsp" Experimental)/app"); cd "$(dirname "${app[0]}")"
fi
for _ in $(seq "${1:-3}"); do taskset -c "${CPU:-$(($(nproc) - 1))}" "${app[@]}" "$out"/{plugin,quickjs,lua}.wasm "$published" "$out/typed.wasm" ${ONLY:-}; done | awk '{ if (!($1 in best)) order[++n] = $1; if (!($1 in best) || $2 < best[$1]) best[$1] = $2; bytes[$1] = $3 } END { for (i = 1; i <= n; i++) printf "%-22s %8d ns %6d bytes\n", order[i], best[order[i]], bytes[order[i]] }'
