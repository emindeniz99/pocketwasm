#!/usr/bin/env bash
# build-java.sh ENGINE.wasm OUT: brings Endive, compiles engine.wasm to classes ahead of time (OUT/engine.jar) and the two programs of this folder (OUT/classes). Needs a JDK of 17 or newer.
# Then: java -cp "OUT/jars/*:OUT/engine.jar:OUT/classes" Host times - QUESTIONS ahead
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; engine="$(realpath "$1")"; mkdir -p "$2"; out="$(cd "$2" && pwd)"; mkdir -p "$out/jars" "$out/tools"
get() { # path at Maven Central, sha256, folder
  local file="$out/$3/$(basename "$1")"; [ -f "$file" ] || curl -sSfL --retry 4 -o "$file" "${CENTRAL:-https://repo1.maven.org/maven2}/$1"; echo "$2  $file" | sha256sum -c --quiet
}
get run/endive/wasm/1.3.1/wasm-1.3.1.jar eed805eb469f3cc52d02228908a4fcccb95a6518c0bd3ad202fd0d3077a37737 jars
get run/endive/runtime/1.3.1/runtime-1.3.1.jar d9889352be59100bcdd6ecc698ee7dc0ab3a5722f370b64905f320958796741c jars
# These only build, and compile while the program runs.
get run/endive/compiler/1.3.1/compiler-1.3.1.jar df4dba89d95cf561349f19e132df34dc1b71ab9161ebc8bb5ed3e533e1d1b411 tools
get org/ow2/asm/asm/9.11.1/asm-9.11.1.jar ae4e6e10d59d0a1500317764b21881ad883f8550e33c66e6142f7032c6fb566c tools
get org/ow2/asm/asm-analysis/9.11.1/asm-analysis-9.11.1.jar 3a91769287d0a186333d6e384e5d4eec37e4b8f705dcf920ff4aea4cc452fac2 tools
get org/ow2/asm/asm-commons/9.11.1/asm-commons-9.11.1.jar 6a5095ec53726156a78b2cd2efd45bc4e877754eca7c234f61224a53d6bfa661 tools
get org/ow2/asm/asm-tree/9.11.1/asm-tree-9.11.1.jar 2b15c3c1b288a9fad3bb2cd6d988ba9521554914ed1f2a2029141fa3f483154a tools
get org/ow2/asm/asm-util/9.11.1/asm-util-9.11.1.jar 23fdffacdfc38f447cbd8b80e058f462451fa5d4709e437067d530fa6513579d tools
get run/endive/build-time-compiler/1.3.1/build-time-compiler-1.3.1.jar ea54c208532da57d1c79816567a20477fc2a12a44a522253ef5da98008fc9ce0 tools
get run/endive/codegen/1.3.1/codegen-1.3.1.jar 9fa5bf5614bb44509ddc94baa6e992b75133f47e6d479e866722c82032a24a11 tools
get com/github/javaparser/javaparser-core/3.28.2/javaparser-core-3.28.2.jar b5499a3b1c40b16c0671fabe478c9aafeab38160c6fde74a6c13f42d86716ecd tools
rm -rf "$out/made" "$out/classes"; mkdir -p "$out/made" "$out/source" "$out/classes"
# 4000: the JVM leaves each method above 8,000 bytes to its interpreter, and Endive at its usual 8,000 makes some that are a little longer, one of them the heart of our main loop.
java -Dendive.hugeMethodLimit=4000 -cp "$out/jars/*:$out/tools/*" run.endive.build.time.compiler.GeneratorMain "$engine" pocketwasm.Engine "$out/made" "$out/source" "$out/made" WARN "" true > "$out/compiler.txt" 2>&1 || { cat "$out/compiler.txt"; exit 1; }
javac -cp "$out/jars/*:$out/made" -d "$out/made" "$out/source/pocketwasm/Engine.java"
jar cf "$out/engine.jar" -C "$out/made" .
javac -cp "$out/jars/*:$out/tools/*" -d "$out/classes" "$here/PocketWasm.java" "$here/Host.java"
ls -l "$out/engine.jar"
