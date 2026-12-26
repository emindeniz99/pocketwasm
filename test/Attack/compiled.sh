#!/usr/bin/env bash
# compiled.sh: the hand-made modules of programs/compiled as C#. CORE: the checkout that has tools/to-csharp. HALF, HOW: see tocsharp.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; out="$(mktemp -d "$work/compiled.XXXX")"
python3 "$here/programs/compiled/make.py" "$out"; for f in "$out"/*.wat; do wasm-tools parse "$f" -o "${f%.wat}.wasm"; done
if [ "${HOW:-net}" != net ]; then rm "$out/variables.wasm"; fi
# Of "throws" the function in the middle alone, as any other of it is interpreted anyway.
app="$("$here/tocsharp.sh" "$out")"; if [ "${HOW:-net}" = net ]; then run=(dotnet "$app/attack.dll"); else run=("$app/app"); fi
code=0; "${run[@]}" compiled "$out" "$here/known.txt" || code=1
# IL2CPP for Linux does not look at the size that new Thread gets.
[ "${HOW:-net}" = net ] || ulimit -s 1024
for f in arguments loads divisions grown; do
  end="$("${run[@]}" deep "$out/$f.wasm" 2>&1 | grep -v '^ ' | head -1)" || true
  if [ "$end" = "5, call stack exhausted" ]; then echo "deep $f: right"; elif grep -q "^deep $f${HOW:+ } | " "$here/known.txt"; then echo "known deep $f: $end"; else echo "WRONG deep $f: $end"; code=1; fi
done
exit $code
