#!/usr/bin/env bash
# where.sh: how much C++ il2cpp writes for Run.cs with our WebSocket, without TLS and with it, by the library that it comes from.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"
export OPT=-Os KEEP=1; work="$(mktemp -d "$BENCH/build/where.XXXX")"; trap 'rm -r "${work:?}"' EXIT
mkdir "$work/dll"; library "$work/dll" NONE
for ticks in "OWN" "OWN;TLS"; do
  { echo "-define:$ticks;SOCKETS;ALL"; for f in Run Sockets WebSockets; do echo "$here/$f.cs"; done; } > "$work/run.rsp"
  out="$(il2cpp where "$work/dll" "@$work/run.rsp" Minimal)"; echo "$ticks"
  for name in mscorlib Generics System Mono.Security System.Core System.Numerics; do printf '%9d %s\n' "$(cat "$out/cpp/$name.cpp" "$out/cpp/${name}__"*.cpp 2> /dev/null | wc -c)" $name; done
  rm -r "${out:?}"
done
