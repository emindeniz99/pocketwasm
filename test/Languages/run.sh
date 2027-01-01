#!/usr/bin/env bash
# run.sh [NAME...]: one program, programs/words.*, in many languages, built with the newest release of each tool on 2026-12-26 and run on the core. Without a name: the quick ones, a minute when the tools are there and 900 MB of downloads the first time.
#   quick: rust c cpp zig tinygo assemblyscript moonbit grain dart jz javy quickjs lua, and go when it is installed.
#   others: emscripten (1.6 GB) kotlin teavm (Maven) scala ocaml (opam builds OCaml, 10 minutes) swift (5 GB) python ruby php csharp (a component: only read). all: each of them.
#   plugins [NAME...]: plugins/plugin.* in kotlin java dart ocaml moonbit, a function that a game calls, as docs/languages.md shows it: from the source to the call, on the whole core, and through tools/lower on the smallest one.
#   libraries: modules of -shared that a running program takes in.
#   again: runs everything that is built.
#   table: of what is built, the size, the parts of the core and the imports. wasmtime: the same files there. known: the small modules of known.txt. hostile: the functions of plugins/languages, called with anything, and their texts of numbers against V8's.
# Needs what test/check.sh needs. Everything stays in ~/.cache/pocketwasm-tests/languages.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."; C="${TESTS:-$HOME/.cache/pocketwasm-tests}/languages"; T="$C/tools"; O="$C/out"; K="$C/work"; W="$here/programs"; L="$C/logs"
mkdir -p "$C/dl" "$T" "$O" "$K" "$L"; GH=https://github.com; CENTRAL=https://maven-central.storage-download.googleapis.com/maven2
quick="rust c cpp zig tinygo assemblyscript moonbit grain dart jz javy quickjs lua"; if command -v go > /dev/null; then quick="$quick go"; fi
slow="emscripten kotlin teavm scala ocaml swift python ruby php csharp"

# get NAME URL SHA256: a tool, unpacked in tools/NAME.
get() {
  local file="$C/dl/$1-$(basename "$2")"
  [ ! -d "$T/$1/.done-$3" ] || return 0
  # One at a time, also with plugins/guests/tools.sh, which brings some of the same ones.
  (
    flock 9; [ ! -d "$T/$1/.done-$3" ] || exit 0
    [ -s "$file" ] || { curl -sSfL --retry 4 -o "$file.part" "$2"; mv "$file.part" "$file"; }
    echo "$3  $file" | sha256sum -c --quiet
    mkdir -p "$T/$1"
    case $file in
      *.tar.* | *.tgz) tar -xf "$file" -C "$T/$1" ;;
      *.zip) python3 -I -m zipfile -e "$file" "$T/$1" ;;
      *.gz) gzip -dc "$file" > "$T/$1/$1"; chmod +x "$T/$1/$1" ;;
      *) cp "$file" "$T/$1/$1"; chmod +x "$T/$1/$1" ;;
    esac
    mkdir "$T/$1/.done-$3"
  ) 9> "$file.lock"
}
# In a folder beside it first, so that what is there is whole.
npm_get() {
  [ ! -d "$T/$1/node_modules" ] || return 0
  (
    flock 9; [ ! -d "$T/$1/node_modules" ] || exit 0
    rm -rf "$T/$1.part"; mkdir -p "$T/$1" "$T/$1.part"; cd "$T/$1.part"; echo '{}' > package.json; npm install --silent --no-audit --no-fund "${@:2}"
    mv package*.json "$T/$1/"; mv node_modules "$T/$1/"; rmdir "$T/$1.part"
  ) 9> "$C/dl/$1.lock"
}
wasi_sdk() { get wasi-sdk $GH/WebAssembly/wasi-sdk/releases/download/wasi-sdk-35/wasi-sdk-35.0-x86_64-linux.tar.gz 92848e3c1e3ba924d88489232ab916af7e7ff143ae9dd5f0e437ee0ba4e88d72; WASI="$T/wasi-sdk/wasi-sdk-35.0-x86_64-linux"; }
binaryen() { get binaryen $GH/WebAssembly/binaryen/releases/download/version_134.a/binaryen-version_134.a-x86_64-linux.tar.gz 1d36402f83ccef82f7d53ed5cc4a1f55b73b4e9e141e469397cdcdc33d46f6dd; BINARYEN="$T/binaryen/binaryen-version_134.a/bin"; }
wasm_tools() { get wasm-tools $GH/bytecodealliance/wasm-tools/releases/download/v1.264.0/wasm-tools-1.264.0-x86_64-linux.tar.gz cd8f0476b2cf39b5ea938b1617cfd26b288323049ba623db111b49da718fd4a1; WASM_TOOLS="$T/wasm-tools/wasm-tools-1.264.0-x86_64-linux/wasm-tools"; }
# The exceptions of 3.0 and not the older ones, which clang still makes by itself.
new=(-mllvm -wasm-use-legacy-eh=false)

