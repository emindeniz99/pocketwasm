#!/usr/bin/env bash
# run.sh [csharp|tinygo|python...]: the program test/Languages/programs/words.* in C#, Go and Python, as components of WASI 0.2, with the plugin of plugins/components. Without a name: csharp and tinygo.
# IL2CPP=1: as a program of Unity's il2cpp for x64 with -O3. WASMTIME: the program of that name, to compare. CORE: another checkout to take the core from.
# Needs clang with lld, and what test/Languages/run.sh csharp tinygo made and brought; python needs python3 with venv for componentize-py (50 MB). What a tool cannot build is NOT TRIED, with the reason.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; C="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/languages"; words="$here/../Languages/programs"
export PATH="$C/tools/wasm-tools/wasm-tools-1.264.0-x86_64-linux:$PATH"; K="$(mktemp -d "$C/work/components.XXXX")"
"$core/plugins/components/build.sh" wasi2 "$K/wasi2.wasm"
csharp() { [ -f "$C/work/csharp/out/words.wasm" ] || { echo "run test/Languages/run.sh csharp first"; return 1; }; cp "$C/work/csharp/out/words.wasm" "$K/csharp.wasm"; }
tinygo() { mkdir "$K/go"; cp "$words/words.go" "$K/go/"; (cd "$K/go"; "$C/tools/tinygo/tinygo/bin/tinygo" build -target=wasip2 -opt=2 -no-debug -o "$K/tinygo.wasm" words.go); }
python() {
  local tool="$C/tools/componentize-py-0.26.0" wit; wit="$(dirname "$C")/wasi-wit-281ba75fafcd50961ef55f9e52747afcc9b71ede"
  [ -x "$tool/bin/componentize-py" ] || { python3 -m venv "$tool"; "$tool/bin/pip" install -q --disable-pip-version-check componentize-py==0.26.0; }
  mkdir -p "$K/python/wit" "$K/python/app"; cp -r "$wit/deps" "$K/python/wit/"
  printf 'package game:words;\nworld words { include wasi:cli/command@%s; }\n' "$(grep -ho 'wasi:cli@[0-9.]*' "$wit/deps/cli/command.wit" | head -1 | cut -d@ -f2)" > "$K/python/wit/words.wit"
  # What stands outside of the function would run when the component is made.
  { printf 'from wit.exports.wasi.cli_v0_2 import run\n\n\n@run.guest\nclass Run:\n    def run(self):\n'; sed -n '/^def number/,$p' "$words/words.py" | sed 's/^\(.\)/        \1/'; } > "$K/python/app/words.py"
  (cd "$K/python"; "$tool/bin/componentize-py" -d wit -w words componentize -p app words -o "$K/python.wasm")
}
# In the last line too, for test/check.sh shows only that.
how() { case $1 in csharp | tinygo) echo "test/Languages/run.sh $1 brings the tool and builds the program" ;; *) echo "it needs python3 with venv and pip" ;; esac; }
[ $# -gt 0 ] || set -- csharp tinygo
declare -A pids; files=(); not=()
for one in "$@"; do (set -e; "$one") > "$K/$one.txt" 2>&1 & pids[$one]=$!; done
for one in "$@"; do if wait "${pids[$one]}"; then files+=("$K/$one.wasm"); else not+=("$one: $(how "$one")"); echo "NOT TRIED $one:"; tail -5 "$K/$one.txt" | cut -c1-300; fi; done
[ ${#files[@]} -gt 0 ] || { (IFS=";"; echo "NOT TRIED: ${not[*]}"); exit 0; }
[ -z "${WASMTIME:-}" ] || for one in "${files[@]}"; do "$WASMTIME" run "$one" | cmp - "$words/words.txt" && echo "wasmtime: $(basename "$one")"; done
if [ -n "${IL2CPP:-}" ]; then
  . "$core/bench/common.sh"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" WASM_COMPONENTS; echo "$here/Program.cs" > "$dll/main.rsp"
  run "$(il2cpp test-languagecomponents "$dll" "@$dll/main.rsp" Experimental)" "$K/wasi2.wasm" "$words/words.txt" "${files[@]}"
else
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$K/program" > "$K/build.txt" || { grep -m 10 error "$K/build.txt" | sort -u; exit 1; }
  dotnet "$K/program/languagecomponents.dll" "$K/wasi2.wasm" "$words/words.txt" "${files[@]}"
fi
(IFS=";"; echo "${#files[@]} components run${not[*]:+. NOT TRIED: ${not[*]}}")
