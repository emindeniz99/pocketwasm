#!/usr/bin/env bash
# starts.sh [NAME=FOLDER...]: how long QuickJS and an event take to their first work, today and with a file of ready code, as Unity's IL2CPP builds it for x64. FOLDER: a checkout of this project, such as the one of trial.sh. ROUNDS: how often, 15 without it. Leave the machine alone while it measures.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"; modules="$("$here/modules.sh")"
[ $# -gt 0 ] || set -- "now=$project"; export OPT="${OPT:--O3}"; temporary="$(mktemp -d "$BENCH/build/starts.XXXX")"
cat > "$temporary/Main.cs" <<'C'
using System;
using System.Globalization;
static class Program
{
    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (string line in Starts.Run(a[0], a[1], int.Parse(a[2]))) Console.WriteLine(line);
    }
}
C
for one in "$@"; do
  copy="$temporary/${one%%=*}"; mkdir -p "$copy/src"; from="$(cd "${one#*=}" && pwd)"; cp -r "$from/src/PocketWasm" "$copy/src/"; cp "$bench/programs/ReadyCode.cs" "$copy/src/PocketWasm/"
  # The core before the cells keeps other things of a function.
  [ -e "$copy/src/PocketWasm/Cells.cs" ] || sed -i "/^#define CELLS/d" "$copy/src/PocketWasm/ReadyCode.cs"
  python3 "$project/tools/find_code.py" "$copy/src/PocketWasm/Interpreter.cs" "c.Compile(f);" "ReadyCode.Compile(c, f);"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$copy"; library "$dll" WASM_TRIAL)
  printf '%s\n' "$temporary/Main.cs" "$bench/programs/Work.cs" "$bench/programs/Starts.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs > "$dll/files.rsp"
  app="$(il2cpp "starts-${one%%=*}" "$dll" "@$dll/files.rsp" Minimal)"
  echo "**${one%%=*}**"; echo; (cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$modules" "$temporary" "${ROUNDS:-15}"); echo
done
