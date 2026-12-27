#!/usr/bin/env bash
# run.sh TARGET [SECONDS] [JOBS]: fuzzing led by coverage: SharpFuzz puts counters into the machine code of .NET, and libFuzzer changes bytes until they reach new branches. Without anything: each file that was kept, once, in seconds, for ../check.sh.
#   module      a file that is read and checked            unchecked  the same without the check, and run: nothing may reach C#
#   calls       a file that is run, against V8, and in many short runs     states  a saved state that is restored
#   kept        the files of Loader and SavedStart         values     what a plugin gives to a class with [Guest]
#   events      player, clock, store and server in any order, over ends of the game     order  the file that orders an event, and a signature
#   lists       the names and contents of files.wasm, as C with AddressSanitizer: lists.c
# What it learns stays in ~/.cache/csharp-wasm-core-tests/fuzz. SMALL=1: afterwards the smallest set with the same coverage goes to corpus/TARGET.txt, which is in the repository, a line in base64 for each. OFFICIAL=1, for module, unchecked and calls: begins with the official tests too, in a folder of its own, and leaves that file alone, for those tests are never committed. What it finds lies in found/TARGET there, one file each: run.sh TARGET FILE plays it again.
# Needs clang with its fuzzer (Ubuntu: clang libclang-rt-18-dev, and for lists gcc-multilib), Node 22 and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/fuzz"; mkdir -p "$cache"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
export V8="$here/v8.mjs" EVENT="$here/../../unity/Samples/Event/Resources/event.wasm" DOTNET_CLI_TELEMETRY_OPTOUT=1
DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$(readlink -f "$(command -v dotnet)")")}"; export DOTNET_ROOT
all="module unchecked calls states kept values events order"
build() { dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$1" > "$cache/build.txt" || { grep -m 10 error "$cache/build.txt" | sort -u; exit 1; }; }
unpack() { mkdir -p "$2"; [ ! -f "$here/corpus/$1.txt" ] || python3 -I -c 'import base64, sys; [open("%s/kept-%d" % (sys.argv[2], i), "wb").write(base64.b64decode(line)) for i, line in enumerate(open(sys.argv[1]))]' "$here/corpus/$1.txt" "$2"; }
pack() { python3 -I -c 'import base64, pathlib, sys; open(sys.argv[2], "w").write("".join(sorted(base64.b64encode(f.read_bytes()).decode() + "\n" for f in pathlib.Path(sys.argv[1]).iterdir())))' "$1" "$here/corpus/$2.txt"; }
export -f unpack pack; export here
target="${1:-}"
if [ "$target" = lists ]; then "$here/lists.sh" "$cache" "${@:2}"; exit; fi
if [ -z "$target" ] || [ -e "${2:-}" ]; then
  out="$(mktemp -d "$cache/plain.XXXX")"; build "$out"; code=0
  if [ -n "$target" ]; then dotnet "$out/fuzz.dll" "$target" "$2"; exit; fi
  for one in $all; do unpack "$one" "$out/$one"; dotnet "$out/fuzz.dll" "$one" "$out/$one" || code=1; done
  "$here/lists.sh" "$cache" again || code=1; exit $code
fi
[[ " $all " = *" $target "* ]] || { sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2; }
# One of several that start side by side brings the tools.
exec 9> "$cache/lock"; flock 9
# The program between libFuzzer and .NET, by the author of SharpFuzz: one file, by its hash.
driver="$cache/libfuzzer-dotnet"
if [ ! -x "$driver" ]; then
  curl -sSfL -o "$driver.cc" https://raw.githubusercontent.com/Metalnem/libfuzzer-dotnet/bd39d4e88d715ab460a929943645be2a186cde52/libfuzzer-dotnet.cc
  echo "90f019e2e9ad3a0b93c7ecc2c5afb2fbfc8b5aab6aac51c7e0d349ec79354f36  $driver.cc" | sha256sum -c --quiet; clang++ -fsanitize=fuzzer -O2 "$driver.cc" -o "$driver"
fi
[ -x "$cache/tool/sharpfuzz" ] || dotnet tool install --tool-path "$cache/tool" SharpFuzz.CommandLine --version 2.3.0 > /dev/null
flock -u 9
out="$(mktemp -d "$cache/$target.XXXX")"; build "$out"
"$cache/tool/sharpfuzz" "$out/fuzz.dll" WasmCore EventSample > /dev/null
learned="$cache/learned/${OFFICIAL:+official-}$target"; found="$cache/found/$target"; mkdir -p "$learned" "$found" "$out/kept" "$here/corpus"; unpack "$target" "$out/kept"
if [[ "$target" =~ ^(module|unchecked|calls)$ && ! -e "$learned/seeded" ]]; then
  node --experimental-wasm-exnref "$here/../Random/make.js" 91 60 "simd tail exceptions memories" | awk -F'\t' '$1 == "M" { print $3 }' > "$out/seeds"; node --experimental-wasm-exnref "$here/../Random/objects.js" 92 60 "simd exceptions" | awk -F'\t' '$1 == "G" { print $3 }' >> "$out/seeds"
  node --experimental-wasm-exnref "$here/../Random/make.js" 93 40 "alone" | awk -F'\t' '$1 == "M" { print $3 }' >> "$out/seeds"
  i=0; while read -r one; do base64 -d <<< "$one" > "$learned/random-$((i++))"; done < "$out/seeds"
  find "$here/../../unity/Samples" "$here/../../samples/try" "$here/../Versions" -name '*.wasm' -size -4k -exec cp {} "$learned/" \;
  # The official modules, one of each small size: the same operation stands in many.
  if [ -n "${OFFICIAL:-}" ]; then find "$cache/../tests-3.0" -name '*.wasm' -size -2k -printf '%s %p\n' | sort -n | awk '!seen[$1]++ { print $2 }' | xargs -I{} cp {} "$learned/"; fi
  touch "$learned/seeded"
fi
export FUZZ="$target"; code=0; "$driver" --target_path=dotnet --target_arg="$out/fuzz.dll" "$learned" "$out/kept" -max_total_time="${2:-3600}" -timeout=20 -report_slow_units=30 -rss_limit_mb=0 -max_len=4096 -artifact_prefix="$found/" -fork="${3:-1}" -ignore_crashes=1 -ignore_timeouts=1 -ignore_ooms=1 > "$out/log" 2>&1 || code=$?
grep -E '^#[0-9]+: ' "$out/log" | tail -1; ls "$found" | wc -l | sed 's/$/ files that end wrong/'
if [ -n "${SMALL:-}" ] && [ -z "${OFFICIAL:-}" ]; then
  mkdir "$out/small"; "$driver" --target_path=dotnet --target_arg="$out/fuzz.dll" -set_cover_merge=1 -timeout=20 -report_slow_units=30 -rss_limit_mb=0 -max_len=1024 "$out/small" "$out/kept" "$learned" > "$out/merge" 2>&1 || true
  pack "$out/small" "$target"
fi
[ "$(ls "$found" | wc -l)" = 0 ]
