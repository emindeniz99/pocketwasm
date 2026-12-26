#!/usr/bin/env bash
# run.sh: the program test/Languages/programs/words.* in C#, Go and Python, as components of WASI 0.2, with the plugin of plugins/components. Without src/WasmCore.Components here, CORE names a checkout that has it.
# IL2CPP=1: as a program of Unity's il2cpp for x64 with -O3. WASMTIME: the program of that name, to compare.
# Needs what test/Languages/run.sh csharp tinygo made and brought, clang with lld, and python3 with venv for componentize-py (50 MB).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; C="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/languages"; words="$here/../Languages/programs"
[ -d "$core/src/WasmCore.Components" ] || { echo "NOT TRIED: $core has no src/WasmCore.Components, name one with CORE"; exit 2; }
export PATH="$C/tools/wasm-tools/wasm-tools-1.264.0-x86_64-linux:$PATH"; K="$(mktemp -d "$C/work/components.XXXX")"
"$core/plugins/components/build.sh" wasi2 "$K/wasi2.wasm"
cp "$C/work/csharp/out/words.wasm" "$K/csharp.wasm"
golang() { mkdir "$K/go"; cp "$words/words.go" "$K/go/"; (cd "$K/go"; "$C/tools/tinygo/tinygo/bin/tinygo" build -target=wasip2 -opt=2 -no-debug -o "$K/tinygo.wasm" words.go); }
python() {
  local tool="$C/tools/componentize-py-0.26.0" wit; wit="$(ls -d "$(dirname "$C")"/wasi2-wit-* | head -1)"
  [ -x "$tool/bin/componentize-py" ] || { python3 -m venv "$tool"; "$tool/bin/pip" install -q --disable-pip-version-check componentize-py==0.26.0; }
  mkdir -p "$K/python/wit" "$K/python/app"; cp -r "$wit/deps" "$K/python/wit/"
  printf 'package game:words;\nworld words { include wasi:cli/command@%s; }\n' "$(grep -ho 'wasi:cli@[0-9.]*' "$wit/deps/cli/command.wit" | head -1 | cut -d@ -f2)" > "$K/python/wit/words.wit"
  # What stands outside of the function would run when the component is made.
  { printf 'from wit.exports.wasi.cli_v0_2 import run\n\n\n@run.guest\nclass Run:\n    def run(self):\n'; sed -n '/^def number/,$p' "$words/words.py" | sed 's/^\(.\)/        \1/'; } > "$K/python/app/words.py"
  (cd "$K/python"; "$tool/bin/componentize-py" -d wit -w words componentize -p app words -o "$K/python.wasm")
}
golang > "$K/go.txt" 2>&1 & a=$!; python > "$K/python.txt" 2>&1 & b=$!
wait $a || { tail -5 "$K/go.txt"; exit 1; }; wait $b || { tail -5 "$K/python.txt"; exit 1; }
files=("$K/csharp.wasm" "$K/tinygo.wasm" "$K/python.wasm")
[ -z "${WASMTIME:-}" ] || for one in "${files[@]}"; do "$WASMTIME" run "$one" | cmp - "$words/words.txt" && echo "wasmtime: $(basename "$one")"; done
if [ -n "${IL2CPP:-}" ]; then
  . "$core/bench/common.sh"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" WASM_COMPONENTS; echo "$here/Program.cs" > "$dll/main.rsp"
  run "$(il2cpp test-languagecomponents "$dll" "@$dll/main.rsp" Experimental)" "$K/wasi2.wasm" "$words/words.txt" "${files[@]}"; exit
fi
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$K/program" > "$K/build.txt" || { grep -m 10 error "$K/build.txt" | sort -u; exit 1; }
dotnet "$K/program/languagecomponents.dll" "$K/wasi2.wasm" "$words/words.txt" "${files[@]}"