# core ARGUMENTS...: our program. What stands in the log around it tells a module that runs wrong from a tool that cannot build.
core() { echo "runs"; dotnet "$C/bin/languages.dll" "$@"; echo "ran"; }
# run KIND NAME [ARGUMENTS...]: runs out/NAME.wasm. files NAME FROM ARGUMENTS...: with the plugin for WASI and files.
run() { core run "$1" "$O/$2.wasm" "$W/words.txt" "${@:3}"; }
files() { local own; own="$(mktemp -d "$K/files.XXXX")"; core run "${KIND:-wasi}" "$O/$1.wasm" "$W/words.txt" -plugin "$C/wasi.wasm" "$own" -files "$2" "${@:3}"; }

build_rust() { rustc -O --target wasm32-wasip1 -C strip=symbols -o "$O/rust.wasm" "$W/words.rs"; run wasi rust; }
build_c() { wasi_sdk; "$WASI/bin/clang" --target=wasm32-wasip1 -O2 -s -mllvm -wasm-enable-sjlj "${new[@]}" -o "$O/c.wasm" "$W/words.c" -lsetjmp; run wasi c; }
build_cpp() {
  wasi_sdk; binaryen
  "$WASI/bin/clang++" --target=wasm32-wasip1 -O2 -s -fwasm-exceptions "${new[@]}" -lunwind -o "$O/cpp.wasm" "$W/words.cpp"; run wasi cpp
  # A file that somebody made with the older exceptions, and what Binaryen makes of it.
  "$WASI/bin/clang++" --target=wasm32-wasip1 -O2 -s -fwasm-exceptions -lunwind -o "$K/cpp-old.wasm" "$W/words.cpp"
  "$BINARYEN/wasm-opt" -all --disable-compact-imports --translate-to-exnref "$K/cpp-old.wasm" -o "$O/cpp-translated.wasm"; run wasi cpp-translated
}
build_zig() {
  get zig https://ziglang.org/download/0.17.1/zig-x86_64-linux-0.17.1.tar.xz 3581863e3cbcfd0fce0efc682ce7e9e93da96668a977791d356a26d2a7e9b17a
  "$T/zig/zig-x86_64-linux-0.17.1/zig" build-exe -OReleaseSmall -target wasm32-wasi -fstrip --cache-dir "$K/zig" --global-cache-dir "$K/zig" "-femit-bin=$O/zig.wasm" "$W/words.zig"
  # With the plugin: known.txt.
  files zig "$W"
}
build_go() { GOOS=wasip1 GOARCH=wasm go build -ldflags "-s -w" -o "$O/go.wasm" "$W/words.go"; run wasi go; }
build_tinygo() {
  get tinygo $GH/tinygo-org/tinygo/releases/download/v0.45.0/tinygo0.45.0.linux-amd64.tar.gz a8557e525b8b125b02ca52b6ece5ec3bd9bda8e6d9a04321a3b3a9c5c82bc8a8
  "$T/tinygo/tinygo/bin/tinygo" build -target=wasip1 -opt=2 -no-debug -o "$O/tinygo.wasm" "$W/words.go"; run wasi tinygo
}
build_assemblyscript() {
  npm_get assemblyscript assemblyscript@0.28.21 @assemblyscript/wasi-shim@0.1.0; cd "$T/assemblyscript"
  cp "$W/words.ts" words.ts; { cat "$W/words.ts"; echo 'main();'; } > words-wasi.ts
  npx asc words.ts -O3 --runtime incremental -o "$O/assemblyscript.wasm"; run assemblyscript assemblyscript
  npx asc words-wasi.ts -O3 --config node_modules/@assemblyscript/wasi-shim/asconfig.json -o "$O/assemblyscript-wasi.wasm"; run wasi assemblyscript-wasi
}
build_moonbit() {
  get moonbit https://cli.moonbitlang.com/binaries/1.0.0-rc3%2B59b6157b9/moonbit-linux-x86_64.tar.gz 578dae6dfa7abb5d2a3e7c5072457daeacfeb0ae025623a987a576d43cc10e74
  get mooncore https://cli.moonbitlang.com/cores/core-1.0.0-rc3%2B59b6157b9.tar.gz 29b5deb23d0deee17dfac59f71a68e74df41d5c6fc3a94a8029a50404c88c5e8
  export MOON_HOME="$T/moonbit" PATH="$T/moonbit/bin:$PATH"
  find "$T/moonbit/bin" -type f -exec chmod +x {} +
  [ -d "$T/moonbit/lib/core/_build" ] || { mkdir -p "$T/moonbit/lib"; cp -r "$T/mooncore/core" "$T/moonbit/lib/"; (cd "$T/moonbit/lib/core"; moon bundle --target wasm,wasm-gc 2>&1) > "$L/moonbit-core.txt"; }
  mkdir -p "$K/moonbit/main"; cd "$K/moonbit"; printf 'name = "words/words"\nversion = "0.1.0"\n' > moon.mod; printf 'pkgtype(kind: "executable")\n' > main/moon.pkg; cp "$W/words.mbt" main/
  for one in wasm wasm-gc; do moon build --release --target $one; cp "_build/$one/release/build/main/main.wasm" "$O/moonbit${one#wasm}.wasm"; done
  run wasi moonbit; run moonbit moonbit-gc
}
build_grain() { get grain $GH/grain-lang/grain/releases/download/grain-v0.7.3/grain-linux-x64.tar.gz 0a62fd9ae4b24c6fbd365717396246049ede0a88702c9c975b06e5070a2304c7; chmod +x "$T/grain/grain"; mkdir -p "$K/grain"; cd "$K/grain"; cp "$W/words.gr" .; "$T/grain/grain" compile --release words.gr -o "$O/grain.wasm"; run wasi grain; }
build_dart() {
  get dart https://storage.googleapis.com/dart-archive/channels/stable/release/3.14.5/sdk/dartsdk-linux-x64-release.zip a3adc63537fd9b84a3cc53bd3efff002f9360afb73ca9da6c43e1295e1b1051c
  chmod +x "$T/dart/dart-sdk/bin/"* "$T/dart/dart-sdk/bin/utils/"*; "$T/dart/dart-sdk/bin/dart" compile wasm --standalone --no-source-maps "$W/words.dart" -o "$O/dart.wasm"; run dart dart
  # Futures, timers, numbers, JSON and texts, against Dart itself.
  "$T/dart/dart-sdk/bin/dart" run "$W/later.dart" > "$K/later.txt"; "$T/dart/dart-sdk/bin/dart" compile wasm --standalone --no-source-maps "$W/later.dart" -o "$O/dart-later.wasm"; core run dart "$O/dart-later.wasm" "$K/later.txt"
}
build_jz() { npm_get jz jz@1.0.4; cd "$T/jz"; { echo 'function main() {'; cat "$W/words.js"; printf '}\nmain();\n'; } > words.js; npx jz words.js -o "$O/jz.wasm" --host wasi; run wasi jz; }
build_javy() { get javy $GH/bytecodealliance/javy/releases/download/v9.1.0/javy-x86_64-linux-v9.1.0.gz a68b122d48eb3dfc1b801d4e14c39271fde3638243d3272d206e376ac9189e39; "$T/javy/javy" build "$W/words.js" -o "$O/javy.wasm"; run wasi javy; }
build_quickjs() { get quickjs $GH/quickjs-ng/quickjs/releases/download/v0.19.0/qjs-wasi.wasm bfc10fe54bea5428cc25c90284eefa06e91f48ec57c4c5c2407f838da61d4f22; cp "$T/quickjs/quickjs" "$O/quickjs.wasm"; files quickjs "$W" --std /words.js; }
build_lua() {
  wasi_sdk; get lua https://www.lua.org/ftp/lua-5.5.1.tar.gz 1c4b4068d67061f2a2231ad2b5422e77acea1487ea9890f6320af614f4373dce; cd "$T/lua/lua-5.5.1/src"
  "$WASI/bin/clang" --target=wasm32-wasip1 -O2 -s -w -include "$W/wasi-lua.h" -mllvm -wasm-enable-sjlj "${new[@]}" -D_WASI_EMULATED_SIGNAL -D_WASI_EMULATED_PROCESS_CLOCKS -o "$O/lua.wasm" $(ls ./*.c | grep -v luac.c) -lsetjmp -lwasi-emulated-signal -lwasi-emulated-process-clocks
  files lua "$W" /words.lua
}

build_emscripten() {
  [ -d "$T/emsdk/upstream" ] || { git clone -q --depth 1 -b 7.0.5 $GH/emscripten-core/emsdk "$T/emsdk"; "$T/emsdk/emsdk" install 7.0.5; "$T/emsdk/emsdk" activate 7.0.5; }
  export PATH="$T/emsdk/upstream/emscripten:$PATH" EM_CONFIG="$T/emsdk/.emscripten"
  emcc -O2 -sSTANDALONE_WASM -sSUPPORT_LONGJMP=wasm -sWASM_LEGACY_EXCEPTIONS=0 -o "$O/emscripten-c.wasm" "$W/words.c"; run wasi emscripten-c
  em++ -O2 -sSTANDALONE_WASM -fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0 -o "$O/emscripten-cpp.wasm" "$W/words.cpp"; run wasi emscripten-cpp
  # Without WebAssembly's exceptions: Emscripten.cs does it.
  emcc -O2 -sSTANDALONE_WASM -o "$O/emscripten-c-env.wasm" "$W/words.c"; run emscripten emscripten-c-env
  em++ -O2 -sSTANDALONE_WASM -fexceptions -o "$O/emscripten-cpp-env.wasm" "$W/words.cpp"; run emscripten emscripten-cpp-env
  em++ -std=c++20 -O2 -sSTANDALONE_WASM -fexceptions -o "$O/exceptions-env.wasm" "$W/exceptions.cpp"; core run emscripten "$O/exceptions-env.wasm" "$W/exceptions.txt"
}
build_kotlin() {
  npm_get kotlin kotlin-compiler@2.5.0; get kotlin-library $CENTRAL/org/jetbrains/kotlin/kotlin-stdlib-wasm-wasi/2.5.0/kotlin-stdlib-wasm-wasi-2.5.0.klib f33fe2f825d61f403e4c7a004d84169ab8df7199249cb9ee660d3c5eab6cc63f
  mkdir -p "$K/kotlin"; cd "$K/kotlin"; cp "$T/kotlin-library/kotlin-library" stdlib.klib; chmod +x "$T/kotlin/node_modules/kotlin-compiler/bin/"*
  compile=("$T/kotlin/node_modules/kotlin-compiler/bin/kotlinc-wasm" -Xwasm-target=wasm-wasi -libraries stdlib.klib -ir-output-name words)
  "${compile[@]}" -ir-output-dir library "$W/words.kt"; "${compile[@]}" -Xir-produce-js -Xinclude=library/words.klib -Xir-dce -ir-output-dir module; cp module/words.wasm "$O/kotlin.wasm"; run wasi kotlin
}
build_teavm() {
  mkdir -p "$K/teavm/src/main/java"; cp "$W/Words.java" "$K/teavm/src/main/java/"; cp "$W/teavm.xml" "$K/teavm/pom.xml"
  echo "<settings><mirrors><mirror><id>google</id><mirrorOf>central</mirrorOf><url>$CENTRAL</url></mirror></mirrors></settings>" > "$K/teavm/settings.xml"
  mvn -q -B -s "$K/teavm/settings.xml" -Dmaven.repo.local="$K/m2" -f "$K/teavm/pom.xml" process-classes; cp "$K/teavm/target/gc/classes.wasm" "$O/teavm.wasm"; run teavm teavm
}
build_scala() {
  get scala-cli $GH/VirtusLab/scala-cli/releases/download/v1.20.0/scala-cli-x86_64-pc-linux.gz 851f337e64168fcb884d747ec44d45ced66b4426ce2b0a1b95c920118e197d29
  export SCALA_CLI_HOME="$K/scalahome" COURSIER_CACHE="$K/coursier" COURSIER_REPOSITORIES="$CENTRAL"; mkdir -p "$K/scala"; cd "$K/scala"; cp "$W/words.scala" .
  # Its own list of certificates does not have that of a proxy.
  [ ! -f /etc/ssl/certs/java/cacerts ] || "$T/scala-cli/scala-cli" --power config java.properties javax.net.ssl.trustStore=/etc/ssl/certs/java/cacerts javax.net.ssl.trustStoreType=JKS
  "$T/scala-cli/scala-cli" --power package --server=false --js --js-version 1.23.0 --js-emit-wasm --js-module-kind es --js-mode release words.scala -o out -f; cp out/main.wasm "$O/scala.wasm"; cp out/main.js "$O/scala.js"; run scala scala
}
build_ocaml() {
  binaryen; get opam $GH/ocaml/opam/releases/download/2.6.1/opam-2.6.1-x86_64-linux b533d393a6967150d6ef41cb3d71e147e93ecbabeb59e921aa412c0ae79ebe3d
  export OPAMROOT="$K/opam" OPAMYES=1 OPAMCOLOR=never OPAMNODEPEXTS=1 PATH="$K/opam/w/bin:$BINARYEN:$PATH"
  [ -d "$OPAMROOT" ] || "$T/opam/opam" init --bare --disable-sandboxing -n
  [ -x "$K/opam/w/bin/wasm_of_ocaml" ] || { "$T/opam/opam" switch create w ocaml-base-compiler.5.5.2 -j4; "$T/opam/opam" install --switch=w wasm_of_ocaml-compiler.6.5.0 -j4; }
  mkdir -p "$K/ocaml"; cd "$K/ocaml"; cp "$W/words.ml" .; ocamlc words.ml -o words.byte; wasm_of_ocaml compile --opt 3 --enable wasi words.byte -o words.js; cp words.assets/code.wasm "$O/ocaml.wasm"; run wasi ocaml
}
build_swift() {
  get swift https://download.swift.org/swift-6.4.4-release/ubuntu2404/swift-6.4.4-RELEASE/swift-6.4.4-RELEASE-ubuntu24.04.tar.gz d43c5cd756284117b617ffc7a2bfa262073c2777eb13c26ef5f2fc68b6e28ef6
  get swiftsdk https://download.swift.org/swift-6.4.4-release/wasm-sdk/swift-6.4.4-RELEASE/swift-6.4.4-RELEASE_wasm.artifactbundle.tar.gz 01e9c7af493f398d545050d5279901fff0fd9f3d0bd2fb345fd5ea862063a734
  swift="$T/swift/swift-6.4.4-RELEASE-ubuntu24.04/usr/bin/swift"; mkdir -p "$K/swift/Sources/words"; cd "$K/swift"; cp "$W/words.swift" Sources/words/main.swift
  printf '// swift-tools-version: 6.0\nimport PackageDescription\nlet package = Package(name: "words", targets: [.executableTarget(name: "words")])\n' > Package.swift
  "$swift" sdk list | grep -q swift-6.4.4-RELEASE_wasm || "$swift" sdk install "$T/swiftsdk/swift-6.4.4-RELEASE_wasm.artifactbundle"
  "$swift" build -c release --swift-sdk swift-6.4.4-RELEASE_wasm --scratch-path full; cp full/out/Products/Release-webassembly-wasm32/words.wasm "$O/swift.wasm"; run wasi swift
  "$swift" build -c release --swift-sdk swift-6.4.4-RELEASE_wasm-embedded --scratch-path embedded -Xlinker -lswiftUnicodeDataTables; cp embedded/out/Products/Release-webassembly-wasm32/words.wasm "$O/swift-embedded.wasm"; run wasi swift-embedded
}
build_python() {
  get python $GH/brettcannon/cpython-wasi-build/releases/download/v3.15.3/python-3.15.3-wasi_sdk-33.zip 5c16423350e8ea3fc91d197ba17a3bff79e3ff17e4378c8e47f8f69be277ae09; cp "$T/python/python.wasm" "$O/python.wasm"
  # Its library as one file, because each file writes the index of the folder.
  mkdir -p "$K/python/lib/python3.15/lib-dynload"; touch "$K/python/lib/python3.15/lib-dynload/none"; cp "$W/words.py" "$K/python/"
  python3 -I - "$T/python/lib/python3.15" "$K/python/lib/python315.zip" <<'PY'
import pathlib, sys, zipfile
root = pathlib.Path(sys.argv[1])
leave = ("test/", "idlelib/", "tkinter/", "ensurepip/", "pydoc_data/", "turtledemo/")
with zipfile.ZipFile(sys.argv[2], "w") as z:
    for f in sorted(root.rglob("*.py")):
        if not f.relative_to(root).as_posix().startswith(leave):
            z.write(f, f.relative_to(root).as_posix())
PY
  KIND=python files python "$K/python" /words.py
}
build_ruby() { get ruby $GH/ruby/ruby.wasm/releases/download/2026-12-26-a/ruby-4.0-wasm32-unknown-wasip1-full.tar.gz 6c24914c201019e8b39ee132d02dd96ff79e50a515621a6927b44cbcde5d9766; cp "$T/ruby/ruby-4.0-wasm32-unknown-wasip1-full/usr/local/bin/ruby" "$O/ruby.wasm"; files ruby "$W" --disable=gems /words.rb; }
build_php() { get php "$GH/vmware-labs/webassembly-language-runtimes/releases/download/php%2F8.2.6%2B20230714-11be424/php-cgi-8.2.6.wasm" edb29de7cd80597292670499846db56929af1166459c4a776ef606aef357c93b; cp "$T/php/php" "$O/php.wasm"; files php "$W" -q /words.php; }
build_csharp() {
  # Its LLVM wants this older one.
  get wasi-sdk-29 $GH/WebAssembly/wasi-sdk/releases/download/wasi-sdk-29/wasi-sdk-29.0-x86_64-linux.tar.gz 87d1d1a2879d139cdc624b968efad3d4a97b8078cdff95e63ac88ecafd1a0171; wasm_tools
  mkdir -p "$K/csharp"; cd "$K/csharp"; cp "$W/words.cs" .; cp "$W/csharp.xml" words.csproj; cp "$W/nuget.xml" nuget.config
  WASI_SDK_PATH="$T/wasi-sdk-29/wasi-sdk-29.0-x86_64-linux" dotnet publish -c Release -o out; "$WASM_TOOLS" component unbundle out/words.wasm --module-dir "$K/csharp/core" -o "$K/csharp/rest.wasm"
  cp "$K/csharp/core/unbundled-module0.wasm" "$O/csharp.wasm"; core read "$O/csharp.wasm"
}

# Libraries for a running program: a small one with everything a loader has to do, and grammars of tree-sitter from npm for a tree-sitter that is compiled here.
libraries() {
  wasi_sdk; get tree-sitter $GH/tree-sitter/tree-sitter/archive/refs/tags/v0.27.3.tar.gz 4aa0c32f52ea3088a26e96caded6c663ff8f10069a0e11011f15f320c0e0e0d7; npm_get grammars tree-sitter-wasms@0.1.13
  local clang=("$WASI/bin/clang" --target=wasm32-wasip1 -O2 -s) source="$T/tree-sitter/tree-sitter-0.27.3/lib" main=(-mexec-model=reactor -Wl,--export-table -Wl,--growable-table -Wl,--export=__stack_pointer) one
  for one in malloc free calloc realloc memcpy memset memmove memcmp memchr strlen strcmp strncmp iswspace iswalpha iswalnum iswdigit towupper towlower; do main+=("-Wl,--export=$one"); done
  "${clang[@]}" "${main[@]}" -Wl,--export=score -Wl,--export=twice -o "$K/side-main.wasm" "$W/side-main.c"
  "${clang[@]}" -fPIC -shared -nostdlib -fvisibility=default -Wl,--no-entry -Wl,--export-dynamic -Wl,--experimental-pic -Wl,--unresolved-symbols=import-dynamic -o "$K/side.wasm" "$W/side.c"
  "${clang[@]}" "${main[@]}" -D_DEFAULT_SOURCE "-I$source/include" "-I$source/src" -o "$K/parser.wasm" "$W/parser.c" "$source/src/lib.c"
  dotnet "$C/bin/languages.dll" libraries "$K/side-main.wasm" "$K/side.wasm" "$K/parser.wasm" "$T/grammars/node_modules/tree-sitter-wasms/out"
}

# Everything that is built, once more. RUNNER: another program than the one of .NET, such as that of il2cpp: test/il2cpp.sh languages.
again() {
  local one name kind folder; local -a more
  for one in "$O"/*.wasm; do
    name="$(basename "$one" .wasm)"; kind=wasi; more=(); folder=""
    case $name in
      csharp | exceptions-env | dart-later) continue ;;
      dart | teavm | scala | assemblyscript) kind=$name ;; moonbit-gc) kind=moonbit ;; emscripten-*-env) kind=emscripten ;;
      zig) folder="$W" ;; quickjs) folder="$W"; more=(--std /words.js) ;; lua) folder="$W"; more=(/words.lua) ;; php) folder="$W"; more=(-q /words.php) ;; ruby) folder="$W"; more=(--disable=gems /words.rb) ;; python) kind=python; folder="$K/python"; more=(/words.py) ;;
    esac
    [ -z "$folder" ] || more=(-plugin "$C/wasi.wasm" "$(mktemp -d "$K/files.XXXX")" -files "$folder" "${more[@]}")
    ${RUNNER:-dotnet "$C/bin/languages.dll"} run "$kind" "$one" "$W/words.txt" "${more[@]}" || code=1
  done
}

# One at a time: tests side by side build the same folder. -o: the compiler stays as a server, and would keep the lock.
compile() { flock -o "$C/dl/build.lock" dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$1\"" -o "$2" > "$2.txt" 2>&1 || { grep -m 10 error "$2.txt" | sort -u >&2; exit 1; }; }

# The parts that a file needs: those without which a build of the core refuses it.
table() {
  wasm_tools
  declare -A without=([SIMD]="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD" [relaxed SIMD]=WASM_NO_RELAXED_SIMD [exceptions]=WASM_NO_EXCEPTIONS [tail calls]=WASM_NO_TAIL_CALLS [references]="WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC" [GC]=WASM_NO_GC [memories]=WASM_NO_MEMORIES)
  local one i=0
  for one in "${!without[@]}"; do i=$((i + 1)); compile "${without[$one]}" "$C/parts-$i"; dotnet "$C/parts-$i/languages.dll" read "$O"/*.wasm | awk -F'\t' -v p="$one" '$2 != "ok" { sub(".*/", ""); print $1 "\t" p }' || true; done > "$C/parts.txt"
  for one in "$O"/*.wasm; do
    printf '%s\t%s\t%s\t%s\t%s\n' "$(basename "$one" .wasm)" "$(wc -c < "$one")" "$(gzip -9c "$one" | wc -c)" "$(grep -P "^$(basename "$one")\t" "$C/parts.txt" | cut -f2 | sort | paste -sd, || true)" \
      "$("$WASM_TOOLS" print "$one" | grep -oE '^  \(import "[^"]*" "[^"]*" \(func' | sed 's/  (import //; s/"//g; s/wasi_snapshot_preview1/wasi/' | awk '{ n[$1]++ } END { for (m in n) printf "%s: %d ", m, n[m] }')"
  done
}
known() {
  wasm_tools; local to one; to="$(mktemp -d "$K/known.XXXX")"
  awk -v to="$to" '/^;; [a-z-]+ = / { file = to "/" $2 ".wat" } file && !/^;;/ { print > file }' "$here/known.txt"
  for one in "$to"/*.wat; do "$WASM_TOOLS" parse "$one" -o "${one%.wat}.wasm"; done
  dotnet "$C/bin/languages.dll" end "$to"/*.wasm > "$to/said.txt"
  if diff <(grep -oE '^;; [a-z-]+ = .*' "$here/known.txt" | cut -c4- | sort) <(sort "$to/said.txt"); then echo "$(wc -l < "$to/said.txt") causes of known.txt are still there"; else echo "FAILED: known.txt says something that is no longer true"; exit 1; fi
}
hostile() { dotnet "$C/bin/languages.dll" hostile "${ROUNDS:-100}"; node "$W/numbers.mjs" > "$K/numbers.txt"; dotnet "$C/bin/languages.dll" numbers "$K/numbers.txt"; }
wasmtime() {
  get wasmtime $GH/bytecodealliance/wasmtime/releases/download/v52.0.1/wasmtime-v52.0.1-x86_64-linux.tar.xz d9ba28a44c5eef07c6ca9290264433087895a601aef48ba7ea37d92922fdca9b
  local one more; for one in "$O"/*.wasm; do
    more=(); case $(basename "$one" .wasm) in quickjs) more=(--std /words.js) ;; lua) more=(/words.lua) ;; php) more=(-q /words.php) ;; ruby) more=(--disable=gems /words.rb) ;; python) continue ;; esac
    if "$T/wasmtime/wasmtime-v52.0.1-x86_64-linux/wasmtime" run -W exceptions=y,gc=y,function-references=y --dir "$W::/" "$one" "${more[@]}" 2>&1 | cmp -s - "$W/words.txt"; then echo "ok $(basename "$one")"; else echo "no $(basename "$one")"; fi; done
}

# A plugin for a game: the source, the module, the same for a small app, and the call. The page docs/languages.md has these commands.
plugin_kotlin() {
  mkdir -p kotlin; cp "$here/plugins/plugin.kt" kotlin/; cp "$T/kotlin-library/kotlin-library" kotlin/stdlib.klib; cd kotlin
  local compile=("$T/kotlin/node_modules/kotlin-compiler/bin/kotlinc-wasm" -Xwasm-target=wasm-wasi -libraries stdlib.klib -ir-output-name plugin)
  "${compile[@]}" -ir-output-dir library plugin.kt; "${compile[@]}" -Xir-produce-js -Xinclude=library/plugin.klib -Xir-dce -ir-output-dir module; cp module/plugin.wasm ../kotlin.wasm
}
plugin_java() {
  mkdir -p java/src/main/java; cp "$here/plugins/Plugin.java" java/src/main/java/; sed 's/<mainClass>Words/<mainClass>Plugin/' "$W/teavm.xml" > java/pom.xml; cp "$K/teavm/settings.xml" java/
  mvn -q -B -s java/settings.xml -Dmaven.repo.local="$K/m2" -f java/pom.xml process-classes; cp java/target/gc/classes.wasm java.wasm
}
plugin_dart() { "$T/dart/dart-sdk/bin/dart" compile wasm --standalone --no-source-maps -E--enable-experimental-wasm-interop "$here/plugins/plugin.dart" -o dart.wasm; }
plugin_moonbit() {
  export MOON_HOME="$T/moonbit" PATH="$T/moonbit/bin:$PATH"; mkdir -p moonbit/main; cp "$here/plugins/plugin.mbt" moonbit/main/; cd moonbit; printf 'name = "game/plugin"\nversion = "0.1.0"\n' > moon.mod; printf 'pkgtype(kind: "foreign_library")\n' > main/moon.pkg
  moon build --release --target wasm-gc; cp _build/wasm-gc/release/build/main/main.wasm ../moonbit.wasm
}
plugin_ocaml() {
  binaryen; export OPAMROOT="$K/opam" PATH="$K/opam/w/bin:$BINARYEN:$PATH"; mkdir -p ocaml; cp "$here/plugins/plugin.ml" "$here/plugins/glue.wat" ocaml/; cd ocaml
  ocamlc -no-check-prims plugin.ml -o plugin.byte; wasm_of_ocaml compile --opt 3 --enable wasi glue.wat plugin.byte -o plugin.js; cp plugin.assets/code.wasm ../ocaml.wasm
}
plugins() {
  shift; [ $# -gt 0 ] || set -- kotlin java dart ocaml moonbit
  local one lower="$C/../lower/tool"
  cargo build -q --release --locked --target-dir "$lower" --manifest-path "$root/tools/lower/Cargo.toml"; mkdir -p "$C/plugins"
  compile "WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES;WASM_NO_SNAPSHOTS;WASM_NO_JOIN;WASM_NO_TRACES" "$C/small"
  cd "$(mktemp -d "$K/plugins.XXXX")"
  for one in "$@"; do
    # The compiler comes with the program in this language.
    [ -f "$O/$(sed 's/java/teavm/' <<< "$one").wasm" ] || { echo "NOT TRIED $one: test/Languages/run.sh $(sed 's/java/teavm/' <<< "$one") brings its compiler"; continue; }
    (set -e; "plugin_$one") > "$L/plugin-$one.txt" 2>&1 || { echo "FAILED $one:"; tail -5 "$L/plugin-$one.txt" | cut -c1-300; code=1; continue; }
    "$lower/release/lower" "$one.wasm" "$one-small.wasm"
    cp "$one.wasm" "$one-small.wasm" "$C/plugins/"
    dotnet "$C/bin/languages.dll" plugin "$one" "$one.wasm" && dotnet "$C/small/languages.dll" plugin "$one" "$one-small.wasm" || code=1
  done
}

compile "" "$C/bin"; "$root/plugins/wasi/build.sh" "$C/wasi.wasm"
[ $# -gt 0 ] || set -- $quick; [ "$1" != all ] || set -- $quick $slow
case $1 in table | known | hostile | libraries | wasmtime) "$1"; exit ;; again) code=0; again; exit $code ;; plugins) code=0; plugins "$@"; exit $code ;; esac
# At most four at a time. wasi-sdk and Binaryen serve several.
wasi_sdk; case " $* " in *" cpp "* | *" ocaml "*) binaryen ;; esac
code=0; declare -A pids
for one in "$@"; do
  while [ "$(jobs -rp | wc -l)" -ge 4 ]; do sleep 0.1; done
  (set -e; "build_$one") > "$L/$one.txt" 2>&1 & pids[$one]=$!
done
good=(); not=()
for one in "$@"; do
  if wait "${pids[$one]}"; then good+=("$one"); what=""
  elif [ "$(grep -xE 'runs|ran' "$L/$one.txt" | tail -1)" = runs ]; then code=1; what="FAILED $one:"
  else not+=("$one"); what="NOT TRIED $one, because its tool did not build it:"; fi
  [ -z "$what" ] || { echo "$what"; grep -vxE 'runs|ran' "$L/$one.txt" | tail -5 | cut -c1-300; }
  grep -P '^(ok|FAILED)\t|\tok$' "$L/$one.txt" || true
done
echo "${#good[@]} of $# tools: their programs run${not[*]:+. NOT TRIED: ${not[*]}}"
[ ${#good[@]} -gt 0 ] || code=1
exit $code
