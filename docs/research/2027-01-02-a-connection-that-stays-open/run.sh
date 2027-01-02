#!/usr/bin/env bash
# run.sh WAY [dotnet | il2cpp]: Run.cs with the WebSocket of WAY, CLIENT or OWN, against server.mjs. With both also TLS, with a certificate that this script makes and .NET gets told to trust.
# SOCKETS=LIBC: the sockets of Libc.cs in the place of Sockets.cs. It needs what bench/README.md says, node and openssl. What it builds lies in BENCH.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"
way="$1" on="${2:-dotnet}"; work="$(mktemp -d "$BENCH/build/run.XXXX")"; trap 'kill "${server:-}" 2> /dev/null; rm -r "${work:?}"' EXIT
wasm-tools parse "$here/door.wat" -o "$work/door.wasm"
openssl req -x509 -newkey rsa:2048 -nodes -days 30 -subj /CN=localhost -addext subjectAltName=DNS:localhost -keyout "$work/key.pem" -out "$work/cert.pem" 2> /dev/null
KEY="$work/key.pem" CERT="$work/cert.pem" node "$here/server.mjs" > "$work/ports" & server=$!
until [ -s "$work/ports" ]; do sleep 0.1; done; read -ra ports < "$work/ports"
ticks="${SOCKETS:-SOCKETS;ALL};$way;TLS"
if [ "$on" = dotnet ]; then
  { echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><LangVersion>9</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>${ticks}</DefineConstants></PropertyGroup><ItemGroup><ProjectReference Include=\"$project/src/PocketWasm/PocketWasm.csproj\"/>"
    for f in Run Sockets Libc WebSockets; do echo "<Compile Include=\"$here/$f.cs\"/>"; done; echo "</ItemGroup></Project>"; } > "$work/run.csproj"
  dotnet build "$work/run.csproj" -c Release -v q -nologo -clp:"NoSummary;ErrorsOnly" -o "$work/bin"
  SSL_CERT_FILE="$work/cert.pem" dotnet "$work/bin/run.dll" "$work/door.wasm" "${ports[@]}"
else
  "$bench/unity.sh" >&2; mkdir "$work/dll"; library "$work/dll" "${TICKS:-NONE}"
  { echo "-define:$ticks"; for f in Run Sockets Libc WebSockets; do echo "$here/$f.cs"; done; } > "$work/run.rsp"
  app="$(il2cpp connections "$work/dll" "@$work/run.rsp" "${LEVEL:-Minimal}")"
  code=0; run "$app" "$work/door.wasm" "${ports[@]}" || code=$?; rm -r "${app:?}"; exit $code
fi
