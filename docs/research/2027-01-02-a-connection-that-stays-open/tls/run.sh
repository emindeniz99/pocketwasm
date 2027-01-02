#!/usr/bin/env bash
# run.sh [dotnet | il2cpp]: what TLS costs as WebAssembly. It brings BearSSL 0.6 from bearssl.org into BENCH. WASI_SDK: the folder of wasi-sdk.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"
on="${1:-dotnet}"; bear="$BENCH/build/bearssl-0.6"; work="$(mktemp -d "$BENCH/build/run.XXXX")"; trap 'kill "${server:-}" 2> /dev/null; rm -r "${work:?}"' EXIT
if [ ! -d "$bear" ]; then curl -fsSLo "$work/b.tgz" https://bearssl.org/bearssl-0.6.tar.gz; echo "6705bba1714961b41a728dfc5debbe348d2966c117649392f8c8139efc83ff14  $work/b.tgz" | sha256sum -c --quiet; tar -xzf "$work/b.tgz" -C "$BENCH/build"; fi
# The two roots of its example.
sed -n '/^static const unsigned char TA0_DN/,/^#define TAs_NUM/p' "$bear/samples/client_basic.c" > "$work/anchors.h"
# shellcheck disable=SC2046 # one argument per file
"${WASI_SDK:-$HOME/.wasi-sdk/wasi-sdk-29.0}/bin/clang" -Oz -flto -w -mexec-model=reactor -I"$bear/inc" -I"$bear/src" -I"$work" -DBR_USE_URANDOM=0 -DBR_USE_UNIX_TIME=0 -Wl,--strip-all -o "$work/tls.wasm" "$here/tls.c" $(find "$bear/src" -name '*.c')
echo "tls.wasm: $(wc -c < "$work/tls.wasm") bytes, $(gzip -9c "$work/tls.wasm" | wc -c) with gzip"
cat > "$work/server.mjs" <<'JS'
import { createServer } from "node:tls"; import { readFileSync } from "node:fs";
const [, , from] = process.argv, read = f => readFileSync(`${from}/samples/${f}.pem`, "utf8"), ports = [];
for (const k of ["ec", "rsa"]) await new Promise(r => { const s = createServer({ key: read("key-ee-" + k), cert: read("cert-ee-" + k) + read("cert-ica-" + k), maxVersion: "TLSv1.2" }, c => { c.on("error", () => {}); c.pipe(c); }); s.listen(0, "127.0.0.1", () => { ports.push(s.address().port); r(); }); });
console.log(...ports);
JS
node "$work/server.mjs" "$bear" > "$work/ports" & server=$!
until [ -s "$work/ports" ]; do sleep 0.1; done; read -ra ports < "$work/ports"
if [ "$on" = dotnet ]; then
  echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><LangVersion>9</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><ProjectReference Include=\"$project/src/PocketWasm/PocketWasm.csproj\"/><Compile Include=\"$here/Tls.cs\"/></ItemGroup></Project>" > "$work/run.csproj"
  dotnet build "$work/run.csproj" -c Release -v q -nologo -clp:"NoSummary;ErrorsOnly" -o "$work/bin"; dotnet "$work/bin/run.dll" "$work/tls.wasm" "${ports[@]}"
else
  "$bench/unity.sh" >&2; mkdir "$work/dll"; library "$work/dll" NONE
  app="$(il2cpp tls "$work/dll" "$here/Tls.cs" Minimal)"; code=0; run "$app" "$work/tls.wasm" "${ports[@]}" || code=$?; rm -r "${app:?}"; exit $code
fi
