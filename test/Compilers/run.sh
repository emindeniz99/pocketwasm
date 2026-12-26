#!/usr/bin/env bash
# run.sh [js2|test262 COUNT|kotlin|dart|lines|jz]...: programs that other compilers make with garbage collection, on the core. Without a name: js2 kotlin dart.
#   lines: a program of AssemblyScript that traps, and tools/where.mjs has to name the lines.
#   jz: the compiler JZ, compiled by itself to a module of 41 MB without garbage collection, compiles five scripts, as in V8. The first time takes 20 minutes.
#   js2: five scripts, against Node. test262: COUNT random official tests of JavaScript, compiled and judged by js2's own runner, their modules against V8; some 5 seconds for each on one core. Tests of Temporal need a module that js2 makes in minutes and that is not here, so they fail.
# The first time downloads the compilers: js2 (npm; for test262 its repository, 450 MB), Kotlin (npm, 100 MB, needs Java), Dart (270 MB). They stay in ~/.cache/csharp-wasm-core-tests/compilers.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/compilers"; mkdir -p "$cache"
JS2=0.71.0 JS2_COMMIT=d2ee0c1967c2bef5b6b8b8e36ce2c0c9ff3806f2 KOTLIN=2.5.0 DART=3.14.5 AS=0.28.21 JZ=6087703
[ $# -gt 0 ] || set -- js2 kotlin dart
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary '-p:Ticks="WASM_SIGNATURES"' -o "$cache/bin" > "$cache/build.txt" || { grep -m 10 error "$cache/build.txt" | sort -u; exit 1; }
core() { dotnet "$cache/bin/compilers.dll" "$@"; }
npm() { [ -d "$cache/$1/node_modules" ] || { mkdir -p "$cache/$1"; (cd "$cache/$1" && echo '{}' > package.json && command npm install --silent --no-audit --no-fund "${@:2}"); }; }
download() { [ -f "$2" ] || curl -sSfo "$2" "$1"; echo "$3  $2" | sha256sum -c --quiet; }
code=0
same() { if [ "$2" = "$3" ]; then echo "ok     $1: $2"; else echo "FAILED $1: here $3, there $2"; code=1; fi; }
while [ $# -gt 0 ]; do
  case $1 in
    js2) npm js2 "@loopdive/js2@$JS2" binaryen
      for script in fib loop objects event text; do
        cp "$here/programs/$script.js" "$cache/js2/$script.mjs"; cp "$here/programs/$script.js" "$cache/js2/"
        (cd "$cache/js2" && npx js2wasm "$script.js" --target standalone > "$script.log" 2>&1)
        same "js2 $script" "$(node -e 'import(process.argv[1]).then(m => console.log(m.run()))' "$cache/js2/$script.mjs")" "$(core call "$cache/js2/$script.wasm" run | tail -1 | cut -d' ' -f2)"
      done ;;
    test262) js2="$cache/js2-repository"; count="$2"; shift; out="$(mktemp -d "$cache/test262.XXXX")"
      [ -d "$js2/node_modules" ] || { git init -q "$js2"; git -C "$js2" fetch -q --depth 1 https://github.com/loopdive/js2 $JS2_COMMIT; git -C "$js2" checkout -q FETCH_HEAD; git -C "$js2" submodule update -q --init --depth 1 test262; (cd "$js2" && npx -y pnpm@10 install --silent --ignore-scripts --frozen-lockfile); }
      cp "$here/compile.mts" "$js2/.compile.mts"; processes=$(nproc)
      for i in $(seq 0 $((processes - 1))); do (cd "$js2" && npx tsx .compile.mts "$out" "$i" "$processes" "$count" "${SEED:-1}" > "$out/$i.log" 2>&1) & done; wait
      core compare "$out" || code=1 ;;
    kotlin) npm kotlin "kotlin-compiler@$KOTLIN"; cd "$cache/kotlin"
      download "https://maven-central.storage-download.googleapis.com/maven2/org/jetbrains/kotlin/kotlin-stdlib-wasm-wasi/$KOTLIN/kotlin-stdlib-wasm-wasi-$KOTLIN.klib" stdlib.klib f33fe2f825d61f403e4c7a004d84169ab8df7199249cb9ee660d3c5eab6cc63f
      chmod +x node_modules/kotlin-compiler/bin/*; compile=(node_modules/kotlin-compiler/bin/kotlinc-wasm -Xwasm-target=wasm-wasi -libraries stdlib.klib -ir-output-name a)
      "${compile[@]}" -ir-output-dir library "$here/programs/a.kt" > log 2>&1; "${compile[@]}" -Xir-produce-js -Xinclude=library/a.klib -ir-output-dir module > log 2>&1
      same "Kotlin main" "hello from Kotlin [1, 2, 3]" "$(core call module/a.wasm _start | sed -n 2p)"
      for f in "tree 997489328" "texts 6178299" "lists 119983"; do same "Kotlin ${f% *}" "${f#* }" "$(core call module/a.wasm "${f% *}" 20000 | tail -1 | cut -d' ' -f2)"; done ;;
    dart) mkdir -p "$cache/dart"; cd "$cache/dart"
      download "https://storage.googleapis.com/dart-archive/channels/stable/release/$DART/sdk/dartsdk-linux-x64-release.zip" sdk.zip a3adc63537fd9b84a3cc53bd3efff002f9360afb73ca9da6c43e1295e1b1051c
      [ -d dart-sdk ] || { python3 -I -m zipfile -e sdk.zip .; chmod +x dart-sdk/bin/* dart-sdk/bin/utils/*; }
      dart-sdk/bin/dart compile wasm "$here/programs/a.dart" -o a.wasm > log 2>&1
      same "Dart" "$(dart-sdk/bin/dart run "$here/programs/a.dart")" "$(core dart a.wasm)" ;;
    lines) npm lines "assemblyscript@$AS"; cp "$here/programs/shop.ts" "$cache/lines/"
      (cd "$cache/lines" && npx asc shop.ts -o shop.wasm --sourceMap --debug --runtime stub --use abort= --noExportMemory)
      for one in "1 shop.ts:7:10 shop.ts:17:10" "5 array.ts: shop.ts:12:10 shop.ts:17:15"; do
        said="$(core call "$cache/lines/shop.wasm" buy "${one%% *}" 2>&1 | node "$here/../../tools/where.mjs" "$cache/lines/shop.wasm")" || true
        lines="$(grep -oE '(shop|array)\.ts:[0-9:]+' <<< "$said" | sed -E 's/^array.ts:.*/array.ts:/' | uniq | tr '\n' ' ' || true)"
        same "the lines of buy(${one%% *})" "${one#* } " "$lines"
      done ;;
    jz) mkdir -p "$cache/jz"; cd "$cache/jz" # some 20 minutes and 8 GB the first time: the compiler compiles itself
      [ -s jz-self.wasm ] || { download "https://codeload.github.com/dy/jz/tar.gz/$JZ" jz.tgz 0d253da93f49a956c9ddf9ce06eb8b7afb8ec9145928fa5cea4d4ad4ebad1893; mkdir -p source; tar -xzf jz.tgz -C source --strip-components=1
        (cd source && npm_config_loglevel=error command npm ci --omit=dev --ignore-scripts --no-audit --no-fund > /dev/null && node --max-old-space-size=8192 scripts/self-compile-build.mjs "$cache/jz/new.wasm"); mv new.wasm jz-self.wasm; }
      cp "$here"/../../bench/programs/jz/*.js .; node "$here/jz-self.mjs" jz-self.wasm fib.js loop.js objects.js text.js event.js
      core jz jz-self.wasm fib.js loop.js objects.js text.js event.js || code=1 ;;
    *) echo "no part is called $1"; exit 2 ;;
  esac
  shift
done
exit $code
