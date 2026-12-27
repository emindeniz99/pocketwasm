#!/usr/bin/env bash
# single-calls.sh: what single calls of System.IO add to a game for ARM64 with -Os that reads, writes and makes a folder already, zipped, at the stripping level Minimal. bench/README.md says what it needs.
set -euo pipefail
. "$(dirname "$0")/../../../../bench/common.sh"
export ARCH=arm64 OPT=-Os; "$bench/unity.sh"; "$bench/arm64.sh"
out="$(mktemp -d "$BENCH/build/io.XXXX")"
one() { local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_GC;WASM_NO_FUNCTION_REFERENCES"; echo "using System; using System.IO; static class P { static int Main(string[] a) { File.WriteAllText(a[0], a[1]); Console.Write(File.ReadAllText(a[0]) + File.Exists(a[0])); Directory.CreateDirectory(a[1]); $2; return 0; } }" > "$dll/m.cs"
  read -r _ _ z m <<< "$(size_of "$(il2cpp io "$dll" "$dll/m.cs" Minimal)")"; echo "$1 $((z + m))" >> "$out/all"; }
one base "" & one delete "Directory.Delete(a[1])" & wait
one move "Directory.Move(a[0], a[1])" & one replace "File.Replace(a[0], a[1], null)" & wait
one info "Console.Write(new FileInfo(a[0]).Length)" & one attributes "Console.Write(File.GetAttributes(a[0]))" & wait
one times "File.SetLastWriteTimeUtc(a[0], File.GetLastAccessTimeUtc(a[1]))" & one files "Console.Write(Directory.GetFiles(a[0]).Length)" & wait
one dirtimes "Directory.SetLastWriteTimeUtc(a[0], Directory.GetLastAccessTimeUtc(a[1]))" & one stream "new FileStream(a[0], FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, 1).Flush(true)" & wait
sort -k2n "$out/all" | awk 'NR==1{b=$2} /^base/{b=$2} {l[NR]=$0} END{for(i=1;i<=NR;i++){split(l[i],x," "); print x[1], x[2]-b}}'
